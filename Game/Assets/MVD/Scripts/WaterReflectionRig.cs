using UnityEngine;

namespace Group9.MVD
{
    /// <summary>「水里有环、天上没有」的机关：独立镜像相机只渲染 Default + ReflectionOnly 两层，
    /// 把结果写进水面材质当 BaseMap 近似（URP Lit）。GhostRing 放 ReflectionOnly 层，
    /// 主相机剔除该层 → 抬头永远看不见，低头水里发光。</summary>
    [RequireComponent(typeof(Camera))]
    public class WaterReflectionRig : MonoBehaviour
    {
        public Transform waterPlane;
        public int rtSize = 512;
        public string[] reflectLayers = { "Default", "ReflectionOnly" };

        private Camera mainCam;
        private Camera mirrorCam;
        private RenderTexture rt;
        private UnityEngine.Material waterMaterial;   // r.material 的隐式实例，退出时销毁防泄漏 (#17)

        private void Start()
        {
            mirrorCam = GetComponent<Camera>();
            mirrorCam.enabled = false; // 只手动 Render()，不进渲染循环
            mainCam = Camera.main;
            if (mainCam == null)
            {
                Debug.LogWarning("[WaterReflectionRig] 场景里没有 MainCamera，镜像相机待命。");
                return;
            }
            rt = new RenderTexture(rtSize, rtSize, 16);
            var r = waterPlane ? waterPlane.GetComponent<Renderer>() : null;
            if (r) { waterMaterial = r.material; waterMaterial.SetTexture("_BaseMap", rt); }
            int mask = 0;
            foreach (var n in reflectLayers)
            {
                int bit = LayerMask.NameToLayer(n);
                if (bit >= 0) mask |= 1 << bit;
            }
            mirrorCam.cullingMask = mask;
        }

        private void OnDestroy()
        {
            if (waterMaterial != null)
            {
                waterMaterial.SetTexture("_BaseMap", null);   // 先断引用，RT 才能真正释放
                Destroy(waterMaterial);
            }
            if (rt != null)
            {
                rt.Release();
                Destroy(rt);
            }
        }

        private void LateUpdate()
        {
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam == null || waterPlane == null || rt == null) return;

            // 经典平面镜像：相机位置/朝向关于水面对称 + 斜截视锥（近平面贴水面，水下物体不入画）
            var w = waterPlane.up;
            var p = waterPlane.position;
            var d = Vector3.Dot(w, mainCam.transform.position - p);
            mirrorCam.transform.position = mainCam.transform.position - 2f * d * w;
            mirrorCam.transform.rotation = Quaternion.LookRotation(
                Reflect(mainCam.transform.forward, w), Reflect(mainCam.transform.up, w));

            // CalculateObliqueMatrix 吃的是「镜像相机视图空间」的 Vector4 平面（Unity 经典 MirrorReflection 做法）
            mirrorCam.projectionMatrix = mainCam.CalculateObliqueMatrix(CameraSpacePlane(p, w));
            mirrorCam.targetTexture = rt;
            mirrorCam.Render();
        }

        /// <summary>水面平面 → 镜像相机空间 Vector4（n.x, n.y, n.z, d)；side=-1 应对镜像翻转）。</summary>
        private Vector4 CameraSpacePlane(Vector3 pos, Vector3 normal, float clipPlaneOffset = 0.05f)
        {
            var offsetPos = pos + normal * clipPlaneOffset; // 小偏移消除水面接缝伪影
            var m = mirrorCam.worldToCameraMatrix;
            var cpos = m.MultiplyPoint(offsetPos);
            var cnrm = m.MultiplyVector(normal).normalized * -1f;
            return new Vector4(cnrm.x, cnrm.y, cnrm.z, -Vector3.Dot(cpos, cnrm));
        }

        private static Vector3 Reflect(Vector3 v, Vector3 n) => v - 2f * Vector3.Dot(v, n) * n;

        /// <summary>R14：EditMode 巡检入口——从指定相机位姿渲染一帧镜像。
        /// R14c 定罪：镜像图以平面 UV 平铺贴满水面（BaseMap 近似法的固有缺陷），未经 ACES 的原始天空
        /// 在自发光通道放大后读作"浅蓝弧壳+奶蓝水面"（三审 3/10 的元凶）。
        /// 故 EditMode 审计路径不再把 RT 接到水面材质——水面倒影由 P1Act45Setup 的贴水光带几何作弊承担；
        /// 运行时（Play 态有雾+bloom+动态视差）保留原 BaseMap 行为，GhostRing 机制不受影响。</summary>
        public void RenderOnce(Camera fromCam)
        {
            if (fromCam == null || waterPlane == null) return;
            mirrorCam = GetComponent<Camera>();
            mirrorCam.enabled = false;
            if (rt == null) rt = new RenderTexture(rtSize, rtSize, 16);
            int mask = 0;
            foreach (var n in reflectLayers)
            {
                int bit = LayerMask.NameToLayer(n);
                if (bit >= 0) mask |= 1 << bit;
            }
            mirrorCam.cullingMask = mask;
            var w = waterPlane.up;
            var p = waterPlane.position;
            var d = Vector3.Dot(w, fromCam.transform.position - p);
            mirrorCam.transform.position = fromCam.transform.position - 2f * d * w;
            mirrorCam.transform.rotation = Quaternion.LookRotation(
                Reflect(fromCam.transform.forward, w), Reflect(fromCam.transform.up, w));
            mirrorCam.projectionMatrix = fromCam.CalculateObliqueMatrix(CameraSpacePlane(p, w));
            mirrorCam.targetTexture = rt;
            mirrorCam.Render();   // RT 只留档（Play 态复用），不写材质
        }
    }
}
