using UnityEngine;

namespace Group9.MVD.ProceduralFire
{
    /// <summary>门第一次打开时点燃门楣上的表面燃烧，只触发一次。</summary>
    public sealed class DoorOpenBurnTrigger : MonoBehaviour
    {
        public HouseDoor Door;
        public SurfaceBurnController Burn;

        bool wired;

        void OnEnable()
        {
            if (wired || Door == null) return;
            wired = true;
            Door.OnOpenChanged.AddListener(OnDoorOpen);
            if (Door.IsOpen) OnDoorOpen();
        }

        void OnDisable()
        {
            if (wired && Door != null) Door.OnOpenChanged.RemoveListener(OnDoorOpen);
            wired = false;
        }

        void OnDoorOpen()
        {
            if (Burn != null) Burn.Play();
        }
    }
}
