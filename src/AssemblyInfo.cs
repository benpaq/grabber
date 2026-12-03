// Version and publisher details. The compiler turns these into the exe's "Details" tab
// (Properties > Details in Explorer). Antivirus heuristics are more suspicious of exes without them.
using System.Reflection;
using System.Runtime.InteropServices;
using Grabber;

[assembly: AssemblyTitle("Grabber")]
[assembly: AssemblyDescription("A friendly window for yt-dlp")]
[assembly: AssemblyCompany("benpaq")]
[assembly: AssemblyProduct("Grabber")]
[assembly: AssemblyCopyright("Copyright (c) 2026 benpaq")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion(AppInfo.Version)]
[assembly: AssemblyInformationalVersion(AppInfo.Version)]
[assembly: ComVisible(false)]
[assembly: Guid("6f6e6c33-2a8b-4c1e-9d7a-3b5f0f6a9e21")]
