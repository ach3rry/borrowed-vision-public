using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    public sealed class PrototypeGameManager : MonoBehaviour
    {
        public PrototypeState State = new PrototypeState();
        public GameplayMode Mode { get; private set; }
        public FirstPersonController Player;
        public PerspectiveManager Perspectives;
        public GameObject Door;
        public bool WorldOnly;
        [Header("场景专属安全点：新图（Town 等）由生成器写入；默认值保持旧灰盒行为")]
        public Vector3 FallSafePoint = new Vector3(-230f, .05f, -160f);
        public Vector3 RespawnPoint = new Vector3(-80f, .05f, 0f);
        public float RespawnYaw = 90f;
        [Tooltip("α0.1 分区恢复：运行时由 AlphaMainlineFlow 挂上；为空时退回 FallSafePoint")]
        public AlphaRespawnNetwork Respawn;
        public ImmersiveExperience Experience;
        public string Message { get; private set; } = "抵达小镇。与站前的老站长交谈。";
        public float MessageUntil { get; private set; }
        public string DialogueId { get; private set; }
        public float TransitionAt { get; private set; } = -10;
        public event System.Action Changed;
        static string demoScene = "Town_MVD";

        void Start()
        {
            if (!WorldOnly) demoScene = gameObject.scene.name;
            SetMode(GameplayMode.Pause);
            if (GetComponent<MVDHUD>() is { Alpha: not null }) return;
            Notify(WorldOnly ? "整镇灰盒：沿道路探索12个区块。" : "未曾响起的钟声 · 当前剧情为 Demo 暂定文本");
        }

        void Update()
        {
            if (!WorldOnly && Player.transform.position.x > 44 && Player.transform.position.y > -1) State.EastCheckpoint = true;
            if (Player.transform.position.y < -6) FallReset();
            // α0.1 叠层已在 -100 先处理 ESC/B：同帧短路，避免 Pop 后这里再暂停/二次退出（#90 复审）。
            if (AlphaInputCoordinator.InputConsumedThisFrame) return;
            if(Experience!=null){Experience.HandleInput();return;}
            var k = Keyboard.current;
            if (k == null) return;
            if (k.escapeKey.wasPressedThisFrame)
                SetMode(Mode == GameplayMode.Explore ? GameplayMode.Pause
                    : Mode == GameplayMode.Settings ? GameplayMode.Pause
                    : Mode == GameplayMode.Complete ? GameplayMode.Complete : GameplayMode.Explore);
            if (GetComponent<MVDHUD>() is { Alpha: not null }) return;
            if (k.tabKey.wasPressedThisFrame && (Mode == GameplayMode.Explore || Mode == GameplayMode.Journal))
                SetMode(Mode == GameplayMode.Journal ? GameplayMode.Explore : GameplayMode.Journal);
            if (Mode == GameplayMode.Explore)
            {
                if (k.digit1Key.wasPressedThisFrame) Perspectives.RequestSwitch(PerspectiveId.Reality);
                if (k.digit2Key.wasPressedThisFrame) Perspectives.RequestSwitch(PerspectiveId.StationMaster);
                if (k.digit3Key.wasPressedThisFrame) Perspectives.RequestSwitch(PerspectiveId.Archivist);
                if (k.rKey.wasPressedThisFrame && Debug.isDebugBuild) ResetDemo();
            }
        }

        public void SetMode(GameplayMode mode)
        {
            Mode = mode;
            bool freeLook = mode == GameplayMode.Explore || mode == GameplayMode.Photo;
            Cursor.lockState = freeLook ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !freeLook;
            Changed?.Invoke();
        }
        public void Notify(string text)
        {
            Message = text;
            MessageUntil = Time.unscaledTime + 6;
            Changed?.Invoke();
        }
        public void BeginDialogue(string id)
        {
            if (Mode != GameplayMode.Explore) return;
            DialogueId = id;
            SetMode(GameplayMode.Dialogue);
        }
        public void AgreeBorrow()
        {
            if (Mode != GameplayMode.Dialogue) return;
            UnlockPerspective(DialogueId == "station_master" ? PerspectiveId.StationMaster : PerspectiveId.Archivist);
            SetMode(GameplayMode.Explore);
        }
        public void UnlockPerspective(PerspectiveId id)
        {
            if (id == PerspectiveId.StationMaster) State.UnlockedStationMaster = true;
            if (id == PerspectiveId.Archivist) State.UnlockedArchivist = true;
            Notify(id == PerspectiveId.StationMaster ? "已借到老站长的视觉。按 2，看看广场东侧的旧路。" : "已借到管理员的视觉。按 3，调查东岸档案楼的侧墙。 ");
        }
        public void CollectClue(string id)
        {
            if (id == "clue_a" && State.ActivePerspective == PerspectiveId.StationMaster)
            {
                State.ClueACollected = true;
                Notify("已记录 · 旧站台编号 07：末班车后鸣钟一次。按 Tab 对照记录。");
            }
            else if (id == "clue_b" && State.ActivePerspective == PerspectiveId.Archivist)
            {
                State.ClueBCollected = true;
                Notify("已记录 · 钟楼设备停用；既有钟体档案缺失。按 Tab 对照记录。");
            }
        }
        public bool TryOpenArchiveDoor()
        {
            if(Experience!=null)return Experience.TryOpenArchiveDoor();
            if (State.ArchiveDoorOpen) return true;
            if (!State.ClueACollected || !State.ClueBCollected)
            {
                Notify("档案室已封存。仍缺少另一份来自不同视角的记录。");
                return false;
            }
            if (State.ActivePerspective != PerspectiveId.Reality)
            {
                Notify("请回到你自己的视角，再对照这些记录。");
                return false;
            }
            State.ArchiveDoorOpen = true;
            Door.SetActive(false);
            Notify("两份记录已对照。封存解除，请走进档案室。");
            return true;
        }
        public void Complete()
        {
            if(Experience!=null&&!Experience.CanFinish)return;
            if (!State.ArchiveDoorOpen || Mode != GameplayMode.Explore) return;
            var p = Player.transform.position;
            if (p.x < 72 || p.x > 80 || Mathf.Abs(p.z) > 4 || Mathf.Abs(p.y) > 2) return;
            State.DemoCompleted = true;
            SetMode(GameplayMode.Complete);
        }
        public void CommitPerspective(PerspectiveId id)
        {
            State.ActivePerspective = id;
            TransitionAt = Time.unscaledTime;
            Changed?.Invoke();
        }
        public void FallReset()
        {
            bool interruptedTransition = Mode == GameplayMode.Transition;
            Perspectives.Apply(PerspectiveId.Reality);
            State.ActivePerspective = PerspectiveId.Reality;
            // 三个锚点只服务 WorldOnly 场景（LayoutB 等，由生成器写入）；五幕原型的分支保持原硬编码不变。
            // α0.1 起优先用分区恢复点：在哪个区域掉下去就回那个区域的最后一块实地（没有样本才退回 FallSafePoint）。
            if (WorldOnly && Respawn != null && Respawn.TryGetRestore(out var point, out var yaw, out var label))
            {
                Player.Place(point, yaw);
                Notify("已回到" + label + "。");
            }
            else
            {
                Player.Place(WorldOnly ? FallSafePoint : new Vector3(State.EastCheckpoint ? 48 : 18, .05f, 0), WorldOnly ? RespawnYaw : 90);
                Notify(WorldOnly ? "已回到安全地面。" : "已返回岸边安全位置，调查记录保留。");
            }
            if(Experience!=null)Experience.Vision.ApplyInstant(PerspectiveId.Reality);
            // ApplyInstant 也用于启动/读档，不能自行强制 Explore；由 FallReset 这个明确中断方收尾。
            if(interruptedTransition)SetMode(GameplayMode.Explore);
        }
        public void ResetDemo()
        {
            State = new PrototypeState();
            if (Door != null) Door.SetActive(true);
            Perspectives.Apply(PerspectiveId.Reality);
            Respawn?.Clear();   // 重开一局：别把上一局的最后站位当成新局的分区恢复点
            Player.Place(WorldOnly ? RespawnPoint : new Vector3(-80, .05f, 0), WorldOnly ? RespawnYaw : 90);
            SetMode(GameplayMode.Explore);
            Notify("调查已重新开始。");
            if(Experience!=null)Experience.ResetProgress();
        }
        public void LoadTown(bool world)
        {
            string target = world ? "Town_World_Blockout" : demoScene;
            // 目标场景已移出构建列表时不再切换（PR65 复审：WorldOnly 下 demoScene 静态默认 Town_MVD 已失效）。
            if (!Application.CanStreamedLevelBeLoaded(target))
            {
                Notify($"场景 {target} 不在构建列表，无法切换。");
                return;
            }
            SceneManager.LoadScene(target);
        }
    }
}
