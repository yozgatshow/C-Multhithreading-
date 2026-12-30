using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LazZiya
{
    /// <summary>Soft dark spots under people and cars that keep them on the ground when the sun is hidden.</summary>
    public sealed class ContactShadows
    {
        const int MaxPeople = 64, MaxCars = 48;

        readonly Mesh personMesh, carMesh;
        readonly Matrix4x4[] people = new Matrix4x4[MaxPeople];
        readonly Matrix4x4[] cars = new Matrix4x4[MaxCars];
        readonly RenderParams renderParams;
        readonly bool usable;
        int peopleCount, carCount;

        public ContactShadows(int layer)
        {
            personMesh = Quad(1.25f, 1.25f);
            carMesh = Quad(3f, 6.2f);
            var material = ResourceBank.Material("Blob");
            usable = material != null;
            if (!usable) return;
            renderParams = new RenderParams(material)
            {
                layer = layer, receiveShadows = false, shadowCastingMode = ShadowCastingMode.Off, worldBounds = SpriteMesh.Everywhere
            };
        }

        static Mesh Quad(float width, float length)
        {
            float x = width * .5f, z = length * .5f;
            var mesh = new Mesh { name = "Gölge lekesi" };
            mesh.SetVertices(new List<Vector3> { new Vector3(-x, 0, -z), new Vector3(-x, 0, z), new Vector3(x, 0, z), new Vector3(x, 0, -z) });
            mesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
            mesh.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Update(List<Human> humans, List<Car> allCars)
        {
            peopleCount = carCount = 0;
            for (int i = 0; i < humans.Count && peopleCount < MaxPeople; i++)
            {
                var h = humans[i];
                if (h.Car != null || !h.Visible) continue;
                float scale = h.Dead ? 1.5f : 1f;
                people[peopleCount++] = Matrix4x4.TRS(new Vector3(h.Pos.x, h.Pos.y + .02f, h.Pos.z), Quaternion.identity, new Vector3(scale, scale, scale));
            }
            for (int i = 0; i < allCars.Count && carCount < MaxCars; i++)
            {
                var c = allCars[i];
                if (!c.Visible) continue;
                cars[carCount++] = Matrix4x4.TRS(new Vector3(c.X, c.Y + .018f, c.Z), MathX.YawRotation(c.Yaw), Vector3.one);
            }
        }

        public void Render()
        {
            if (!usable) return;
            if (peopleCount > 0) Graphics.RenderMeshInstanced(in renderParams, personMesh, 0, people, peopleCount);
            if (carCount > 0) Graphics.RenderMeshInstanced(in renderParams, carMesh, 0, cars, carCount);
        }
    }
}
