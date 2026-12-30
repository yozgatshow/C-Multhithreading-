#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace LazZiya.EditorTools
{
    /// <summary>Last touches to the Info.plist of the generated Xcode project.</summary>
    static class XcodeInfo
    {
        [PostProcessBuild(100)]
        static void OnBuilt(BuildTarget target, string folder)
        {
            if (target != BuildTarget.iOS) return;
            string file = Path.Combine(folder, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(file);
            var root = plist.root;
            root.SetBoolean("ITSAppUsesNonExemptEncryption", false); // no encryption question in App Store Connect
            root.SetBoolean("UIRequiresFullScreen", true);           // landscape only, so no split view on iPad
            root.SetString("LSApplicationCategoryType", "public.app-category.action-games");
            root.SetString("CFBundleDevelopmentRegion", "tr");
            root.CreateArray("CFBundleLocalizations").AddString("tr");
            root.values.Remove("UIApplicationExitsOnSuspend");       // rejected by the App Store
            plist.WriteToFile(file);
        }
    }
}
#endif
