using System.Runtime.InteropServices;
using System.Runtime.Versioning;

// Spout is a Windows protocol over Direct3D 11 shared textures and Win32 kernel objects. The high-resolution
// timer a receiver waits on came with Windows 10 1803.
[assembly: SupportedOSPlatform("windows10.0.17134")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
