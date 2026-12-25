using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Group9.MVD
{
    [DefaultExecutionOrder(1000)]
    public sealed class PlanarPuddleReflection : MonoBehaviour
    {
        public Camera Source;
        public Material[] WaterMaterials;
        public float PlaneY = .015f;
        public float MaxUpdatesPerSecond = 15;
        public int Width = 960, Height = 540;
        public LayerMask ReflectionMask = (1 << 0) | (1 << 8) | (1 << 9);
        public RenderTexture ReflectionTexture => texture;
        Camera reflection;
        RenderTexture texture;
        float nextUpdate;
        bool rendering;

        void Start()
        {
            if (Source == null || WaterMaterials == null || WaterMaterials.Length == 0)
                throw new InvalidOperationException("水洼反射需要 Source 和 WaterMaterials。");
            foreach (Material material in WaterMaterials)
                if (material == null || !material.HasProperty("_ReflectionTex"))
                    throw new InvalidOperationException("水洼材质必须支持 _ReflectionTex。");
            var cameraObject = new GameObject("Puddle Reflection Camera") { hideFlags = HideFlags.DontSave };
            cameraObject.transform.SetParent(transform, false);
            reflection = cameraObject.AddComponent<Camera>();
            reflection.enabled = false;
            var data = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            data.antialiasing = AntialiasingMode.None;
            EnsureTexture();
        }

        void EnsureTexture()
        {
            int width = Mathf.Clamp(Width, 128, 960), height = Mathf.Clamp(Height, 72, 540);
            if (texture != null && texture.width == width && texture.height == height) return;
            if (texture != null) { texture.Release(); Destroy(texture); }
            texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "RainyTown Shared Planar Reflection", hideFlags = HideFlags.DontSave,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                useMipMap = false, autoGenerateMips = false, antiAliasing = 1
            };
            if (!texture.Create()) throw new InvalidOperationException("无法创建水洼反射 RenderTexture。");
            foreach (Material material in WaterMaterials) material.SetTexture("_ReflectionTex", texture);
        }

        void LateUpdate()
        {
            if (reflection == null || rendering || Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + 1f / Mathf.Clamp(MaxUpdatesPerSecond, 1, 15);
            EnsureTexture();
            reflection.CopyFrom(Source);
            reflection.enabled = false;
            reflection.targetTexture = texture;
            reflection.cullingMask = ReflectionMask.value & ~((1 << 2) | (1 << 10) | (1 << 11));
            reflection.allowHDR = false;
            reflection.allowMSAA = false;
            reflection.useOcclusionCulling = false;
            reflection.depthTextureMode = DepthTextureMode.None;
            // 反射矩阵保留镜像的手性，斜近平面剔除水面以下几何体。
            Matrix4x4 mirror = Matrix4x4.identity;
            mirror.m11 = -1;
            mirror.m13 = 2 * PlaneY;
            Vector3 position = Source.transform.position;
            position.y = 2 * PlaneY - position.y;
            Vector3 forward = Source.transform.forward; forward.y = -forward.y;
            Vector3 up = Source.transform.up; up.y = -up.y;
            reflection.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, up));
            reflection.worldToCameraMatrix = Source.worldToCameraMatrix * mirror;
            Matrix4x4 view = reflection.worldToCameraMatrix;
            Vector3 clipPoint = view.MultiplyPoint(new Vector3(0, PlaneY + .015f, 0));
            Vector3 clipNormal = view.MultiplyVector(Vector3.up).normalized;
            Vector4 clip = new Vector4(clipNormal.x, clipNormal.y, clipNormal.z, -Vector3.Dot(clipPoint, clipNormal));
            reflection.projectionMatrix = Source.CalculateObliqueMatrix(clip);
            Matrix4x4 worldToClip = GL.GetGPUProjectionMatrix(reflection.projectionMatrix, true) * view;
            bool previousCulling = GL.invertCulling;
            rendering = true;
            try
            {
                GL.invertCulling = !previousCulling;
                RenderPipeline.SubmitRenderRequest(reflection, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                foreach (Material material in WaterMaterials) material.SetMatrix("_WorldToReflectionClip", worldToClip);
            }
            finally
            {
                GL.invertCulling = previousCulling;
                rendering = false;
            }
        }

        void OnDestroy()
        {
            if (WaterMaterials != null)
                foreach (Material material in WaterMaterials)
                    if (material != null && material.GetTexture("_ReflectionTex") == texture)
                        material.SetTexture("_ReflectionTex", null);
            if (texture != null) { texture.Release(); Destroy(texture); }
            if (reflection != null) Destroy(reflection.gameObject);
        }
    }
}
