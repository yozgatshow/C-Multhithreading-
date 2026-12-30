using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LazZiya
{
    /// <summary>
    /// All repeated street furniture. Every model is drawn instanced, one group per city region,
    /// so regions outside the view are culled by the engine as a whole.
    /// </summary>
    public sealed class PropField
    {
        const int MaxPerDraw = 500;

        sealed class Group
        {
            public string Kind;
            public int Color;
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
        }

        sealed class Draw
        {
            public Mesh Mesh;
            public RenderParams Params;
            public Matrix4x4[] Matrices;
            public bool InMirror, Glows;
        }

        /// <summary>Divided by the fog's density: the distance at which three percent of the contrast are left.</summary>
        const float FogReach = 1.87f;

        /// <summary>The mirror of the wet street is small and blurred, so it gives up on props earlier.</summary>
        const float MirrorShare = .42f;

        /// <summary>The bare lanterns beside the club door: only the glass of the street light model.</summary>
        public const string LanternOnly = "Lantern";

        /// <summary>Small things that would only cost time in the street reflection.</summary>
        static readonly HashSet<string> Small = new HashSet<string> { "Hydrant", "Trash", "Bench", "Crate", "Barrel", "Phone", "Sandbag" };

        /// <summary>Their shadows are skipped below the best quality.</summary>
        static readonly HashSet<string> LightShadows = new HashSet<string> { "FireEscape", "Awning", "Phone", "Bench", "Trash", "Hydrant", "Tree" };

        readonly Dictionary<string, Group> groups = new Dictionary<string, Group>();
        readonly List<Group> order = new List<Group>();
        readonly List<Draw> draws = new List<Draw>();
        readonly Dictionary<int, Material> awningMaterials = new Dictionary<int, Material>();

        int noReflectLayer;

        public int DrawCount => draws.Count;

        /// <summary>Adds one instance. Position and yaw are already in Unity axes; color is 0xRRGGBB or -1.</summary>
        public void Add(string region, string kind, Vector3 position, float yaw, float scale, int color)
        {
            string key = color < 0 ? kind + "|" + region : kind + "|" + region + "|" + color;
            if (!groups.TryGetValue(key, out var group))
            {
                groups[key] = group = new Group { Kind = kind, Color = color };
                order.Add(group);
            }
            group.Matrices.Add(Matrix4x4.TRS(position, MathX.YawRotation(yaw), new Vector3(scale, scale, scale)));
        }

        /// <summary>Turns the collected instances into draw calls.</summary>
        public void Freeze(bool allShadows, int noReflectLayer)
        {
            draws.Clear();
            this.noReflectLayer = noReflectLayer;
            foreach (var group in order)
            {
                bool small = Small.Contains(group.Kind);
                bool lanternOnly = group.Kind == LanternOnly;
                foreach (var part in ResourceBank.Parts("Props/" + (lanternOnly ? "Lampost" : group.Kind)))
                {
                    bool lamp = part.Name == "lamp";
                    if (lanternOnly && !lamp) continue;
                    var material = lamp ? ResourceBank.Material("Lamp") : group.Kind == "Awning" ? AwningMaterial(group.Color) : ResourceBank.Material("Prop");
                    if (material == null) continue;
                    bool shadow = group.Kind != "WaterTower" && !lamp && (allShadows || !LightShadows.Contains(group.Kind));
                    for (int start = 0; start < group.Matrices.Count; start += MaxPerDraw)
                    {
                        int count = Mathf.Min(MaxPerDraw, group.Matrices.Count - start);
                        var matrices = new Matrix4x4[count];
                        var bounds = new Bounds();
                        for (int i = 0; i < count; i++)
                        {
                            matrices[i] = group.Matrices[start + i] * part.Matrix;
                            var b = TransformBounds(matrices[i], part.Mesh.bounds);
                            if (i == 0) bounds = b;
                            else bounds.Encapsulate(b);
                        }
                        draws.Add(new Draw
                        {
                            Mesh = part.Mesh,
                            Matrices = matrices,
                            InMirror = !small,
                            Glows = lamp,
                            Params = new RenderParams(material)
                            {
                                worldBounds = bounds,
                                layer = small ? noReflectLayer : 0,
                                receiveShadows = true,
                                shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off
                            }
                        });
                    }
                }
            }
        }

        /// <summary>The original squared the cloth's colour together with the stripes; that gives its dark, heavy awnings.</summary>
        Material AwningMaterial(int color)
        {
            if (awningMaterials.TryGetValue(color, out var material)) return material;
            material = ResourceBank.MaterialCopy("Awning");
            if (material != null && color >= 0)
            {
                var cloth = Palette.Rgb(color).linear;
                material.SetColor(ShaderIds.BaseColor, (cloth * cloth).gamma);
            }
            return awningMaterials[color] = material;
        }

        static Bounds TransformBounds(in Matrix4x4 m, Bounds local)
        {
            Vector3 c = m.MultiplyPoint3x4(local.center), e = local.extents;
            var extents = new Vector3(
                Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z,
                Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z,
                Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z);
            return new Bounds(c, extents * 2f);
        }

        /// <summary>Queues the groups for this frame, without those that the fog hides anyway. Lamps shine through it.</summary>
        public void Render(Vector3 eye, float fogDensity)
        {
            float reach = FogReach / Mathf.Max(fogDensity, 1e-5f), mirrorReach = reach * MirrorShare;
            for (int i = 0; i < draws.Count; i++)
            {
                var d = draws[i];
                if (!d.Glows)
                {
                    float distance = Mathf.Sqrt(d.Params.worldBounds.SqrDistance(eye));
                    if (distance > reach) continue;
                    d.Params.layer = d.InMirror && distance < mirrorReach ? 0 : noReflectLayer;
                }
                Graphics.RenderMeshInstanced(in d.Params, d.Mesh, 0, d.Matrices);
            }
        }
    }
}
