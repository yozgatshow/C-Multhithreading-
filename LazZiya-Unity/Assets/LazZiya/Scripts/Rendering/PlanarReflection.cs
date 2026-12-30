using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LazZiya
{
    /// <summary>
    /// Reflection of the street in wet ground: a second camera below the pavement looks up at the mirrored view.
    /// It is a normal camera (no flipped matrix), so the ground shader finds its picture by projecting
    /// the ground position with this camera's matrix.
    /// </summary>
    public sealed class PlanarReflection
    {
        static readonly Matrix4x4 Bias = new Matrix4x4(
            new Vector4(.5f, 0f, 0f, 0f), new Vector4(0f, .5f, 0f, 0f), new Vector4(0f, 0f, .5f, 0f), new Vector4(.5f, .5f, .5f, 1f));

        readonly Camera source;
        readonly Camera camera;
        RenderTexture texture;
        bool active = true;

        public PlanarReflection(Camera source, Transform parent, int noReflectLayer)
        {
            this.source = source;
            var go = new GameObject("Yansıma kamerası");
            go.transform.SetParent(parent, false);
            camera = go.AddComponent<Camera>();
            camera.depth = source.depth - 10f;
            camera.cullingMask = ~(1 << noReflectLayer);
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .2f;
            camera.farClipPlane = 170f;
            camera.allowMSAA = false;
            camera.allowHDR = true;
            camera.useOcclusionCulling = false;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            RenderPipelineManager.endCameraRendering += AfterCamera;
            SetActive(false);
        }

        public void SetActive(bool on)
        {
            if (active == on) return;
            active = on;
            camera.enabled = on;
            Shader.SetGlobalFloat(ShaderIds.ReflOn, on ? 1f : 0f);
        }

        public void Update(bool on)
        {
            SetActive(on);
            if (!on) return;
            // half the screen; the pipeline's render scale applies to this camera as well
            Resize(Mathf.Max(64, source.pixelWidth / 2), Mathf.Max(64, source.pixelHeight / 2));

            Vector3 position = source.transform.position, forward = source.transform.forward, up = source.transform.up;
            position.y = -position.y;
            forward.y = -forward.y;
            up.y = -up.y;
            camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, up));
            camera.fieldOfView = source.fieldOfView;
            camera.aspect = source.aspect;
            Shader.SetGlobalMatrix(ShaderIds.ReflMatrix, Bias * camera.projectionMatrix * camera.worldToCameraMatrix);
        }

        void Resize(int width, int height)
        {
            if (texture != null && texture.width == width && texture.height == height) return;
            Release();
            texture = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR)
            {
                name = "Yansıma",
                useMipMap = true,
                autoGenerateMips = false,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.Create();
            camera.targetTexture = texture;
            Shader.SetGlobalTexture(ShaderIds.ReflTex, texture);
        }

        /// <summary>The blurred levels are needed as soon as this camera is done.</summary>
        void AfterCamera(ScriptableRenderContext context, Camera finished)
        {
            if (finished == camera && texture != null) texture.GenerateMips();
        }

        /// <summary>Gives the memory back.</summary>
        public void Release()
        {
            if (texture == null) return;
            camera.targetTexture = null;
            texture.Release();
            Object.Destroy(texture);
            texture = null;
        }

        public void Dispose()
        {
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            Release();
            Shader.SetGlobalFloat(ShaderIds.ReflOn, 0f);
            if (camera != null) Object.Destroy(camera.gameObject);
        }
    }
}
