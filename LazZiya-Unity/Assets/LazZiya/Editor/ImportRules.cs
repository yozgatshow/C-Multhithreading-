using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace LazZiya.EditorTools
{
    /// <summary>
    /// Import settings by folder and file name, so a re-exported model or a new texture works without touching the inspector.
    /// What the game relies on is always enforced. Sizes and compression are only chosen on the very first import and can be tuned by hand.
    /// A file whose .meta says "userData: manual" is left alone.
    /// </summary>
    sealed class ImportRules : AssetPostprocessor
    {
        const string Root = "Assets/LazZiya/";
        static readonly Regex NormalMap = new Regex("(_N|_nrm|_NRM|_normal|_Normal)$");
        static readonly Regex LinearMap = new Regex("(_M|_Mask|_mask|_rgh|_rough|_ao|_AO|_LUT)$|^noise");

        public override uint GetVersion() => 1;

        bool Ours => assetPath.StartsWith(Root) && assetImporter.userData != "manual";
        string FileName => Path.GetFileNameWithoutExtension(assetPath);
        bool In(string folder) => assetPath.StartsWith(Root + "Resources/" + folder + "/");

        void OnPreprocessTexture()
        {
            if (!Ours) return;
            var texture = (TextureImporter)assetImporter;
            string name = FileName;
            bool normal = NormalMap.IsMatch(name), linear = LinearMap.IsMatch(name);
            if (normal) texture.textureType = TextureImporterType.NormalMap;
            else
            {
                if (texture.textureType == TextureImporterType.NormalMap) texture.textureType = TextureImporterType.Default;
                texture.sRGBTexture = !linear;
            }

            if (In("UI") || In("Story") || name.EndsWith("_LUT"))
            {
                texture.mipmapEnabled = false;
                texture.npotScale = TextureImporterNPOTScale.None;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.alphaIsTransparency = In("UI");
                if (!In("Story")) texture.textureCompression = TextureImporterCompression.Uncompressed;
            }

            if (!texture.importSettingsMissing) return;
            texture.maxTextureSize = 2048;
            texture.filterMode = texture.mipmapEnabled ? FilterMode.Trilinear : FilterMode.Bilinear;
            if (texture.mipmapEnabled) texture.anisoLevel = In("City") ? 8 : 4;
            if (normal) texture.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        void OnPreprocessModel()
        {
            if (!Ours) return;
            var model = (ModelImporter)assetImporter;
            bool character = In("Characters");
            model.isReadable = true;                 // the game merges and measures meshes
            model.preserveHierarchy = true;
            model.useFileScale = true;
            model.globalScale = 1f;
            model.bakeAxisConversion = false;
            model.meshCompression = ModelImporterMeshCompression.Off;
            model.importAnimation = false;           // bones are moved by code
            model.animationType = ModelImporterAnimationType.None;
            model.optimizeGameObjects = false;
            model.importCameras = false;
            model.importLights = false;
            model.importVisibility = false;
            model.addCollider = false;
            model.importNormals = ModelImporterNormals.Import;
            model.importTangents = character ? ModelImporterTangents.CalculateMikk : ModelImporterTangents.None;
            model.importBlendShapes = character;
            if (character) model.importBlendShapeNormals = ModelImporterNormals.Import;
        }

        /// <summary>Models use the materials of the project, never the plain copies inside the FBX.</summary>
        void OnPostprocessModel(GameObject root)
        {
            if (!Ours) return;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var current = materials[i];
                    if (current == null) continue;
                    string known = AssetDatabase.GetAssetPath(current);
                    if (known.EndsWith(".mat")) continue; // already remapped by the importer
                    string path = ProjectMaterial(current.name);
                    if (path == null) continue;
                    context.DependsOnArtifact(new GUID(AssetDatabase.AssetPathToGUID(path)));
                    var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (material == null) continue;
                    materials[i] = material;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        string ProjectMaterial(string name)
        {
            string shared = Root + "Resources/Materials/";
            if (In("Vehicles"))
            {
                switch (name)
                {
                    case "paint": return shared + "Paint.mat";
                    case "trim": return shared + "Trim.mat";
                    case "glass": return shared + (FileName == "Sedan" ? "Glass.mat" : "GlassDark.mat");
                    case "lightF": return shared + "LightF.mat";
                    case "lightR": return shared + "LightR.mat";
                    case "siren": return shared + "Siren.mat";
                }
                return null;
            }
            if (In("Props")) return shared + (name == "lamp" ? "Lamp.mat" : FileName == "Awning" ? "Awning.mat" : "Prop.mat");
            string folder = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            foreach (string candidate in new[] { $"{folder}/{name}.mat", $"{folder}/Materials/{name}.mat" })
                if (File.Exists(candidate)) return candidate;
            return null;
        }

        void OnPreprocessAudio()
        {
            if (!Ours) return;
            var audio = (AudioImporter)assetImporter;
            string name = FileName;
            var sample = audio.defaultSampleSettings;
            sample.preloadAudioData = true;
            if (name.StartsWith("music"))
            {
                sample.loadType = AudioClipLoadType.Streaming;
                sample.compressionFormat = AudioCompressionFormat.Vorbis;
                sample.quality = .72f;
            }
            else if (name == "rain_loop" || name == "wind_loop")
            {
                sample.loadType = AudioClipLoadType.CompressedInMemory;
                sample.compressionFormat = AudioCompressionFormat.Vorbis;
                sample.quality = .7f;
            }
            else
            {
                // loops keep their exact length as PCM, short effects are cheap as ADPCM
                sample.loadType = AudioClipLoadType.DecompressOnLoad;
                sample.compressionFormat = name.EndsWith("_loop") ? AudioCompressionFormat.PCM : AudioCompressionFormat.ADPCM;
            }
            audio.defaultSampleSettings = sample;
        }
    }
}
