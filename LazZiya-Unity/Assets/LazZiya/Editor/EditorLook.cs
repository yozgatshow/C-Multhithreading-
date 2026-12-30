using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LazZiya.EditorTools
{
    /// <summary>
    /// Opens the game scene when the project starts with an empty one, and feeds sky, fog and light values to the shaders
    /// while the game is not running, so the scene view shows materials the way the game does.
    /// </summary>
    [InitializeOnLoad]
    static class EditorLook
    {
        public const string ScenePath = "Assets/LazZiya/Scenes/Karaliman.unity";
        const string StartedKey = "LazZiya.Started";
        const string MoodKey = "LazZiya.PreviewMood";
        const string Menu = "Laz Ziya/Sahne havası/";

        static EditorLook()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += Start;
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.EnteredEditMode) Refresh();
            };
            EditorSceneManager.sceneOpened += (scene, mode) => Refresh();
        }

        static void Start()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += Start;
                return;
            }
            if (!SessionState.GetBool(StartedKey, false))
            {
                SessionState.SetBool(StartedKey, true);
                var scene = SceneManager.GetActiveScene();
                bool untouched = SceneManager.sceneCount == 1 && string.IsNullOrEmpty(scene.path) && !scene.isDirty;
                if (untouched && !EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
            }
            Refresh();
        }

        static MoodKind Current => (MoodKind)SessionState.GetInt(MoodKey, (int)MoodKind.Dusk);

        public static void Refresh()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != ScenePath) return;
            ResourceBank.Reset();
            new Atmosphere(RenderSettings.sun).Set(Current);
            var lamp = ResourceBank.Material("Lamp");
            if (lamp != null) EditorUtility.ClearDirty(lamp); // only a preview value, nothing to save
            ResourceBank.Reset();
            SceneView.RepaintAll();
        }

        static void Choose(MoodKind mood)
        {
            SessionState.SetInt(MoodKey, (int)mood);
            Refresh();
        }

        static bool Mark(string name, MoodKind mood)
        {
            UnityEditor.Menu.SetChecked(Menu + name, Current == mood);
            return !EditorApplication.isPlaying;
        }

        [MenuItem(Menu + "Gündüz", false, 40)] static void Day() => Choose(MoodKind.Day);
        [MenuItem(Menu + "Akşam", false, 41)] static void Dusk() => Choose(MoodKind.Dusk);
        [MenuItem(Menu + "Gece, yağmur", false, 42)] static void Night() => Choose(MoodKind.Night);
        [MenuItem(Menu + "Gündüz", true)] static bool DayCheck() => Mark("Gündüz", MoodKind.Day);
        [MenuItem(Menu + "Akşam", true)] static bool DuskCheck() => Mark("Akşam", MoodKind.Dusk);
        [MenuItem(Menu + "Gece, yağmur", true)] static bool NightCheck() => Mark("Gece, yağmur", MoodKind.Night);
    }
}
