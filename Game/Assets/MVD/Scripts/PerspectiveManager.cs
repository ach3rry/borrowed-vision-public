using UnityEngine;

namespace Group9.MVD
{
    public sealed class PerspectiveManager : MonoBehaviour
    {
        public PrototypeGameManager Game;
        public GameObject Bridge, Alcove, Seal;
        public Light Sun;
        public ImmersiveVision Immersion;
        public bool Busy { get; private set; }

        public void Apply(PerspectiveId id)
        {
            if(Immersion!=null){Immersion.ApplyPhysics(id);return;}
            if (Bridge != null) Bridge.SetActive(id == PerspectiveId.StationMaster);
            if (Alcove != null) Alcove.SetActive(id == PerspectiveId.Archivist);
            if (Seal != null) Seal.SetActive(id != PerspectiveId.Archivist);
        }
        public bool RequestSwitch(PerspectiveId target)
        {
            if (Busy || Game.Mode != GameplayMode.Explore) return false;
            if (!Game.State.Unlocked(target))
            {
                Game.Notify("尚未借到这个视角，请先征得居民同意。");
                return false;
            }
            var old = Game.State.ActivePerspective;
            if (old == target) return true;
            Busy = true;
            var player = Game.Player;
            bool handedToTransition = false;
            try
            {
                var feet = player.transform.position;
                player.Body.enabled = false;
                Apply(target);
                Physics.SyncTransforms();
                // 仅检测目标世界；玩家和交互触发器不作为支撑。
                int mask = (1 << 8) | (1 << 9);
                bool support = Physics.Raycast(feet + Vector3.up * .25f, Vector3.down, out var hit, .65f, 1 << 8, QueryTriggerInteraction.Ignore)
                    && hit.normal.y > .65f;
                bool overlap = Physics.CheckCapsule(feet + Vector3.up * .36f, feet + Vector3.up * 1.44f, .28f, mask, QueryTriggerInteraction.Ignore);
                bool leavingAlcove = !Game.WorldOnly && old == PerspectiveId.Archivist && target != PerspectiveId.Archivist
                    && feet.x > 62.5f && feet.x < 70 && feet.z > 5.5f && feet.z < 11.5f;
                bool safe = support && !overlap && !leavingAlcove;
                if (!safe)
                {
                    Apply(old);
                    Physics.SyncTransforms();
                    Game.Notify(leavingAlcove ? "请先离开这段记忆空间，退到壁龛外。" : "目标视角没有安全落脚点，请先走到岸边。");
                }
                else
                {
                    Game.CommitPerspective(target);
                    if (Sun != null) Sun.color = target == PerspectiveId.StationMaster ? new Color(1, .88f, .72f) :
                        target == PerspectiveId.Archivist ? new Color(.77f, .9f, .87f) : new Color(.91f, .94f, 1);
                    Game.Notify(target == PerspectiveId.Reality ? "回到现实 · 对照记录" :
                        target == PerspectiveId.StationMaster ? "老站长的视觉 · 旧桥仍在" : "管理员的视觉 · 封存的壁龛");
                }
                player.Body.enabled = true;
                if (safe && Immersion != null) { Immersion.TransitionTo(old, target); handedToTransition = true; return true; }
                return safe;
            }
            catch
            {
                // 异常时回滚到旧视角的一致状态：State 若已提交目标则退回，物理+视觉+雾+光照经
                // ApplyInstant 全部对齐（#49 评审①——不能只恢复 Busy/Body 而留下混搭世界）。
                if (Game.State.ActivePerspective != old) Game.State.ActivePerspective = old;
                Apply(old);
                if (Immersion != null) Immersion.ApplyInstant(old);
                Physics.SyncTransforms();
                throw;
            }
            finally
            {
                // 交接给过渡协程时 Busy 由 FinishTransition 释放；其余任何路径（含异常）都不得把
                // 玩家锁在无碰撞、输入死锁的状态里 (#13)。
                if (!handedToTransition)
                {
                    Busy = false;
                    if (!player.Body.enabled) player.Body.enabled = true;
                }
            }
        }
        public void FinishTransition()=>Busy=false;
    }
}
