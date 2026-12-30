using UnityEngine;

namespace LazZiya
{
    /// <summary>
    /// One spot light with two jobs: the beam of the player's car at night,
    /// and a faint fill light on Ziya's face in the close-up.
    /// </summary>
    public sealed class Headlight
    {
        // The original's 750 cd and 1.7 cd fade with distance^-1.15, the shaders let every lamp fade with
        // .645 * distance^-1.7. The factors make both equal ten metres ahead of the car and at arm's length from the face.
        const float BeamIntensity = 750f / Mathf.PI * 5.5f;
        const float FaceIntensity = 1.7f / Mathf.PI * 1.71f;

        readonly Light light;

        public Headlight(Transform parent)
        {
            var go = new GameObject("Far");
            go.transform.SetParent(parent, false);
            light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = Palette.Rgb(0xffe0ae);
            light.range = 46f;
            light.spotAngle = 2f * .52f * Mathf.Rad2Deg;
            light.innerSpotAngle = 2f * .52f * (1f - .65f) * Mathf.Rad2Deg;
            light.shadows = LightShadows.None;
            light.enabled = false;
        }

        /// <summary>Lights the road in front of a car.</summary>
        public void Beam(Car car, bool on)
        {
            light.enabled = on;
            if (!on) return;
            float s = Mathf.Sin(car.Yaw), c = Mathf.Cos(car.Yaw);
            Aim(new Vector3(car.X + s * 2.2f, car.Y + 1.35f, car.Z + c * 2.2f), new Vector3(car.X + s * 18f, car.Y - .2f, car.Z + c * 18f));
            light.intensity = BeamIntensity;
        }

        /// <summary>Lights a face from beside the camera.</summary>
        public void Face(Vector3 camera, Vector3 target, float night)
        {
            light.intensity = FaceIntensity * Mathf.Max(0f, night - .12f);
            light.enabled = light.intensity > 0f;
            Aim(new Vector3(camera.x + .5f, camera.y + .35f, camera.z), target);
        }

        void Aim(Vector3 from, Vector3 to) => light.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
    }
}
