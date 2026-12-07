#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;

namespace TryFurniture
{
    internal sealed class LocalMarketplaceBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 10;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS) return;
            var path = Path.Combine(report.summary.outputPath, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(path);
            // Traced rooms are saved to Documents/Rooms; show them in the Files app.
            plist.root.SetBoolean("UIFileSharingEnabled", true);
            plist.root.SetBoolean("LSSupportsOpeningDocumentsInPlace", true);
            if ((report.summary.options & BuildOptions.Development) != 0)
                plist.root.SetString("NSLocalNetworkUsageDescription",
                    "Connect to your TryFurniture marketplace on the local network during development.");
            plist.WriteToFile(path);
        }
    }
}
#endif
