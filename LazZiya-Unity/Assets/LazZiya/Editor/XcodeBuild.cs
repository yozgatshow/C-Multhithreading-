using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LazZiya.EditorTools
{
    /// <summary>One click from this project to an Xcode project in Builds/iOS.</summary>
    static class XcodeBuild
    {
        const string Title = "Laz Ziya";
        const string Folder = "Builds/iOS";
        const string PendingKey = "LazZiya.XcodeBuildPending";
#if UNITY_IOS
        static readonly bool CompiledForIos = true;
#else
        static readonly bool CompiledForIos = false;
#endif

        [MenuItem("Laz Ziya/iPhone için Xcode projesi oluştur", false, 0)]
        static void FromMenu()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog(Title, "Önce oyunu durdur, sonra tekrar dene.", "Tamam");
                return;
            }
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            {
                EditorUtility.DisplayDialog(Title, "Bu Unity kurulumunda iOS desteği yok.\n\nUnity Hub > Installs > bu sürümün yanındaki çark > Add modules > \"iOS Build Support\" kutusunu işaretleyip kur, sonra Unity'yi yeniden aç.", "Tamam");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS && CompiledForIos)
            {
                Build();
                return;
            }
            if (!EditorUtility.DisplayDialog(Title, "Proje önce iOS'a çevrilecek. Dokular iPhone için dönüştürüldüğünden ilk seferde birkaç dakika sürebilir; ardından Xcode projesi kendiliğinden oluşturulur.", "Başla", "Vazgeç")) return;
            SessionState.SetBool(PendingKey, true);
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS && !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS))
            {
                SessionState.EraseBool(PendingKey);
                EditorUtility.DisplayDialog(Title, "iOS'a geçilemedi. Ayrıntılar Console penceresinde.", "Tamam");
                return;
            }
            EditorApplication.delayCall += Continue;
        }

        /// <summary>Switching the platform reloads all scripts; the build goes on from here.</summary>
        [InitializeOnLoadMethod]
        static void AfterReload()
        {
            if (SessionState.GetBool(PendingKey, false)) EditorApplication.delayCall += Continue;
        }

        static void Continue()
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            if (!CompiledForIos || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += Continue;
                return;
            }
            SessionState.EraseBool(PendingKey);
            Build();
        }

        static void Build()
        {
            var report = Run();
            if (report == null) return;
            var summary = report.summary;
            if (summary.result == BuildResult.Cancelled) return;
            if (summary.result != BuildResult.Succeeded)
            {
                EditorUtility.DisplayDialog(Title, $"Xcode projesi oluşturulamadı ({summary.totalErrors} hata).\n\nWindow > General > Console penceresindeki ilk kırmızı satıra bak.", "Tamam");
                return;
            }
            string project = Path.GetFullPath(Path.Combine(Folder, "Unity-iPhone.xcodeproj"));
            bool mac = Application.platform == RuntimePlatform.OSXEditor;
            string steps = mac
                ? "Xcode projesi hazır: " + Folder + "\n\n1. iPhone'u kabloyla bağla, telefonda \"Güven\" de.\n2. Xcode'da solda Unity-iPhone > Signing & Capabilities: Team olarak kendi Apple hesabını seç.\n3. Üstte telefonunu seç ve ▶ düğmesine bas.\n\nTelefon isterse: Ayarlar > Gizlilik ve Güvenlik > Geliştirici Modu'nu aç; ilk açılışta Ayarlar > Genel > VPN ve Aygıt Yönetimi bölümünden hesabına güven."
                : "Xcode projesi hazır: " + Folder + "\n\nBu klasörü bir Mac'e kopyala, Unity-iPhone.xcodeproj dosyasını Xcode ile aç, Signing & Capabilities bölümünde kendi Apple hesabını seç ve ▶ düğmesine bas.";
            if (mac)
            {
                int choice = EditorUtility.DisplayDialogComplex(Title, steps, "Xcode'da aç", "Kapat", "Klasörü göster");
                if (choice == 0) EditorUtility.OpenWithDefaultApp(project);
                else if (choice == 2) EditorUtility.RevealInFinder(project);
            }
            else if (EditorUtility.DisplayDialog(Title, steps, "Klasörü göster", "Kapat")) EditorUtility.RevealInFinder(project);
        }

        static BuildReport Run()
        {
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled && File.Exists(scene.path)).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0) scenes = new[] { EditorLook.ScenePath };
            // a team chosen in Xcode survives the next build: it is read from the old project and only lent to this build
            string ownTeam = PlayerSettings.iOS.appleDeveloperTeamID;
            string lastTeam = string.IsNullOrEmpty(ownTeam) ? TeamOfLastBuild() : null;
            try
            {
                if (lastTeam != null) PlayerSettings.iOS.appleDeveloperTeamID = lastTeam;
                return BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = Folder,
                    target = BuildTarget.iOS,
                    targetGroup = BuildTargetGroup.iOS,
                    options = BuildOptions.None
                });
            }
            finally
            {
                if (lastTeam != null) PlayerSettings.iOS.appleDeveloperTeamID = ownTeam;
            }
        }

        static string TeamOfLastBuild()
        {
            string file = Path.Combine(Folder, "Unity-iPhone.xcodeproj", "project.pbxproj");
            if (!File.Exists(file)) return null;
            var match = Regex.Match(File.ReadAllText(file), "DEVELOPMENT_TEAM = \"?([A-Z0-9]{10})\"?;");
            return match.Success ? match.Groups[1].Value : null;
        }

        /// <summary>Unity -batchmode -projectPath . -buildTarget iOS -executeMethod LazZiya.EditorTools.XcodeBuild.CommandLine</summary>
        public static void CommandLine()
        {
            var report = Run();
            EditorApplication.Exit(report != null && report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
