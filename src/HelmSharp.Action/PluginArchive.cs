using System.Buffers.Binary;
using System.Formats.Tar;
using System.IO.Compression;
using HelmSharp.Chart;

namespace HelmSharp.Action;

internal enum PluginFormat { Script, Zip, TarGzip }

internal static class PluginArchive
{
    internal const int MaxDownload = 32 * 1024 * 1024;

    private static readonly HelmChartArchiveLimits Limits = new()
    {
        MaxCompressedBytes = MaxDownload,
        MaxEntryBytes = 16 * 1024 * 1024,
        MaxTotalExtractedBytes = 64 * 1024 * 1024,
        MaxEntryCount = 1024,
        MaxCompressionRatio = 200
    };

    internal static PluginFormat FormatFor(Uri source)
    {
        var path = source.AbsolutePath;
        if (path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            return PluginFormat.Zip;
        if (path.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase))
            return PluginFormat.TarGzip;
        return PluginFormat.Script;
    }

    internal static void CheckFormat(PluginFormat expected, ReadOnlySpan<byte> bytes)
    {
        var detected = bytes is [0x50, 0x4b, 0x03, 0x04, ..] or [0x50, 0x4b, 0x05, 0x06, ..]
            ? PluginFormat.Zip
            : bytes is [0x1f, 0x8b, ..] ? PluginFormat.TarGzip : PluginFormat.Script;
        if (expected != detected)
            throw new InvalidDataException("Plugin download format does not match its source extension.");
    }

    // Finish all parsing and accounting before the installer creates a destination.
    internal static async Task<PluginArchivePlan> ReadAsync(
        string root, PluginFormat format, byte[] bytes, CancellationToken ct, HelmChartArchiveLimits? limits = null)
    {
        limits ??= Limits;
        ct.ThrowIfCancellationRequested();
        var plan = new PluginArchivePlan(root);
        try
        {
            var scope = new ChartArchiveBudget(limits).BeginArchive(bytes.Length);
            if (format == PluginFormat.Zip)
                await ReadZipAsync(bytes, plan, scope, limits, ct);
            else if (format == PluginFormat.TarGzip)
                await ReadTarGzipAsync(bytes, plan, scope, ct);
            else
                throw new InvalidDataException();

            if (!plan.HasFiles)
                throw new InvalidDataException();
            return plan;
        }
        catch (ChartArchiveLimitExceededException)
        {
            throw new InvalidDataException("Plugin archive exceeds an extraction limit.");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException
            or OverflowException or FormatException or NotSupportedException)
        {
            // Parser errors and entry names may contain untrusted response data.
            throw new InvalidDataException("Invalid plugin archive or unsupported archive entry.");
        }
    }

    private static async Task ReadZipAsync(
        byte[] bytes, PluginArchivePlan plan, ChartArchiveBudget.ArchiveScope scope,
        HelmChartArchiveLimits limits, CancellationToken ct)
    {
        using var input = new MemoryStream(bytes, writable: false);
        using var zip = new ZipArchive(input, ZipArchiveMode.Read);
        if (zip.Entries.Count > limits.MaxEntryCount)
            throw new InvalidDataException();

        foreach (var entry in zip.Entries)
        {
            ct.ThrowIfCancellationRequested();
            var directory = IsZipDirectory(entry.ExternalAttributes, entry.FullName.EndsWith('/'));
            if (entry.Length > limits.MaxEntryBytes || (directory && entry.Length != 0))
                throw new InvalidDataException();

            using var source = entry.Open();
            using var metered = scope.MeterDecompressedStream(source);
            var data = await scope.ReadEntryAsync(metered, ct);
            if (data.LongLength != entry.Length || Crc32(data) != entry.Crc32)
                throw new InvalidDataException();
            plan.Add(entry.FullName, directory ? null : data);
        }
    }

    internal static bool IsZipDirectory(int attributes, bool trailingSeparator)
    {
        // ZIP stores Unix file type in the high mode word and DOS attributes in the low word.
        var type = (attributes >> 16) & 0xf000;
        const int volumeLabel = 0x08;
        const int unsupported = volumeLabel | (int)(FileAttributes.ReparsePoint | FileAttributes.Device);
        if ((attributes & unsupported) != 0 || type is not (0 or 0x4000 or 0x8000))
            throw new InvalidDataException();

        var directory = trailingSeparator || (attributes & (int)FileAttributes.Directory) != 0;
        if (directory && type == 0x8000)
            throw new InvalidDataException();
        return directory || type == 0x4000;
    }

    private static async Task ReadTarGzipAsync(
        byte[] bytes, PluginArchivePlan plan, ChartArchiveBudget.ArchiveScope scope, CancellationToken ct)
    {
        using var input = new MemoryStream(bytes, writable: false);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var metered = scope.MeterDecompressedStream(gzip);
        using var tarBytes = new MemoryStream();
        await metered.CopyToAsync(tarBytes, ct);
        ValidateTarEnvelope(bytes, tarBytes.GetBuffer().AsSpan(0, (int)tarBytes.Length));

        tarBytes.Position = 0;
        // Count structural headers and bound PAX/GNU metadata before TarReader buffers it.
        using var guarded = scope.GuardTarStream(tarBytes);
        await using var tar = new TarReader(guarded, leaveOpen: true);
        while (await tar.GetNextEntryAsync(cancellationToken: ct) is { } entry)
        {
            ct.ThrowIfCancellationRequested();
            // The guarded stream is non-seekable and stops at the end of each logical header.
            ValidateTarHeader(tarBytes.GetBuffer().AsSpan((int)tarBytes.Position - 512, 512), entry.Checksum);
            if (IsTarDirectory(entry.EntryType))
            {
                if (entry.Length != 0) throw new InvalidDataException();
                plan.Add(entry.Name, null);
                continue;
            }

            var data = entry.DataStream is null ? Array.Empty<byte>() : await scope.ReadEntryAsync(entry.DataStream, ct);
            if (data.LongLength != entry.Length) throw new InvalidDataException();
            plan.Add(entry.Name, data);
        }

        if (tarBytes.GetBuffer().AsSpan((int)tarBytes.Position, (int)(tarBytes.Length - tarBytes.Position))
            .ContainsAnyExcept((byte)0))
            throw new InvalidDataException();
    }

    internal static bool IsTarDirectory(TarEntryType type) => type switch
    {
        TarEntryType.RegularFile or TarEntryType.V7RegularFile => false,
        TarEntryType.Directory => true,
        _ => throw new InvalidDataException()
    };

    private static void ValidateTarHeader(ReadOnlySpan<byte> header, int expected)
    {
        // The tar checksum field itself counts as eight ASCII spaces.
        var checksum = 0;
        for (var i = 0; i < header.Length; i++)
            checksum += i is >= 148 and < 156 ? 0x20 : header[i];
        if (checksum != expected)
            throw new InvalidDataException();
    }

    private static void ValidateTarEnvelope(ReadOnlySpan<byte> gzip, ReadOnlySpan<byte> tar)
    {
        // A single complete gzip member and the two zero blocks that terminate a tar archive.
        if (gzip.Length < 18 || tar.Length < 1024 || tar.Length % 512 != 0 ||
            tar[^1024..].ContainsAnyExcept((byte)0) ||
            BinaryPrimitives.ReadUInt32LittleEndian(gzip[^4..]) != tar.Length ||
            BinaryPrimitives.ReadUInt32LittleEndian(gzip[^8..]) != Crc32(tar))
            throw new InvalidDataException();
    }

    // The ZIP and gzip CRC is a format check, not a substitute for an independent SHA-256 pin.
    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(index =>
    {
        var value = (uint)index;
        for (var bit = 0; bit < 8; bit++)
            value = (value >> 1) ^ ((value & 1) == 0 ? 0 : 0xedb88320u);
        return value;
    }).ToArray();

    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = uint.MaxValue;
        foreach (var value in data)
            crc = CrcTable[(crc ^ value) & 0xff] ^ (crc >> 8);
        return ~crc;
    }
}
