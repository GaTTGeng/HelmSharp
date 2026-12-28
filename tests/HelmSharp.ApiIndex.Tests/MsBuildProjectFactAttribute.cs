using System.IO.Pipes;
using System.Net.Sockets;

namespace HelmSharp.ApiIndex.Tests;

/// <summary>Marks integration tests that load actual projects through Roslyn's MSBuild host.</summary>
public sealed class MsBuildProjectFactAttribute : FactAttribute
{
    private static readonly Lazy<string?> UnixPipeSkipReason = new(ProbeUnixPipe);

    public MsBuildProjectFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
            Skip = UnixPipeSkipReason.Value;
    }

    private static string? ProbeUnixPipe()
    {
        // Roslyn's out-of-process MSBuild host listens on a .NET named pipe, which
        // uses a Unix-domain socket on Unix. Probe that prerequisite independently.
        try
        {
            using var pipe = new NamedPipeServerStream($"helms-{Guid.NewGuid():N}",
                PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            return null;
        }
        catch (SocketException ex) when (ex.SocketErrorCode is SocketError.AccessDenied
            or SocketError.AddressFamilyNotSupported or SocketError.ProtocolNotSupported
            or SocketError.OperationNotSupported)
        {
            return $"MSBuild integration requires Unix-domain sockets for named pipes; the test environment does not allow them ({ex.SocketErrorCode}).";
        }
    }
}
