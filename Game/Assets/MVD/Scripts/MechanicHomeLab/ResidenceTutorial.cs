using UnityEngine;

namespace Group9.MVD
{
    public sealed class ResidenceTutorial : MonoBehaviour
    {
        static readonly string[] Hints = {
            "WASD 移动", "移动鼠标观察四周", "看向物件，按 E 查看",
            "按 B 打开背包"
        };

        AlphaMainlineFlow flow;
        RepairmanResidence home;
        AlphaPuzzleState session;
        string toolboxId;
        int seen, shown;
        bool sampling;
        Vector3 origin, look;

        internal void Initialize(RepairmanResidence residence, AlphaMainlineFlow mainline, string toolId)
        {
            home = residence;
            flow = mainline;
            toolboxId = toolId;
        }

        void Update()
        {
            var current = AlphaPuzzleRuntime.Current;
            if (session != current)
            {
                session = current;
                seen = shown = 0;
                sampling = false;
            }
            if (current == null || !flow.Story || flow.Story.StageId != "day1" ||
                flow.Story.Busy || AlphaObserverMode.BlocksSave)
            {
                sampling = false;
                return;
            }

            Vector3 position = flow.Player.transform.position;
            var local = home.transform.InverseTransformPoint(position);
            if (local.x < .05f || local.x > 6f || local.z < .1f || local.z > 8f || local.y > 2.6f)
            {
                sampling = false;
                return;
            }

            if (flow.Input.TopOwnerObject is RotaryPhoneClue || flow.Input.TopOwnerObject is ItemExamine)
                seen |= 1 << 2;
            if (flow.Bag.IsOpen) seen |= 1 << 3;
            if (flow.Game.Mode != GameplayMode.Explore || flow.Input.InOverlay)
            {
                sampling = false;
                return;
            }

            Vector3 forward = flow.Player.View.transform.forward;
            if (!sampling)
            {
                sampling = true;
                origin = position;
                look = forward;
            }
            if ((position - origin).sqrMagnitude > .36f) seen |= 1;
            if (Vector3.Angle(look, forward) > 22f) seen |= 1 << 1;
            if (Time.unscaledTime < flow.Game.MessageUntil) return;
            for (int i = 0; i < Hints.Length; i++)
            {
                int flag = 1 << i;
                if (((seen | shown) & flag) != 0) continue;
                shown |= flag;
                flow.Game.Notify(Hints[i]);
                return;
            }
        }
    }
}
