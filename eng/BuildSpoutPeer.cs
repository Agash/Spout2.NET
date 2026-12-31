#!/usr/bin/env dotnet
// Builds tests/SpoutPeer/bin/<architecture>/spout_peer.exe, the Spout SDK as the other side of the interop tests, from
// the sources in external/Spout2. It needs Visual Studio with the C++ tools.
//
//   dotnet run eng/BuildSpoutPeer.cs [-- x64|arm64]
#:property PublishAot=false
#:property GenerateDocumentationFile=false
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

const string neonAddress = "https://raw.githubusercontent.com/DLTcollab/sse2neon/v1.9.1/sse2neon.h";
const string neonHash = "78632498A57BF7E080E84CB8D74C47CE93B204CECE77EAB79DE2908EB8BC92ED";

string host = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "arm64" : "x64";
string target = args is [var asked] ? asked : host;
if (target is not ("x64" or "arm64"))
{
    return Fail("The architecture is x64 or arm64.");
}

string root = Path.GetFullPath(
    Path.Combine((string)AppContext.GetData("EntryPointFileDirectoryPath")!, "..")
);
string peer = Path.Combine(root, "tests", "SpoutPeer");
string sdk = Path.Combine(root, "external", "Spout2", "SPOUTSDK");
string shared = Path.Combine(sdk, "SpoutGL");
string directX = Path.Combine(sdk, "SpoutDirectX", "SpoutDX");
if (!File.Exists(Path.Combine(directX, "SpoutDX.h")))
{
    return Fail("The Spout SDK is missing: git submodule update --init");
}

if (await FindToolsAsync() is not { } tools)
{
    return Fail("There is no Visual Studio with the C++ tools.");
}

string output = Path.Combine(peer, "bin", target);
_ = Directory.CreateDirectory(output);
List<string> includes = [shared, directX];
if (target == "arm64")
{
    // The SDK's copy routines are SSE, which this header maps to Neon.
    includes.Add(await FetchNeonAsync(Path.Combine(output, "sse2neon")));
}

string[] sources =
[
    Path.Combine(peer, "spout_peer.cpp"),
    Path.Combine(directX, "SpoutDX.cpp"),
    .. new[]
    {
        "SpoutCopy",
        "SpoutDirectX",
        "SpoutFrameCount",
        "SpoutSenderNames",
        "SpoutSharedMemory",
        "SpoutUtils",
    }.Select(name => Path.Combine(shared, name + ".cpp")),
];
string[] libraries =
[
    "d3d11",
    "dxgi",
    "user32",
    "gdi32",
    "shell32",
    "advapi32",
    "comdlg32",
    "ole32",
    "winmm",
];

// The compiler finds its headers and libraries through what vcvarsall.bat sets, so both run in one script.
string arguments = Path.Combine(output, "build.rsp");
await File.WriteAllLinesAsync(
    arguments,
    [
        "/nologo /O2 /EHsc /std:c++17 /Zc:preprocessor /MT /DNDEBUG /DSPOUT_BUILD_STATIC",
        .. includes.Select(static folder => $"/I\"{folder}\""),
        "/Fospout_peer.dir\\ /Fespout_peer.exe",
        .. sources.Select(static source => $"\"{source}\""),
        "/link " + string.Join(' ', libraries.Select(static library => library + ".lib")),
    ]
);
_ = Directory.CreateDirectory(Path.Combine(output, "spout_peer.dir"));
string script = Path.Combine(output, "build.cmd");
await File.WriteAllTextAsync(
    script,
    $"""
    @call "{tools}" {(host == target ? target : $"{host}_{target}")} >nul || exit /b 1
    @cl @build.rsp

    """.ReplaceLineEndings("\r\n")
);
using Process compiler = Process.Start(
    new ProcessStartInfo("cmd", ["/d", "/c", ".\\build.cmd"]) { WorkingDirectory = output }
)!;
await compiler.WaitForExitAsync();
if (compiler.ExitCode != 0)
{
    return Fail("The peer does not compile.");
}

Console.WriteLine(Path.Combine(output, "spout_peer.exe"));
return 0;

static int Fail(string reason)
{
    Console.Error.WriteLine(reason);
    return 1;
}

// vcvarsall.bat of the latest Visual Studio, which its installer's vswhere finds.
static async Task<string?> FindToolsAsync()
{
    string locator = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        "Microsoft Visual Studio",
        "Installer",
        "vswhere.exe"
    );
    if (!File.Exists(locator))
    {
        return null;
    }

    ProcessTextOutput found = await Process.RunAndCaptureTextAsync(
        new ProcessStartInfo(
            locator,
            ["-latest", "-prerelease", "-products", "*", "-property", "installationPath"]
        )
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        }
    );
    string script = Path.Combine(
        found.StandardOutput.Trim(),
        "VC",
        "Auxiliary",
        "Build",
        "vcvarsall.bat"
    );
    return Path.IsPathFullyQualified(script) && File.Exists(script) ? script : null;
}

static async Task<string> FetchNeonAsync(string folder)
{
    string header = Path.Combine(folder, "sse2neon.h");
    if (!File.Exists(header))
    {
        using HttpClient client = new();
        byte[] content = await client.GetByteArrayAsync(neonAddress);
        if (Convert.ToHexString(SHA256.HashData(content)) != neonHash)
        {
            throw new InvalidDataException("sse2neon.h is not the one that was reviewed.");
        }

        _ = Directory.CreateDirectory(folder);
        await File.WriteAllBytesAsync(header, content);
    }

    return folder;
}
