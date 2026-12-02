using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace HelmSharp.Registry;

/// <summary>Low-level secret storage backend used by <see cref="SecureRegistryCredentialStore"/>.</summary>
internal interface IRegistrySecretBackend
{
    Task<string?> ReadSecretAsync(string authority, CancellationToken cancellationToken);

    Task WriteSecretAsync(string authority, string secretPayload, CancellationToken cancellationToken);

    Task<bool> DeleteSecretAsync(string authority, CancellationToken cancellationToken);
}

/// <summary>Internal signal indicating that no secure OS credential backend is available on the host.</summary>
internal sealed class RegistrySecretBackendUnavailableException : Exception
{
    public RegistrySecretBackendUnavailableException(string message)
        : base(message)
    {
    }
}

/// <summary>Result of invoking an OS credential utility without exposing raw output in exception messages.</summary>
internal readonly record struct ProcessExecutionResult(int ExitCode, string StandardOutput, string StandardError);

internal delegate Task<ProcessExecutionResult> ProcessRunner(
    ProcessStartInfo startInfo,
    string? standardInput,
    CancellationToken cancellationToken);

/// <summary>Encodes and decodes credential payloads with strict UTF-8 and redacted error reporting.</summary>
internal static class RegistryCredentialPayloadCodec
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static string Serialize(RegistryCredential credential)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("username", credential.Username);
            writer.WriteString("password", credential.Password);
            writer.WriteEndObject();
        }

        return StrictUtf8.GetString(stream.ToArray());
    }

    public static RegistryCredential Deserialize(string payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("username", out var usernameElement) ||
                !root.TryGetProperty("password", out var passwordElement) ||
                usernameElement.ValueKind != JsonValueKind.String ||
                passwordElement.ValueKind != JsonValueKind.String)
            {
                throw new RegistryCredentialStoreException("Stored registry credential is malformed.");
            }

            var username = usernameElement.GetString();
            var password = passwordElement.GetString();
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
                throw new RegistryCredentialStoreException("Stored registry credential is malformed.");

            return new RegistryCredential(username, password);
        }
        catch (RegistryCredentialStoreException)
        {
            throw;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or ArgumentException)
        {
            throw new RegistryCredentialStoreException("Stored registry credential is malformed.");
        }
    }

    public static byte[] GetStrictUtf8Bytes(string value) => StrictUtf8.GetBytes(value);

    public static string GetStrictUtf8String(byte[] bytes)
    {
        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            throw new RegistryCredentialStoreException("Stored registry credential is malformed.");
        }
    }
}

/// <summary>Shared atomic, restrictive-permission file helpers for credential storage backends.</summary>
internal static class AtomicCredentialFileHelper
{
    private const UnixFileMode RestrictiveDirectoryMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private const UnixFileMode RestrictiveFileMode =
        UnixFileMode.UserRead | UnixFileMode.UserWrite;

    public static void EnsureRestrictiveDirectory(string directoryPath)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(directoryPath);
            return;
        }

        if (!Directory.Exists(directoryPath))
            Directory.CreateDirectory(directoryPath, RestrictiveDirectoryMode);
    }

    public static async Task WriteAllBytesAtomicallyAsync(
        string targetPath,
        byte[] content,
        CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(targetPath)
            ?? throw new RegistryCredentialStoreException("Unable to resolve credential storage directory.");
        EnsureRestrictiveDirectory(directory);

        var tempPath = Path.Combine(directory, $".tmp-{Guid.NewGuid():N}");
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                Options = FileOptions.Asynchronous
            };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = RestrictiveFileMode;

            await using (var stream = new FileStream(tempPath, options))
            {
                await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(tempPath, targetPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }
    }

    public static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

/// <summary>Process execution helper used by OS keychain CLI backends.</summary>
internal static class CredentialProcessRunner
{
    public static async Task<ProcessExecutionResult> RunAsync(
        ProcessStartInfo startInfo,
        string? standardInput,
        CancellationToken cancellationToken)
    {
        startInfo.UseShellExecute = false;
        startInfo.CreateNoWindow = true;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;
        startInfo.RedirectStandardInput = standardInput is not null;

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
                throw new RegistrySecretBackendUnavailableException("Unable to start the OS credential store helper.");
        }
        catch (Exception ex) when (ex is Win32Exception or FileNotFoundException)
        {
            throw new RegistrySecretBackendUnavailableException("The OS credential store helper is not available.");
        }

        try
        {
            // Read stdout and stderr concurrently before awaiting exit to avoid pipe deadlocks.
            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

            if (standardInput is not null)
            {
                await process.StandardInput.WriteAsync(standardInput.AsMemory(), cancellationToken).ConfigureAwait(false);
                await process.StandardInput.FlushAsync(cancellationToken).ConfigureAwait(false);
                process.StandardInput.Close();
            }

            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

            var stdout = await stdoutTask.ConfigureAwait(false);
            var stderr = await stderrTask.ConfigureAwait(false);
            return new ProcessExecutionResult(process.ExitCode, stdout, stderr);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }
            catch (Win32Exception)
            {
            }

            throw;
        }
    }
}

/// <summary>Fallback backend for platforms with no supported OS keychain integration.</summary>
internal sealed class UnavailableRegistrySecretBackend : IRegistrySecretBackend
{
    public Task<string?> ReadSecretAsync(string authority, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new RegistrySecretBackendUnavailableException("No secure OS credential store is available on this platform.");
    }

    public Task WriteSecretAsync(string authority, string secretPayload, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new RegistrySecretBackendUnavailableException("No secure OS credential store is available on this platform.");
    }

    public Task<bool> DeleteSecretAsync(string authority, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new RegistrySecretBackendUnavailableException("No secure OS credential store is available on this platform.");
    }
}

/// <summary>Windows DPAPI backend that stores per-user encrypted blobs without writing plaintext to disk.</summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsDpapiSecretBackend : IRegistrySecretBackend
{
    private const int CryptProtectUiForbidden = 0x01;
    private readonly string _serviceName;
    private readonly string _blobDirectory;

    public WindowsDpapiSecretBackend(string serviceName, string storageDirectory)
    {
        _serviceName = serviceName;
        _blobDirectory = Path.Combine(storageDirectory, "dpapi");
    }

    public async Task<string?> ReadSecretAsync(string authority, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var blobPath = GetBlobPath(authority);
        if (!File.Exists(blobPath))
            return null;

        byte[]? unprotectedBytes = null;
        try
        {
            var protectedBytes = await File.ReadAllBytesAsync(blobPath, cancellationToken).ConfigureAwait(false);
            var entropy = GetEntropy(authority);
            unprotectedBytes = Unprotect(protectedBytes, entropy);
            return RegistryCredentialPayloadCodec.GetStrictUtf8String(unprotectedBytes);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
        catch (RegistryCredentialStoreException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            throw new RegistryCredentialStoreException("Unable to read registry credential from Windows DPAPI storage.");
        }
        finally
        {
            if (unprotectedBytes is not null)
                CryptographicOperations.ZeroMemory(unprotectedBytes);
        }
    }

    public async Task WriteSecretAsync(string authority, string secretPayload, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var plainBytes = RegistryCredentialPayloadCodec.GetStrictUtf8Bytes(secretPayload);
        try
        {
            var entropy = GetEntropy(authority);
            var protectedBytes = Protect(plainBytes, entropy);
            var blobPath = GetBlobPath(authority);
            await AtomicCredentialFileHelper.WriteAllBytesAtomicallyAsync(blobPath, protectedBytes, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (RegistryCredentialStoreException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            throw new RegistryCredentialStoreException("Unable to write registry credential to Windows DPAPI storage.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    public Task<bool> DeleteSecretAsync(string authority, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var blobPath = GetBlobPath(authority);
        if (!File.Exists(blobPath))
            return Task.FromResult(false);

        try
        {
            File.Delete(blobPath);
            return Task.FromResult(true);
        }
        catch (FileNotFoundException)
        {
            return Task.FromResult(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new RegistryCredentialStoreException("Unable to remove registry credential from Windows DPAPI storage.");
        }
    }

    private string GetBlobPath(string authority)
    {
        var keyBytes = Encoding.UTF8.GetBytes($"{_serviceName}\0{authority}");
        var hash = Convert.ToHexString(SHA256.HashData(keyBytes)).ToLowerInvariant();
        return Path.Combine(_blobDirectory, $"{hash}.bin");
    }

    private byte[] GetEntropy(string authority) =>
        Encoding.UTF8.GetBytes($"HelmSharp.Registry.CredentialStore.v1:{_serviceName}:{authority}");

    private static byte[] Protect(byte[] plaintext, byte[] entropy)
    {
        var inputBlob = CreateBlob(plaintext);
        var entropyBlob = CreateBlob(entropy);
        var outputBlob = default(DataBlob);
        try
        {
            if (!CryptProtectData(ref inputBlob, null, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out outputBlob))
                throw new RegistryCredentialStoreException("Windows DPAPI failed to encrypt the registry credential.");

            return CopyAndFreeLocalBlob(ref outputBlob);
        }
        finally
        {
            FreeHGlobalBlob(ref inputBlob, plaintext.Length);
            FreeHGlobalBlob(ref entropyBlob, entropy.Length);
        }
    }

    private static byte[] Unprotect(byte[] ciphertext, byte[] entropy)
    {
        var inputBlob = CreateBlob(ciphertext);
        var entropyBlob = CreateBlob(entropy);
        var outputBlob = default(DataBlob);
        try
        {
            if (!CryptUnprotectData(ref inputBlob, IntPtr.Zero, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out outputBlob))
                throw new RegistryCredentialStoreException("Windows DPAPI failed to decrypt the registry credential.");

            return CopyAndFreeLocalBlob(ref outputBlob);
        }
        finally
        {
            FreeHGlobalBlob(ref inputBlob, ciphertext.Length);
            FreeHGlobalBlob(ref entropyBlob, entropy.Length);
        }
    }

    private static DataBlob CreateBlob(byte[] bytes)
    {
        var pointer = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, pointer, bytes.Length);
        return new DataBlob { Size = bytes.Length, Data = pointer };
    }

    private static void FreeHGlobalBlob(ref DataBlob blob, int length)
    {
        if (blob.Data == IntPtr.Zero)
            return;

        if (length > 0)
            Marshal.Copy(new byte[length], 0, blob.Data, length);

        Marshal.FreeHGlobal(blob.Data);
        blob.Data = IntPtr.Zero;
        blob.Size = 0;
    }

    private static byte[] CopyAndFreeLocalBlob(ref DataBlob blob)
    {
        try
        {
            var result = new byte[blob.Size];
            if (blob.Size > 0)
                Marshal.Copy(blob.Data, result, 0, blob.Size);
            return result;
        }
        finally
        {
            if (blob.Data != IntPtr.Zero)
            {
                if (blob.Size > 0)
                    Marshal.Copy(new byte[blob.Size], 0, blob.Data, blob.Size);
                LocalFree(blob.Data);
                blob.Data = IntPtr.Zero;
                blob.Size = 0;
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int Size;
        public IntPtr Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(
        ref DataBlob dataIn,
        string? dataDescription,
        ref DataBlob optionalEntropy,
        IntPtr reserved,
        IntPtr promptStruct,
        int flags,
        out DataBlob dataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(
        ref DataBlob dataIn,
        IntPtr dataDescription,
        ref DataBlob optionalEntropy,
        IntPtr reserved,
        IntPtr promptStruct,
        int flags,
        out DataBlob dataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr handle);
}

/// <summary>macOS Keychain backend using /usr/bin/security without passing secrets on the command line.</summary>
internal sealed class MacOsKeychainSecretBackend : IRegistrySecretBackend
{
    private const int ErrSecItemNotFound = 44;
    private const int ErrSecNoSuchKeychain = 49;
    private const int ErrSecNoDefaultKeychain = 50;
    // Apple's SecurityTool interactive reader defines MAX_LINE_LEN = 4096 (including terminating NUL).
    private const int MaxInteractiveCommandBytes = 4095;
    private const string SecurityBinary = "/usr/bin/security";
    private readonly string _serviceName;
    private readonly ProcessRunner _runProcess;

    public MacOsKeychainSecretBackend(string serviceName, ProcessRunner? runProcess = null)
    {
        _serviceName = serviceName;
        _runProcess = runProcess ?? CredentialProcessRunner.RunAsync;
    }

    public async Task<string?> ReadSecretAsync(string authority, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var startInfo = new ProcessStartInfo(SecurityBinary);
        startInfo.ArgumentList.Add("find-generic-password");
        startInfo.ArgumentList.Add("-s");
        startInfo.ArgumentList.Add(_serviceName);
        startInfo.ArgumentList.Add("-a");
        startInfo.ArgumentList.Add(authority);
        startInfo.ArgumentList.Add("-w");

        var result = await _runProcess(startInfo, null, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode == ErrSecItemNotFound)
            return null;

        if (result.ExitCode != 0)
            ThrowForFailure(result, "macOS Keychain rejected registry credential lookup.");

        var encoded = result.StandardOutput.Trim();
        try
        {
            var decodedBytes = Convert.FromBase64String(encoded);
            try
            {
                return RegistryCredentialPayloadCodec.GetStrictUtf8String(decodedBytes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(decodedBytes);
            }
        }
        catch (FormatException)
        {
            throw new RegistryCredentialStoreException("Stored registry credential is malformed.");
        }
    }

    public async Task WriteSecretAsync(string authority, string secretPayload, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var payloadBytes = RegistryCredentialPayloadCodec.GetStrictUtf8Bytes(secretPayload);
        string encoded;
        try
        {
            encoded = Convert.ToBase64String(payloadBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(payloadBytes);
        }

        // Interactive mode reads the command from stdin so the secret never appears in process arguments.
        // Reject oversized commands before invoking security -i so readline cannot truncate or overwrite existing entries.
        var command = $"add-generic-password -U -s {_serviceName} -a {authority} -w {encoded}\n";
        if (Encoding.UTF8.GetByteCount(command) > MaxInteractiveCommandBytes)
        {
            throw new RegistryCredentialStoreException(
                "The registry credential exceeds the maximum length supported by the macOS Keychain interactive transport.");
        }

        var startInfo = new ProcessStartInfo(SecurityBinary);
        startInfo.ArgumentList.Add("-i");

        var result = await _runProcess(startInfo, command, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0 || !string.IsNullOrWhiteSpace(result.StandardError))
            ThrowForFailure(result, "macOS Keychain rejected registry credential storage.");
    }

    public async Task<bool> DeleteSecretAsync(string authority, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var startInfo = new ProcessStartInfo(SecurityBinary);
        startInfo.ArgumentList.Add("delete-generic-password");
        startInfo.ArgumentList.Add("-s");
        startInfo.ArgumentList.Add(_serviceName);
        startInfo.ArgumentList.Add("-a");
        startInfo.ArgumentList.Add(authority);

        var result = await _runProcess(startInfo, null, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode == ErrSecItemNotFound)
            return false;

        if (result.ExitCode != 0)
            ThrowForFailure(result, "macOS Keychain rejected registry credential deletion.");

        return true;
    }

    private static void ThrowForFailure(ProcessExecutionResult result, string storeErrorMessage)
    {
        if (result.ExitCode is ErrSecNoSuchKeychain or ErrSecNoDefaultKeychain ||
            result.StandardError.Contains("no default keychain", StringComparison.OrdinalIgnoreCase) ||
            result.StandardError.Contains("could not be found", StringComparison.OrdinalIgnoreCase) &&
            result.StandardError.Contains("keychain", StringComparison.OrdinalIgnoreCase))
        {
            throw new RegistrySecretBackendUnavailableException("macOS Keychain is unavailable on this host.");
        }

        // Preserve secure-store rejection as a store exception so callers never downgrade to plaintext on errors.
        throw new RegistryCredentialStoreException(storeErrorMessage);
    }
}

/// <summary>Linux Secret Service backend using secret-tool with stdin secret transport.</summary>
internal sealed class LinuxSecretServiceBackend : IRegistrySecretBackend
{
    private readonly string _serviceName;
    private readonly ProcessRunner _runProcess;
    private readonly Func<string, string?> _getEnvironmentVariable;

    public LinuxSecretServiceBackend(
        string serviceName,
        ProcessRunner? runProcess = null,
        Func<string, string?>? getEnvironmentVariable = null)
    {
        _serviceName = serviceName;
        _runProcess = runProcess ?? CredentialProcessRunner.RunAsync;
        _getEnvironmentVariable = getEnvironmentVariable ?? Environment.GetEnvironmentVariable;
    }

    public async Task<string?> ReadSecretAsync(string authority, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureSessionBusAvailable();

        var startInfo = new ProcessStartInfo("secret-tool");
        startInfo.ArgumentList.Add("lookup");
        startInfo.ArgumentList.Add("service");
        startInfo.ArgumentList.Add(_serviceName);
        startInfo.ArgumentList.Add("authority");
        startInfo.ArgumentList.Add(authority);

        var result = await _runProcess(startInfo, null, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode == 1 &&
            string.IsNullOrEmpty(result.StandardOutput) &&
            string.IsNullOrWhiteSpace(result.StandardError))
        {
            return null;
        }

        if (result.ExitCode != 0)
            ThrowForFailure(result, "Linux Secret Service rejected registry credential lookup.");

        return result.StandardOutput;
    }

    public async Task WriteSecretAsync(string authority, string secretPayload, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureSessionBusAvailable();

        var startInfo = new ProcessStartInfo("secret-tool");
        startInfo.ArgumentList.Add("store");
        startInfo.ArgumentList.Add("--label=HelmSharp registry credential");
        startInfo.ArgumentList.Add("service");
        startInfo.ArgumentList.Add(_serviceName);
        startInfo.ArgumentList.Add("authority");
        startInfo.ArgumentList.Add(authority);

        var result = await _runProcess(startInfo, secretPayload, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
            ThrowForFailure(result, "Linux Secret Service rejected registry credential storage.");
    }

    public async Task<bool> DeleteSecretAsync(string authority, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var existing = await ReadSecretAsync(authority, cancellationToken).ConfigureAwait(false);
        if (existing is null)
            return false;

        var startInfo = new ProcessStartInfo("secret-tool");
        startInfo.ArgumentList.Add("clear");
        startInfo.ArgumentList.Add("service");
        startInfo.ArgumentList.Add(_serviceName);
        startInfo.ArgumentList.Add("authority");
        startInfo.ArgumentList.Add(authority);

        var result = await _runProcess(startInfo, null, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
            ThrowForFailure(result, "Linux Secret Service rejected registry credential deletion.");

        return true;
    }

    private void EnsureSessionBusAvailable()
    {
        if (string.IsNullOrWhiteSpace(_getEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS")))
            throw new RegistrySecretBackendUnavailableException("Linux Secret Service requires an active D-Bus session.");
    }

    private static void ThrowForFailure(ProcessExecutionResult result, string storeErrorMessage)
    {
        if (IsServiceUnavailableError(result.StandardError))
            throw new RegistrySecretBackendUnavailableException("Linux Secret Service is unavailable on this host.");

        // Treat rejected operations from an active Secret Service as store errors, never as unavailability.
        throw new RegistryCredentialStoreException(storeErrorMessage);
    }

    private static bool IsServiceUnavailableError(string stderr)
    {
        if (string.IsNullOrWhiteSpace(stderr))
            return false;

        return stderr.Contains("Cannot autolaunch D-Bus", StringComparison.OrdinalIgnoreCase) ||
               stderr.Contains("org.freedesktop.DBus.Error.ServiceUnknown", StringComparison.OrdinalIgnoreCase) ||
               stderr.Contains("org.freedesktop.DBus.Error.NoServer", StringComparison.OrdinalIgnoreCase) ||
               stderr.Contains("org.freedesktop.DBus.Error.Spawn", StringComparison.OrdinalIgnoreCase) ||
               stderr.Contains("was not provided by any .service files", StringComparison.OrdinalIgnoreCase) ||
               stderr.Contains("Failed to connect to socket", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Explicit opt-in plaintext file fallback used only when the caller allows insecure fallback.
/// Stores one atomically replaced file per authority so concurrent store instances and processes never clobber
/// unrelated authorities.
/// </summary>
internal sealed class PlaintextFileSecretBackend : IRegistrySecretBackend
{
    private readonly string _serviceName;
    private readonly string _entriesDirectory;

    public PlaintextFileSecretBackend(string serviceName, string storageDirectory)
    {
        _serviceName = serviceName;
        _entriesDirectory = Path.Combine(storageDirectory, "insecure");
    }

    public async Task<string?> ReadSecretAsync(string authority, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entryPath = GetEntryPath(authority);
        if (!File.Exists(entryPath))
            return null;

        try
        {
            var bytes = await File.ReadAllBytesAsync(entryPath, cancellationToken).ConfigureAwait(false);
            return RegistryCredentialPayloadCodec.GetStrictUtf8String(bytes);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
        catch (RegistryCredentialStoreException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new RegistryCredentialStoreException("Unable to read the insecure registry credential fallback entry.");
        }
    }

    public async Task WriteSecretAsync(string authority, string secretPayload, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var bytes = RegistryCredentialPayloadCodec.GetStrictUtf8Bytes(secretPayload);
            var entryPath = GetEntryPath(authority);
            await AtomicCredentialFileHelper.WriteAllBytesAtomicallyAsync(entryPath, bytes, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (RegistryCredentialStoreException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new RegistryCredentialStoreException("Unable to write the insecure registry credential fallback entry.");
        }
    }

    public Task<bool> DeleteSecretAsync(string authority, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entryPath = GetEntryPath(authority);
        if (!File.Exists(entryPath))
            return Task.FromResult(false);

        try
        {
            File.Delete(entryPath);
            return Task.FromResult(true);
        }
        catch (FileNotFoundException)
        {
            return Task.FromResult(false);
        }
        catch (DirectoryNotFoundException)
        {
            return Task.FromResult(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new RegistryCredentialStoreException("Unable to remove the insecure registry credential fallback entry.");
        }
    }

    private string GetEntryPath(string authority)
    {
        var keyBytes = Encoding.UTF8.GetBytes($"{_serviceName}\0{authority}");
        var hash = Convert.ToHexString(SHA256.HashData(keyBytes)).ToLowerInvariant();
        return Path.Combine(_entriesDirectory, $"{hash}.json");
    }
}
