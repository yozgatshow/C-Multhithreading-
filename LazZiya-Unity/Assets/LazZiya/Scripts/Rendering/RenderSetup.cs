using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LazZiya
{
    /// <summary>
    /// Owns the main camera's URP settings, the post volume, the quality tier and the adaptive resolution.
    /// </summary>
    public sealed class RenderSetup
    {
        const int SampleFrames = 90;
        const float SlowFrame = .0215f;      // clearly below 50 frames per second
        const float VerySlowFrame = .030f;
        const float MinScale = .62f;

        public readonly Camera Camera;
        readonly UniversalAdditionalCameraData cameraData;
        readonly PlanarReflection reflection;
        readonly Bloom bloom;
        readonly ColorAdjustments color;
        readonly GameObject volumeObject;

        UniversalRenderPipelineAsset asset;
        float assetScale = 1f;
        float scale = 1f;
        float timeSum;
        int frames;
        bool reflectionsAllowed;
        bool worldVisible = true;

        public float ResolutionScale => scale;
        public bool ReflectionsOn => reflectionsAllowed;

        public RenderSetup(Camera camera, Transform parent, int noReflectLayer)
        {
            Camera = camera;
            camera.nearClipPlane = .12f;
            camera.farClipPlane = 420f;
            camera.fieldOfView = 60f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = true;
            camera.depth = 0f;
            cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderShadows = true;
            cameraData.renderPostProcessing = true;
            reflection = new PlanarReflection(camera, parent, noReflectLayer);

            volumeObject = new GameObject("Görüntü ayarları");
            volumeObject.transform.SetParent(parent, false);
            var volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var source = ResourceBank.Load<VolumeProfile>("Settings/KaralimanVolume");
            if (source != null) volume.sharedProfile = source;
            var profile = volume.profile; // a private copy, the asset stays untouched
            if (!profile.TryGet(out color)) color = profile.Add<ColorAdjustments>();
            color.active = true;
            profile.TryGet(out bloom);
            if (!profile.TryGet(out Tonemapping tone))
            {
                tone = profile.Add<Tonemapping>();
                tone.mode.Override(TonemappingMode.ACES);
            }
        }

        /// <summary>Switches the project quality level and everything this class derives from it.</summary>
        public void ApplyTier(QualityTier tier, QualityProfile profile)
        {
            RestoreAsset();
            QualitySettings.SetQualityLevel((int)tier, true);
            asset = UniversalRenderPipeline.asset;
            assetScale = asset != null ? asset.renderScale : 1f;
            scale = 1f;
            timeSum = 0f;
            frames = 0;
            reflectionsAllowed = profile.Reflections;
            if (bloom != null) bloom.active = profile.Bloom;
        }

        /// <summary>Exposure of the mood; the original divides by .6 inside its ACES curve.</summary>
        public void SetExposure(float exposure) => color.postExposure.Override(Mathf.Log(exposure / .6f, 2f));

        /// <summary>Behind full-screen pages the camera only clears the screen.</summary>
        public void SetWorldVisible(bool visible)
        {
            if (worldVisible == visible) return;
            worldVisible = visible;
            Camera.cullingMask = visible ? ~0 : 0;
            Camera.clearFlags = visible ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            Camera.backgroundColor = Palette.Night;
            cameraData.renderPostProcessing = visible;
            cameraData.renderShadows = visible;
            if (!visible) reflection.SetActive(false);
        }

        /// <summary>Call after the main camera has its final pose for this frame.</summary>
        public void UpdateReflection(float wet)
        {
            reflection.Update(reflectionsAllowed && worldVisible && wet >= .1f);
            if (!reflectionsAllowed) reflection.Release();
        }

        /// <summary>Lowers the resolution, and finally the reflection, when the phone cannot keep up.</summary>
        public void Adapt(float frameTime)
        {
            timeSum += frameTime;
            if (++frames < SampleFrames) return;
            float average = timeSum / frames;
            timeSum = 0f;
            frames = 0;
            if (average <= SlowFrame) return;
            if (reflectionsAllowed && average > VerySlowFrame) reflectionsAllowed = false;
            else if (scale > MinScale) SetScale(Mathf.Max(MinScale, scale * .86f));
            else reflectionsAllowed = false;
        }

        void SetScale(float value)
        {
            scale = value;
            if (asset != null) asset.renderScale = assetScale * scale;
        }

        /// <summary>The pipeline asset is shared, so its own value is put back when leaving.</summary>
        void RestoreAsset()
        {
            if (asset != null) asset.renderScale = assetScale;
            asset = null;
        }

        public void Dispose()
        {
            RestoreAsset();
            reflection.Dispose();
            if (volumeObject != null) Object.Destroy(volumeObject);
        }
    }
}
