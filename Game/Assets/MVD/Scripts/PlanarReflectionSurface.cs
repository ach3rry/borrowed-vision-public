using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Group9.MVD
{
    /// <summary>
    /// 任意朝向的真实平面反射。挂在一块独立镜片 Renderer 上（镜框保留原 PBR 材质），
    /// 用当前游戏相机渲染斜近平面反射，通过 MaterialPropertyBlock 写回镜片材质，不改共享资产。
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1100)]
    public sealed class PlanarReflectionSurface : MonoBehaviour
    {
        [SerializeField] Camera source;
        [SerializeField] Renderer mirrorSurface;
        [Tooltip("镜面平面：local +Z 默认朝房间；相机在另一侧时会自动取反。")]
        [SerializeField] Transform plane;
        [SerializeField] int materialIndex;
        [SerializeField] LayerMask reflectionMask = ~0;
        [SerializeField, Range(256, 1920)] int textureWidth = 960;
        [SerializeField, Range(1, 120)] float maxUpdatesPerSecond = 45f;
        [SerializeField, Min(.1f)] float maxDistance = 8f;
        [SerializeField, Range(.001f, .05f)] float clipOffset = .005f;
        [SerializeField, Min(.5f)] float idleReleaseSeconds = 5f;
        [SerializeField] bool renderShadows = true;

        static readonly int ReflectionTex = Shader.PropertyToID("_ReflectionTex");
        static readonly int ReflectionClip = Shader.PropertyToID("_WorldToReflectionClip");
        static readonly int ReflectionValid = Shader.PropertyToID("_ReflectionValid");
        static bool submitting;
        readonly Plane[] frustum = new Plane[6];
        MaterialPropertyBlock block;
        Camera reflected;
        UniversalAdditionalCameraData reflectedData;
        RenderTexture target;
        float lastVisible, nextUpdate, retryAfter;
        bool valid, loggedFailure, configured;

        public void Configure(Camera view, Renderer surface, Transform surfacePlane, int index = 0)
        {
            source = view;
            mirrorSurface = surface;
            plane = surfacePlane;
            materialIndex = Mathf.Max(0, index);
            configured = false;
            nextUpdate = 0;
            SetInvalid();
        }

        public void SetSource(Camera current)
        {
            if (source == current) return;
            source = current;
            nextUpdate = 0;
            SetInvalid();
        }

        public static Matrix4x4 ReflectionMatrix(Vector3 point, Vector3 normal)
        {
            if (normal.sqrMagnitude < 1e-10f) throw new ArgumentException("Reflection normal must be non-zero.");
            var n = normal.normalized;
            var result = Matrix4x4.identity;
            float d = Vector3.Dot(n, point);
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++) result[i, j] -= 2f * n[i] * n[j];
                result[i, 3] = 2f * d * n[i];
            }
            return result;
        }

        void OnEnable()
        {
            lastVisible = Time.unscaledTime;
            nextUpdate = 0;
            loggedFailure = false;
            SetInvalid();
        }

        bool Configured()
        {
            if (configured && mirrorSurface && plane) return true;
            if (!mirrorSurface)
                mirrorSurface = GetComponent<Renderer>();
            if (!plane) plane = transform;
            if (!source)
            {
                var controller = FindAnyObjectByType<FirstPersonController>();
                if (controller != null) source = controller.View;
            }
            if (!mirrorSurface || !plane || !source || source == reflected || reflectionMask.value == 0) return false;
            var materials = mirrorSurface.sharedMaterials;
            if (materialIndex < 0 || materialIndex >= materials.Length) return false;
            var material = materials[materialIndex];
            configured = material && material.HasProperty(ReflectionTex) && material.HasProperty(ReflectionValid);
            return configured;
        }

        void LateUpdate()
        {
            if (submitting) return;
            float now = Time.unscaledTime;
            if (!Configured())
            {
                SetInvalid();
                if (now - lastVisible > idleReleaseSeconds) Release();
                return;
            }
            Vector3 normal = PlaneNormal();
            if (!Visible(normal))
            {
                SetInvalid();
                if (now - lastVisible > idleReleaseSeconds) Release();
                return;
            }
            lastVisible = now;
            if (valid && target && now < nextUpdate) return;
            if (!valid && now < retryAfter) return;
            nextUpdate = now + 1f / Mathf.Max(1f, maxUpdatesPerSecond);
            int width = Mathf.Clamp(textureWidth, 256, 1920);
            int height = Mathf.Clamp(Mathf.RoundToInt(width / Mathf.Max(.1f, source.aspect)), 128, 2160);
            bool resized = !target || target.width != width || target.height != height || !target.IsCreated();
            bool oldCulling = GL.invertCulling;
            bool surfaceWasEnabled = mirrorSurface.enabled;
            submitting = true;
            try
            {
                EnsureCamera();
                if (resized) EnsureTarget(width, height);
                ConfigureCamera(normal);
                Matrix4x4 gpuClip = GL.GetGPUProjectionMatrix(reflected.projectionMatrix, true) *
                                    reflected.worldToCameraMatrix;
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(reflected, request))
                    throw new InvalidOperationException("Current pipeline does not support single-camera render requests.");
                GL.invertCulling = !oldCulling;
                // The reflection camera must not see the mirror itself (no extra layers required).
                mirrorSurface.enabled = false;
                RenderPipeline.SubmitRenderRequest(reflected, request);
                mirrorSurface.enabled = surfaceWasEnabled;
                Bind(target, gpuClip, true);
                valid = true;
                loggedFailure = false;
            }
            catch (Exception error)
            {
                SetInvalid();
                if (!loggedFailure) Debug.LogException(error, this);
                loggedFailure = true;
                retryAfter = now + 2f;
            }
            finally
            {
                if (mirrorSurface) mirrorSurface.enabled = surfaceWasEnabled;
                GL.invertCulling = oldCulling;
                submitting = false;
            }
        }

        Vector3 PlaneNormal()
        {
            var n = plane.forward.normalized;
            // Mirror meshes can be authored facing either way; the viewer side is always correct.
            if (Vector3.Dot(n, source.transform.position - plane.position) < 0f) n = -n;
            return n;
        }

        bool Visible(Vector3 normal)
        {
            if (!source.isActiveAndEnabled || !mirrorSurface.enabled || !mirrorSurface.gameObject.activeInHierarchy) return false;
            if ((source.cullingMask & (1 << mirrorSurface.gameObject.layer)) == 0) return false;
            if (Vector3.Dot(normal, source.transform.position - plane.position) <= clipOffset) return false;
            if (mirrorSurface.bounds.SqrDistance(source.transform.position) > maxDistance * maxDistance) return false;
            GeometryUtility.CalculateFrustumPlanes(source, frustum);
            return GeometryUtility.TestPlanesAABB(frustum, mirrorSurface.bounds);
        }

        void EnsureCamera()
        {
            if (reflected) return;
            var obj = new GameObject("Planar Mirror Camera") { hideFlags = HideFlags.DontSave };
            obj.transform.SetParent(transform, false);
            reflected = obj.AddComponent<Camera>();
            reflected.enabled = false;
            reflectedData = obj.AddComponent<UniversalAdditionalCameraData>();
        }

        void EnsureTarget(int width, int height)
        {
            SetInvalid();
            if (reflected) reflected.targetTexture = null;
            if (target) { target.Release(); Destroy(target); }
            target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf)
            {
                name = "Mirror RT " + gameObject.name, hideFlags = HideFlags.DontSave,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                useMipMap = false, autoGenerateMips = false, antiAliasing = 1
            };
            if (!target.Create()) throw new InvalidOperationException("Mirror RT allocation failed.");
        }

        void ConfigureCamera(Vector3 normal)
        {
            reflected.CopyFrom(source);
            reflected.enabled = false;
            reflected.targetTexture = target;
            reflected.rect = new Rect(0, 0, 1, 1);
            reflected.aspect = source.aspect;
            reflected.allowHDR = true;
            reflected.allowMSAA = false;
            reflected.useOcclusionCulling = false;
            reflected.depthTextureMode = DepthTextureMode.None;
            reflected.cullingMask = source.cullingMask & reflectionMask.value;
            reflectedData.renderType = CameraRenderType.Base;
            reflectedData.renderShadows = renderShadows;
            reflectedData.renderPostProcessing = false;
            reflectedData.requiresColorOption = CameraOverrideOption.Off;
            reflectedData.requiresDepthOption = CameraOverrideOption.Off;
            reflectedData.antialiasing = AntialiasingMode.None;
            var point = plane.position;
            var reflection = ReflectionMatrix(point, normal);
            reflected.transform.SetPositionAndRotation(
                reflection.MultiplyPoint(source.transform.position),
                Quaternion.LookRotation(reflection.MultiplyVector(source.transform.forward),
                    reflection.MultiplyVector(source.transform.up)));
            var view = source.worldToCameraMatrix * reflection;
            reflected.worldToCameraMatrix = view;
            var cameraPoint = view.MultiplyPoint(point + normal * clipOffset);
            var cameraNormal = view.MultiplyVector(normal).normalized;
            var clip = new Vector4(cameraNormal.x, cameraNormal.y, cameraNormal.z, -Vector3.Dot(cameraPoint, cameraNormal));
            reflected.projectionMatrix = source.CalculateObliqueMatrix(clip);
            reflected.ResetCullingMatrix();
        }

        void Bind(Texture texture, Matrix4x4 matrix, bool active)
        {
            if (!mirrorSurface) return;
            block ??= new MaterialPropertyBlock();
            mirrorSurface.GetPropertyBlock(block, materialIndex);
            block.SetTexture(ReflectionTex, texture ? texture : Texture2D.blackTexture);
            block.SetMatrix(ReflectionClip, matrix);
            block.SetFloat(ReflectionValid, active ? 1f : 0f);
            mirrorSurface.SetPropertyBlock(block, materialIndex);
        }

        void SetInvalid()
        {
            valid = false;
            Bind(Texture2D.blackTexture, Matrix4x4.identity, false);
        }

        void Release()
        {
            if (reflected) Destroy(reflected.gameObject);
            reflected = null;
            if (target) { target.Release(); Destroy(target); }
            target = null;
        }

        void OnDestroy()
        {
            if (mirrorSurface != null)
            {
                var block = new MaterialPropertyBlock();
                mirrorSurface.GetPropertyBlock(block, materialIndex);
                block.SetTexture(ReflectionTex, Texture2D.blackTexture);
                block.SetFloat(ReflectionValid, 0f);
                mirrorSurface.SetPropertyBlock(block, materialIndex);
            }
            Release();
        }
    }
}
