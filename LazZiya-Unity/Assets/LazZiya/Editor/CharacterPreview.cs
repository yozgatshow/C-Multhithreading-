using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace LazZiya.EditorTools
{
    /// <summary>Lines up all characters in the scene view. Nothing of it is saved with the scene.</summary>
    [InitializeOnLoad]
    static class CharacterPreview
    {
        const string Menu = "Laz Ziya/Karakterleri sahnede göster";
        const string RootName = "Karakter önizlemesi (kaydedilmez)";
        const float Gap = 1.15f, Half = 9f;
        static readonly string[] Names = { "Woman", "Man", "Goon", "Ziya", "Boss", "Enemy", "Cop", "Gent" };

        static CharacterPreview() => EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.ExitingEditMode) Remove();
        };

        [MenuItem(Menu, true)]
        static bool Check()
        {
            UnityEditor.Menu.SetChecked(Menu, Find() != null);
            return !EditorApplication.isPlaying;
        }

        [MenuItem(Menu, false, 20)]
        static void Toggle()
        {
            if (Remove()) return;
            if (SceneManager.GetActiveScene().path != EditorLook.ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(EditorLook.ScenePath);
            }
            EditorLook.Refresh();

            var root = new GameObject(RootName) { hideFlags = HideFlags.DontSave };
            Ground(root.transform);
            int shown = 0;
            for (int i = 0; i < Names.Length; i++)
            {
                var prefab = Resources.Load<GameObject>("Characters/" + Names[i]);
                if (prefab == null) continue;
                var person = Object.Instantiate(prefab, root.transform);
                person.name = Names[i];
                person.transform.localPosition = new Vector3((i - (Names.Length - 1) * .5f) * Gap, 0f, 0f);
                person.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                Hide(person.transform);
                shown++;
            }
            if (shown == 0) Debug.LogWarning("Resources/Characters içinde karakter bulunamadı.");

            var volume = root.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Resources.Load<VolumeProfile>("Settings/KaralimanVolume");

            var view = SceneView.lastActiveSceneView;
            if (view != null) view.LookAt(new Vector3(0f, 1f, 0f), Quaternion.Euler(6f, 0f, 0f), 3.2f);
        }

        static void Hide(Transform node)
        {
            node.gameObject.hideFlags = HideFlags.DontSave;
            foreach (Transform child in node) Hide(child);
        }

        static void Ground(Transform parent)
        {
            var mesh = new Mesh
            {
                name = "Zemin",
                hideFlags = HideFlags.DontSave,
                vertices = new[] { new Vector3(-Half, 0f, -Half), new Vector3(-Half, 0f, Half), new Vector3(Half, 0f, Half), new Vector3(Half, 0f, -Half) },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 7f), new Vector2(7f, 7f), new Vector2(7f, 0f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            var ground = new GameObject("Zemin") { hideFlags = HideFlags.DontSave };
            ground.transform.SetParent(parent, false);
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            ground.AddComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("Materials/Slab");
        }

        static GameObject Find()
        {
            // objects that are not saved do not count as scene roots everywhere, so look among all of them
            foreach (var volume in Resources.FindObjectsOfTypeAll<Volume>())
                if (volume.gameObject.name == RootName) return volume.gameObject;
            return null;
        }

        static bool Remove()
        {
            var root = Find();
            if (root == null) return false;
            var ground = root.GetComponentInChildren<MeshFilter>();
            if (ground != null && ground.sharedMesh != null && ground.sharedMesh.name == "Zemin") Object.DestroyImmediate(ground.sharedMesh);
            Object.DestroyImmediate(root);
            return true;
        }
    }
}
