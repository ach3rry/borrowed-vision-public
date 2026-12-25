using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// P0：十个指孔锚点原挂在 ExternalPhone 根下，拨盘转动时孔不动，
    /// 导致限位释放、回位和被捕获孔同步全部错位。把它们改挂到 Wheel 下并保留世界位姿；
    /// 数字盘同理并入 Wheel，中心印字卡则留在固定机身上——数字和孔组成同一枚会转的按钮。
    /// 挡片与接触点仍然留在固定盘面上。
    /// </summary>
    public static class RotaryPhoneHoleFix
    {
        const string PrefabPath = "Assets/Art/Props/RotaryPhone/RotaryPhone.prefab";

        [MenuItem("Tools/Group 9/Rotary Phone/Reparent Finger Holes")]
        public static void Apply()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var phone = root.GetComponent<RotaryPhone>();
                if (phone == null || phone.Wheel == null || phone.Holes == null || phone.Holes.Length != 10)
                    throw new System.InvalidOperationException("旋转电话 Prefab 缺少 Wheel 或 10 个指孔。");
                if (phone.FingerStop != null && (phone.FingerStop.IsChildOf(phone.Wheel) || phone.FingerStopContact.IsChildOf(phone.Wheel)))
                    throw new System.InvalidOperationException("挡片必须留在固定盘面上。");
                foreach (var hole in phone.Holes)
                    if (hole != null && !hole.IsChildOf(phone.Wheel))
                        hole.SetParent(phone.Wheel, true);   // worldPositionStays

                var numberPlate = root.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(node => node.name == "GEO-NumberPlate");
                if (numberPlate == null) throw new System.InvalidOperationException("找不到 GEO-NumberPlate 数字盘。");
                Transform fixedFace = numberPlate.parent;
                if (numberPlate.parent != phone.Wheel) numberPlate.SetParent(phone.Wheel, true);

                var centreCard = phone.Wheel.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(node => node.name == "Printed centre card");
                if (centreCard != null && fixedFace != null && centreCard.parent != fixedFace)
                    centreCard.SetParent(fixedFace, true);   // 中心印字不跟着孔转

                // 拿起后的听筒要平放在桌面上，不能再竖着立起来。
                var cradle = root.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(node => node.name == "Handset cradle pose");
                var deskRest = root.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(node => node.name == "Handset desk rest");
                if (cradle != null && deskRest != null)
                {
                    deskRest.localRotation = cradle.localRotation;
                    deskRest.localPosition = new Vector3(.144f, .036f, .012f);
                }

                if (!PrefabUtility.SaveAsPrefabAsset(root, PrefabPath))
                    throw new System.IO.IOException("无法保存旋转电话 Prefab。");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("[RotaryPhoneHoleFix] DIAL_FACE_REPARENTED");
        }
    }
}
