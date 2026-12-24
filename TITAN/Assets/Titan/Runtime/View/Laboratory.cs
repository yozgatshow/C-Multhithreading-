using Titan.Geometry.Models;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Titan.Runtime
{
    /// <summary>
    /// Everything that stands still: room, furniture, test stand, lamps, reflections and image settings. Light levels are real ones, so
    /// materials can use measured values.
    /// </summary>
    internal static class Laboratory
    {
        /// <summary>Luminous flux of one ceiling lamp, lm. Four of them give about 600 lx on the bench, usual for fine work.</summary>
        private const float LampFlux = 9000f;

        /// <summary>Neutral white, K.</summary>
        private const float LampTemperature = 6000f;

        /// <summary>Exposure of a camera set for this room, EV at ISO 100.</summary>
        private const float Exposure = 7.6f;

        /// <summary>Luminance that walls, ceiling and floor send back into the room, cd/m². It stands in for bounced light.</summary>
        private const float BouncedLuminance = 42f;

        public static void Build(Transform parent, MaterialPalette palette)
        {
            ModelView.Create("Room", parent, palette, LaboratoryModel.CreateRoom());
            ModelView.Create("Furniture", parent, palette, LaboratoryModel.CreateFurniture());
            ModelView stand = ModelView.Create("Test Stand", parent, palette, TestStandModel.Create());
            stand.transform.localPosition = MeshConversion.ToUnity(LaboratoryModel.JointPosition);

            foreach (System.Numerics.Vector3 position in LaboratoryModel.LuminairePositions)
            {
                AddLamp(parent, MeshConversion.ToUnity(position));
            }

            AddImageSettings(parent);
            AddReflections(parent);
        }

        private static void AddLamp(Transform parent, Vector3 position)
        {
            var lamp = new GameObject("Lamp");
            lamp.transform.SetParent(parent, false);

            // An area light shines along its Z axis. Just below the diffuser, or the diffuser would shadow it.
            lamp.transform.SetLocalPositionAndRotation(position + 0.02f * Vector3.down, Quaternion.Euler(90f, 0f, 0f));
            HDAdditionalLightData data = lamp.AddHDLight(LightType.Rectangle);
            var light = lamp.GetComponent<Light>();
            light.areaSize = new Vector2(LaboratoryModel.LuminaireSize.X, LaboratoryModel.LuminaireSize.Y);
            light.lightUnit = LightUnit.Lumen;
            light.intensity = LightUnitUtils.ConvertIntensity(light, LampFlux, LightUnit.Lumen, LightUnit.Nits);
            light.useColorTemperature = true;
            light.colorTemperature = LampTemperature;
            light.color = Color.white;
            light.range = 9f;
            light.shadows = LightShadows.Soft;
            data.affectsVolumetric = false;
        }

        private static void AddImageSettings(Transform parent)
        {
            var settings = new GameObject("Image Settings");
            settings.transform.SetParent(parent, false);
            var volume = settings.AddComponent<Volume>();
            volume.isGlobal = true;
            VolumeProfile profile = volume.profile;

            var exposure = profile.Add<Exposure>();
            exposure.mode.Override(ExposureMode.Fixed);
            exposure.fixedExposure.Override(Exposure);

            // The room is closed, so nobody sees this sky. It only supplies the light that would bounce off the walls.
            var environment = profile.Add<VisualEnvironment>();
            environment.skyType.Override((int)SkyType.Gradient);
            environment.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            var sky = profile.Add<GradientSky>();
            sky.top.Override(new Color(0.95f, 0.98f, 1.00f));
            sky.middle.Override(new Color(0.80f, 0.82f, 0.84f));
            sky.bottom.Override(new Color(0.42f, 0.41f, 0.40f));
            sky.skyIntensityMode.Override(SkyIntensityMode.Multiplier);
            sky.multiplier.Override(BouncedLuminance);

            var occlusion = profile.Add<ScreenSpaceAmbientOcclusion>();
            occlusion.intensity.Override(1.2f);
            occlusion.radius.Override(0.5f);

            var reflection = profile.Add<ScreenSpaceReflection>();
            reflection.enabled.Override(true);
            reflection.reflectSky.Override(false);

            var tonemapping = profile.Add<Tonemapping>();
            tonemapping.mode.Override(TonemappingMode.Neutral);

            var bloom = profile.Add<Bloom>();
            bloom.intensity.Override(0.05f);

            // The project's default settings blur motion. On a measuring instrument the arm has to stay sharp.
            var motionBlur = profile.Add<MotionBlur>();
            motionBlur.intensity.Override(0f);
        }

        /// <summary>Metal needs something to reflect. The probe takes one picture of the finished room when the scene starts.</summary>
        private static void AddReflections(Transform parent)
        {
            var size = new Vector3(
                LaboratoryModel.RoomRight - LaboratoryModel.RoomLeft,
                LaboratoryModel.RoomHeight,
                LaboratoryModel.RoomBack - LaboratoryModel.RoomFront);
            var centre = new Vector3(
                0.5f * (LaboratoryModel.RoomRight + LaboratoryModel.RoomLeft),
                0.5f * LaboratoryModel.RoomHeight,
                0.5f * (LaboratoryModel.RoomBack + LaboratoryModel.RoomFront));

            var probeObject = new GameObject("Reflections");
            probeObject.transform.SetParent(parent, false);
            probeObject.transform.localPosition = centre;
            probeObject.AddComponent<ReflectionProbe>();
            var probe = probeObject.AddComponent<HDAdditionalReflectionData>();

            // A new probe resets its settings when it wakes up, and it registers itself by mode when it is enabled. So it has to wake up
            // first, get its settings next and be enabled once more at the end.
            probeObject.SetActive(false);
            probe.mode = ProbeSettings.Mode.Realtime;
            probe.realtimeMode = ProbeSettings.RealtimeMode.OnEnable;
            probe.influenceVolume.shape = InfluenceShape.Box;
            probe.influenceVolume.boxSize = size;
            probeObject.SetActive(true);
        }
    }
}
