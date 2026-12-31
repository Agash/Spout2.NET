using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Spout2.NET.Tests.Support;

/// <summary>
/// The Spout SDK in a process of its own (tests/SpoutPeer, built by eng/BuildSpoutPeer.cs), as the other side of the
/// interop tests.
/// </summary>
internal sealed class SpoutPeer : IAsyncDisposable
{
    private readonly Process _process;
    private readonly Task _reading;

    private SpoutPeer(Process process, Task reading)
    {
        _process = process;
        _reading = reading;
    }

    private static string Executable { get; } = FindExecutable();

    /// <summary>Starts a sender and returns with its first frame sent. It sends until it is disposed.</summary>
    public static async Task<SpoutPeer> StartSenderAsync(
        string name,
        int width,
        int height,
        CancellationToken cancellationToken
    )
    {
        ProcessStartInfo start = Describe("send", name, Text(width), Text(height));
        start.RedirectStandardInput = true;
        Process process = Process.Start(start)
            ?? throw new InvalidOperationException("The peer did not start.");
        string? line = await process
            .StandardOutput.ReadLineAsync(cancellationToken)
            .AsTask()
            .Within(cancellationToken);
        Assert.AreEqual($"READY {name}", line);

        // It writes a line for every frame, and would stop at a full pipe.
        return new SpoutPeer(
            process,
            process.StandardOutput.BaseStream.CopyToAsync(Stream.Null, CancellationToken.None)
        );
    }

    /// <summary>
    /// Runs a receiver until it has so many new frames. Without a name it follows the active sender.
    /// </summary>
    public static async Task<PeerReceipt> ReceiveAsync(
        string? name,
        int frames,
        CancellationToken cancellationToken
    )
    {
        ProcessStartInfo start = Describe(
            "receive",
            name ?? "-",
            Text(frames),
            Text((int)Waits.Limit.TotalMilliseconds)
        );
        start.RedirectStandardError = true;
        ProcessTextOutput output = await Process.RunAndCaptureTextAsync(start, cancellationToken);
        Assert.AreEqual(0, output.ExitStatus.ExitCode, output.StandardOutput);
        return PeerReceipt.Parse(output.StandardOutput);
    }

    public async ValueTask DisposeAsync()
    {
        _process.StandardInput.Close();
        await _process.WaitForExitAsync().Within(CancellationToken.None);
        await _reading;
        _process.Dispose();
    }

    private static ProcessStartInfo Describe(params string[] arguments)
    {
        Assert.IsTrue(
            File.Exists(Executable),
            $"There is no {Executable}: dotnet run eng/BuildSpoutPeer.cs makes it."
        );
        return new ProcessStartInfo(Executable, arguments)
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
    }

    private static string FindExecutable()
    {
        string folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Spout2.NET.slnx")))
        {
            folder = Path.GetDirectoryName(folder) ?? throw new DirectoryNotFoundException();
        }

        string architecture =
            RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        return Path.Combine(folder, "tests", "SpoutPeer", "bin", architecture, "spout_peer.exe");
    }

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}
