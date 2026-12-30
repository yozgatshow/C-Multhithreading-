using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LazZiya
{
    /// <summary>
    /// The body on screen: a skinned model from Resources/Characters whose bones are posed by code
    /// (<see cref="HumanPoser"/>, <see cref="HumanFace"/>, <see cref="CoatRig"/>), plus the gun in its hands.
    /// </summary>
    public sealed class HumanVisual
    {
        static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        static readonly Dictionary<string, int> BoneIndex = BuildBoneIndex();
        static readonly Vector3 TommyMuzzle = new Vector3(0f, .062f, .58f), RevolverMuzzle = new Vector3(0f, .052f, .23f);

        // coats and hats of passers-by come in several colours: linear factors for the wool that the mask map marks
        static readonly int ClothTint = Shader.PropertyToID("_ClothTint");
        static readonly Dictionary<string, Vector3[]> Wardrobe = new Dictionary<string, Vector3[]>
        {
            [HumanTypes.Man] = new[] { Vector3.one, new Vector3(1.30f, .96f, .62f), new Vector3(.92f, 1.02f, .66f), new Vector3(.48f, .47f, .50f) },
            [HumanTypes.Gent] = new[] { Vector3.one, new Vector3(2.30f, 1.42f, .66f), new Vector3(.66f, .52f, .42f), new Vector3(1.25f, .70f, .36f) },
            [HumanTypes.Woman] = new[] { Vector3.one, new Vector3(.13f, 2.4f, 2.7f), new Vector3(.24f, 5.6f, 1.45f), new Vector3(1.75f, 13.5f, 3.3f) },
        };
        static int looks;

        struct FaceMesh
        {
            public SkinnedMeshRenderer Renderer;
            public int[] Shape;
        }

        readonly string type;
        readonly Transform body, gunHolder;
        readonly Transform[] bones = new Transform[HumanRig.Count];
        readonly Matrix4x4 hipSpace = Matrix4x4.identity;
        readonly HumanShape shape;
        readonly HumanRig rig;
        readonly HumanPoser poser;
        readonly HumanFace face;
        readonly CoatRig coat;
        readonly List<FaceMesh> faces = new List<FaceMesh>();
        readonly Renderer hat, hairUnderHat;
        readonly Dictionary<GunKind, GameObject> guns = new Dictionary<GunKind, GameObject>();
        GunKind shown = GunKind.None;
        float waiting;
        bool posed, fingersSet, farFrame;

        public GameObject Root { get; }
        /// <summary>Length of this person's steps, see <see cref="Gait.PhaseRate"/>.</summary>
        public float Stride => shape.Stride;
        public bool HasHat => hat != null;
        public bool HatOn { get; private set; } = true;
        public Vector3 Muzzle => gunHolder.TransformPoint(shown == GunKind.Tommy ? TommyMuzzle : RevolverMuzzle);
        public Vector3 HeadPosition => body.TransformPoint(rig != null ? rig.Joint[HumanRig.Head] + rig.World[HumanRig.Head] * new Vector3(0f, .035f, .04f) : new Vector3(0f, 1.635f, 0f));

        public HumanVisual(string type, Transform parent)
        {
            this.type = type;
            shape = HumanShape.For(type);
            Root = new GameObject(type);
            Root.transform.SetParent(parent, false);
            body = NewChild("body", Root.transform);
            gunHolder = NewChild("gun", body);
            var prefab = ResourceBank.Load<GameObject>("Characters/" + type);
            if (prefab == null) return;

            var model = Object.Instantiate(prefab, body, false);
            model.name = "model";
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (BoneIndex.TryGetValue(t.name, out int i) && bones[i] == null) bones[i] = t;
            rig = BuildRig(out hipSpace);
            poser = new HumanPoser(rig, shape);
            face = new HumanFace(shape.Smile);
            if (rig.Has[HumanRig.Coat]) coat = new CoatRig(rig, CoatEnds(), shape);

            var clothes = Dress(type);
            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Prepare(renderer);
                if (clothes != null && renderer.name.EndsWith("_Body")) renderer.sharedMaterial = clothes;
                if (renderer.name.EndsWith("_Hat")) hat = renderer;
                else if (renderer.name.EndsWith("_HairTop")) hairUnderHat = renderer;
            }
            SetHat(hat != null);
        }

        static Transform NewChild(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Dictionary<string, int> BuildBoneIndex()
        {
            var index = new Dictionary<string, int>(HumanRig.Count);
            for (int i = 0; i < HumanRig.Count; i++) index[HumanRig.Names[i]] = i;
            return index;
        }

        /// <summary>Reads the bind pose, whatever axes and scales the import left on the nodes.</summary>
        HumanRig BuildRig(out Matrix4x4 toHipParent)
        {
            int n = HumanRig.Count;
            var position = new Vector3[n];
            var rotation = new Quaternion[n];
            var parent = new Quaternion[n];
            var has = new bool[n];
            Quaternion toBody = Quaternion.Inverse(body.rotation);
            for (int i = 0; i < n; i++)
            {
                rotation[i] = parent[i] = Quaternion.identity;
                var bone = bones[i];
                if (bone == null) continue;
                has[i] = true;
                position[i] = body.InverseTransformPoint(bone.position);
                rotation[i] = toBody * bone.rotation;
                parent[i] = toBody * bone.parent.rotation;
            }
            toHipParent = has[HumanRig.Hips] ? bones[HumanRig.Hips].parent.worldToLocalMatrix * body.localToWorldMatrix : Matrix4x4.identity;
            return new HumanRig(position, rotation, parent, has, shape.Abduction);
        }

        /// <summary>The model has no bones at the hem, so the last links are as long as the ones above them.</summary>
        Vector3[] CoatEnds()
        {
            var ends = new Vector3[HumanRig.CoatChains];
            for (int c = 0; c < ends.Length; c++)
            {
                int last = HumanRig.Coat + c * HumanRig.CoatLinks + HumanRig.CoatLinks - 1;
                ends[c] = rig.Rest[last] + (rig.Rest[last] - rig.Rest[last - 1]) * .95f;
            }
            return ends;
        }

        void Prepare(SkinnedMeshRenderer renderer)
        {
            var material = MaterialFor(renderer.name);
            if (material != null) renderer.sharedMaterial = material;
            bool lens = renderer.name.EndsWith("_Lens");
            renderer.shadowCastingMode = lens ? ShadowCastingMode.Off : ShadowCastingMode.On;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.skinnedMotionVectors = false;
            renderer.updateWhenOffscreen = false;
            // one box for every pose, a gun included
            if (bones[HumanRig.Hips] != null) renderer.rootBone = bones[HumanRig.Hips];
            renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.5f);

            var mesh = renderer.sharedMesh;
            if (mesh == null || mesh.blendShapeCount == 0) return;
            var shapes = new int[HumanFace.Count];
            for (int i = 0; i < shapes.Length; i++) shapes[i] = mesh.GetBlendShapeIndex(HumanFace.Names[i]);
            faces.Add(new FaceMesh { Renderer = renderer, Shape = shapes });
        }

        /// <summary>Mesh "Ziya_Hat" wears material "Ziya_Coat" and so on; eyes and lenses are shared by everybody.</summary>
        static Material MaterialFor(string mesh)
        {
            int cut = mesh.LastIndexOf('_');
            if (cut < 0) return null;
            string who = mesh.Substring(0, cut), part = mesh.Substring(cut + 1);
            switch (part)
            {
                case "Hat": part = who == HumanTypes.Ziya ? "Coat" : "Body"; break;
                case "Glasses": part = "Suit"; break;
                case "HairTop": part = "Hair"; break;
                case "Eyes": who = HumanTypes.Ziya; part = "Eye"; break;
                case "Lens": who = HumanTypes.Ziya; break;
            }
            string name = who + "_" + part;
            if (!Materials.TryGetValue(name, out var material) || material == null) Materials[name] = material = ResourceBank.Load<Material>("Characters/" + name);
            return material;
        }

        /// <summary>The next colour of coat for a passer-by, null for everybody else. The materials are shared.</summary>
        static Material Dress(string type)
        {
            if (!Wardrobe.TryGetValue(type, out var tints)) return null;
            int look = looks++ % tints.Length;
            var original = MaterialFor(type + "_Body");
            if (look == 0 || original == null) return original;
            string name = type + "_Body " + look;
            if (Materials.TryGetValue(name, out var material) && material != null) return material;
            Vector3 t = tints[look];
            material = new Material(original) { name = name };
            material.SetColor(ClothTint, new Color(t.x, t.y, t.z).gamma);
            Materials[name] = material;
            return material;
        }

        public void SetVisible(bool visible)
        {
            if (Root.activeSelf == visible) return;
            Root.SetActive(visible);
            posed = false;
            coat?.Restart();
        }

        public void SetHat(bool on)
        {
            HatOn = on;
            if (hat != null) hat.enabled = on;
            if (hairUnderHat != null) hairUnderHat.enabled = !on;
        }

        public void Arm(GunKind gun)
        {
            if (guns.TryGetValue(shown, out var old)) old.SetActive(false);
            shown = gun;
            if (gun == GunKind.None) return;
            if (!guns.TryGetValue(gun, out var model))
            {
                model = NewChild(gun.ToString(), gunHolder).gameObject;
                foreach (var part in ResourceBank.Parts("Props/" + gun))
                {
                    var piece = NewChild(part.Name, model.transform);
                    piece.localPosition = part.Matrix.GetColumn(3);
                    piece.localRotation = part.Matrix.rotation;
                    piece.localScale = part.Matrix.lossyScale;
                    piece.gameObject.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                    var renderer = piece.gameObject.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = ResourceBank.Material("Trim");
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                }
                guns[gun] = model;
            }
            model.SetActive(true);
        }

        public void Tick(in HumanState s, float dt, int lod)
        {
            Root.transform.SetPositionAndRotation(s.Pos, MathX.YawRotation(s.Yaw));
            if (rig == null || !Root.activeInHierarchy && posed) return;

            // people far away are posed every other frame
            waiting += dt;
            farFrame = !farFrame;
            if (lod >= 2 && farFrame && posed && !s.Dead) return;
            float step = Mathf.Min(waiting, .1f);
            waiting = 0f;

            if (lod == 0)
            {
                face.Tick(in s, shown != GunKind.None, step);
                poser.EyeYaw = face.EyeYaw;
                poser.EyePitch = face.EyePitch;
                ShowFace();
            }
            poser.Tick(in s, shown, step);
            body.localPosition = poser.BodyPosition;
            body.localRotation = poser.BodyRotation;
            gunHolder.localPosition = poser.GunPosition;
            gunHolder.localRotation = poser.GunRotation;
            if (gunHolder.gameObject.activeSelf != poser.GunVisible) gunHolder.gameObject.SetActive(poser.GunVisible);
            coat?.Tick(body.position, body.rotation, s.Pos.y + .02f, poser.Sitting, shape.CoatStiffness, step);

            bool fingers = !fingersSet || lod < 2 && poser.FingersMoved;
            bones[HumanRig.Hips].localPosition = hipSpace.MultiplyPoint3x4(rig.Joint[HumanRig.Hips]);
            Write(0, HumanRig.Fingers);
            if (fingers) Write(HumanRig.Fingers, HumanRig.Coat);
            if (coat != null) Write(HumanRig.Coat, HumanRig.Count);
            fingersSet = posed = true;
        }

        void Write(int from, int to)
        {
            for (int i = from; i < to; i++)
                if (rig.Has[i]) bones[i].localRotation = rig.LocalRotation(i);
        }

        void ShowFace()
        {
            for (int f = 0; f < faces.Count; f++)
            {
                var mesh = faces[f];
                for (int i = 0; i < mesh.Shape.Length; i++)
                    if (mesh.Shape[i] >= 0) mesh.Renderer.SetBlendShapeWeight(mesh.Shape[i], face.Weight[i] * 100f);
            }
        }

        public void Dispose()
        {
            if (Root != null) Object.Destroy(Root);
        }
    }
}
