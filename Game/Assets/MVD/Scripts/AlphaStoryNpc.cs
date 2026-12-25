using System;
using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 主线里的一名人物（#29）：按 E 交谈，台词跟着剧情阶段走；没有对应阶段的那段话时说闲话。
    /// 骨架与动画可选：有 Animator 就播待机、张望、说话、行走；没有也能用，只做转身。
    /// 不自己记进度：赠予与事件写在对话数据上，由对话执行器生效。
    /// </summary>
    public sealed class AlphaStoryNpc : MonoBehaviour, IInteractable
    {
        [Serializable]
        public sealed class Talk
        {
            [Tooltip("走到这个阶段时说的那段话。")]
            public string Stage = "";
            public AlphaDialogueScript Script;
            [Tooltip("这段话结束后自动打开的谜题站（box.anthony、lock.job）。留空不打开。")]
            public string OpenStationAfter = "";
            [Tooltip("不用按 E：走进 AutoStartRange 就自己开口（内室的神明）。")]
            public bool AutoStart;
            public float AutoStartRange = 2.8f;
            [Tooltip("自动开口的前提：演出（祷告离场）已经播完。")]
            public bool AfterTableau;
        }

        public string PersonId = "npc";
        public string DisplayName = "居民";
        public string TalkPrompt = "交谈";
        public PrototypeGameManager Game;
        public AlphaStoryDirector Story;
        public Animator Animator;
        [Tooltip("头骨；有 Animator 时用它做看向玩家的 IK。")]
        public Transform Head;
        public float TurnSpeed = 240f;
        [Tooltip("此距离内、位于前方且无遮挡的玩家可能引起短暂注意。")]
        public float NoticeRange = 4.4f;
        [Tooltip("注意开始后，玩家在多大的范围内仍保持这个注意窗口（滞回）。")]
        public float NoticeReleaseRange = 5.4f;
        [Tooltip("根节点朝玩家转身超过这个角度时播 Turn，而不是直接原地滑转。")]
        public float TurnThreshold = 55f;
        [Tooltip("恢复时段里播 Recover 一次的总时长（秒）。")]
        public float RecoverSeconds = 2.4f;
        public List<Talk> Talks = new List<Talk>();
        [Tooltip("没有对应阶段的台词时说的话；脚本留空就用 IdleLine。")]
        public AlphaDialogueScript IdleTalk;
        [TextArea(2, 4)] public string IdleLine = "";
        [Tooltip("从哪个阶段起在场（阶段 Id）；留空一直在。")]
        public string AppearsFromStage = "";
        [Tooltip("从哪个阶段起不在场；留空不隐藏。")]
        public string DisappearsFromStage = "";
        [Tooltip("位置与朝向由别的演出控制（内室的祷告与升起），这里不动它。")]
        public bool LockFacing;
        [Tooltip("不与玩家交谈，也没有转向：只在演出里出场的人物。")]
        public bool Silent;
        [Tooltip("平时播的动作。主教在内室祷告时用 Pray。")]
        public string IdleState = "Idle";

        public bool Talking { get; private set; }
        public bool HasLine => Talking && Story != null && Story.Dialogue != null &&
            Story.Dialogue.Current?.Speaker == DisplayName;
        public bool VoicingLine => HasLine && Story.Dialogue.ReadingAloud;
        public string Activity { get; private set; } = "idle";
        public string ActionState { get; private set; } = "Idle";
        public bool AttentionActive { get; private set; }
        public bool IsTurningBody { get; private set; }
        public float LookWeight { get; private set; }

        Quaternion homeRotation;
        float cooldownUntil, glanceAt, idleAt;
        AlphaDialogueScript playingScript;
        float noticeUntil, noticeCooldown;
        AlphaWorldPeriod lastPeriod;
        bool periodKnown;
        float recoverUntil;
        bool cached;
        const float TalkCooldown = .35f;

        /// <summary>准星提示。不出场交谈的人物没有提示。</summary>
        public string Prompt => Silent ? "" : TalkPrompt;

        Quaternion ferrymanJawClosed;
        bool ferrymanJawCaptured;

        void Awake()
        {
            Cache();
            // 12-20 摆渡人嘴唇不要动：CMU Idle 播放会让 Jaw 骨开合。先记下模型默认（闭合）的 Jaw 局部旋转，
            // 每帧动画后把它设回去；眨眼镜面仍由 CharacterFaceMorphs 单独驱动。
            if (Animator != null && Animator.isHuman)
            {
                var jaw = Animator.GetBoneTransform(HumanBodyBones.Jaw);
                if (jaw != null) { ferrymanJawClosed = jaw.localRotation; ferrymanJawCaptured = true; }
            }
        }

        void Cache()
        {
            if (cached) return;
            homeRotation = transform.rotation;
            glanceAt = Time.time + UnityEngine.Random.Range(5f, 11f);
            idleAt = 0f;
            if (Game == null) Game = FindAnyObjectByType<PrototypeGameManager>();
            cached = true;
        }

        /// <summary>
        /// 这个人物在指定阶段该说的那段话；没有就返回 null。
        /// 同一阶段可以配多段（例如先给东西、再指路），按列表顺序取第一段事件还没生效的。
        /// </summary>
        public Talk TalkFor(string stageId, AlphaPuzzleState state)
        {
            if (string.IsNullOrEmpty(stageId)) return null;
            // 自由漫游：不看阶段，按配置顺序取第一段还没说过的，瞬移进去也能接着聊。
            bool freeRoam = AlphaObserverMode.Active;
            foreach (var talk in Talks)
            {
                if (talk == null || talk.Script == null) continue;
                if (!freeRoam && talk.Stage != stageId) continue;
                // 最先看显式完成 ID；旧档没有这个字段时，只保留显式旧完成事件作兼容。
                // 不再用「整段最后一个 SetEvent」当作完成信号：首次开场也会提前设事件。
                // 一次性谈话脚本：用旧完成事件/显式完成 ID 判断已说过；bishop.1b 等无事件的重复问答不强制一次性。
                if (state != null && !string.IsNullOrEmpty(talk.Script.LegacyCompletionEvent) &&
                    (state.HasEvent(talk.Script.LegacyCompletionEvent) ||
                     state.HasCompletedDialogue(talk.Script.EffectiveCompletionId))) continue;
                return talk;
            }
            return null;
        }

        /// <summary>这段话最后一个会记下的事件；靠它判断「说过了没有」。</summary>
        public static string LastEvent(AlphaDialogueScript script)
        {
            if (script == null || script.Lines == null) return "";
            string last = "";
            foreach (var line in script.Lines)
                if (line != null && !string.IsNullOrEmpty(line.SetEvent)) last = line.SetEvent;
            return last;
        }

        public void Interact()
        {
            if (Silent || Game == null || Game.Mode != GameplayMode.Explore) return;
            if (Talking || Time.time < cooldownUntil || Story == null || Story.Dialogue == null) return;
            if (Story.Tableau != null && Story.Tableau.Playing) return;
            var talk = Story.Running ? TalkFor(Story.StageId, AlphaPuzzleRuntime.Current) : null;
            // 与自动开口同一判定：AfterTableau 的对话必须等内室演出真正完成。
            if (talk != null && talk.AfterTableau && (Story.Tableau == null || !Story.Tableau.Finished)) return;
            // 巨钟恢复后（BV-M11）：失忆期的闲聊与新世界明显冲突，停播，回落到一句话反应。
            bool restored = FindAnyObjectByType<AlphaWorldMood>() is { Period: AlphaWorldPeriod.Restored };
            if (talk == null && (IdleTalk == null || restored))
            {
                if (!string.IsNullOrEmpty(IdleLine)) Game.Notify(DisplayName + "：「" + IdleLine + "」");
                return;
            }
            Speak(talk);
        }

        /// <summary>剧情导演用：不用按 E，走到跟前自己开口。仍然只在探索态、没在说话时才开得了。</summary>
        public bool AutoSpeak(Talk talk)
        {
            if (Silent || Game == null || Game.Mode != GameplayMode.Explore) return false;
            if (talk == null) return false;
            if (Story != null && Story.Tableau != null)
            {
                if (Story.Tableau.Playing) return false;
                if (talk.AfterTableau && !Story.Tableau.Finished) return false;
            }
            return Speak(talk);
        }

        bool Speak(Talk talk)
        {
            if (Talking || Story == null || Story.Dialogue == null) return false;
            var script = talk != null ? talk.Script : IdleTalk;
            if (script == null) return false;
            string open = talk != null ? talk.OpenStationAfter : "";
            Talking = true;
            playingScript = script;
            if (!Story.Dialogue.Play(script, () =>
                {
                    playingScript = null;
                    Talking = false;
                    cooldownUntil = Time.time + TalkCooldown;
                    if (!string.IsNullOrEmpty(open)) Story.OpenStation(open);
                    Story.RequestImmediateAdvance();
                }))
            {
                Talking = false;
                playingScript = null;
                return false;
            }
            return true;
        }

        void Update()
        {
            Cache();
            var player = Game != null ? Game.Player : null;
            if (player == null) return;
            Vector3 eye = Head != null ? Head.position : transform.position + Vector3.up * 1.45f;
            Vector3 playerEye = player.View != null ? player.View.transform.position :
                player.transform.position + Vector3.up * 1.6f;
            Vector3 toPlayer = playerEye - eye;
            float distance = toPlayer.magnitude;
            Vector3 dir = toPlayer.normalized;
            var tableau = Story != null ? Story.Tableau : null;
            bool bishop = tableau && tableau.Bishop == transform;
            bool talking = Talking && Story != null && Story.Dialogue != null && Story.Dialogue.IsPlaying;
            bool blocked = Physics.Raycast(eye, dir, out var hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(player.transform) && !hit.transform.IsChildOf(transform);
            bool front = Vector3.Dot(dir, transform.forward) > .48f;
            bool noticing = Time.time < noticeUntil;
            bool inRange = distance <= (noticing ? NoticeReleaseRange : NoticeRange);
            bool eligible = !bishop && !Silent && (!LockFacing || talking);
            bool canNotice = eligible && inRange && !blocked && (front || noticing);
            if (!talking && canNotice && Time.time >= noticeCooldown)
            {
                noticeUntil = Time.time + UnityEngine.Random.Range(.9f, 1.4f);
                noticeCooldown = Time.time + UnityEngine.Random.Range(3f, 8f);
            }
            bool notice = canNotice && Time.time < noticeUntil;

            // 12-20 用户：不再冻在 CMU Idle 首帧（那个帧像半蹲/迈步/张嘴），改回旧 BV_Anthony Idle
            // 的 5 秒自然站姿轻循环；仍不切 Drowsy/Recover/TalkGesture/Walk，不引入走路。
            ActionState = "Idle";
            Activity = talking ? "conversation" : "idle";
            AttentionActive = notice || talking;

            // 只恢复“搭话时原地转向 + 头颈注视”，不是走动；摆渡人固定朝向，内室演出期间主教不转根。
            bool bishopInTableau = bishop && tableau != null && tableau.Playing;
            bool canTurnBody = !bishopInTableau && !LockFacing && !Silent && PersonId != "ferryman";
            if (talking && canTurnBody)
            {
                Vector3 flat = Vector3.ProjectOnPlane(player.transform.position - transform.position, Vector3.up);
                if (flat.sqrMagnitude > .0001f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation,
                        Quaternion.LookRotation(flat), TurnSpeed * Time.deltaTime);
            }
            float wanted = talking ? (HasLine ? .55f : .42f) : notice ? .18f : 0f;
            LookWeight = Mathf.MoveTowards(LookWeight, wanted, Time.deltaTime * 1.6f);
        }

        void LateUpdate()
        {
            if (!ferrymanJawCaptured || PersonId != "ferryman" || Animator == null || !Animator.isActiveAndEnabled) return;
            var jaw = Animator.GetBoneTransform(HumanBodyBones.Jaw);
            if (jaw != null) jaw.localRotation = ferrymanJawClosed;
        }

        void OnEnable() => AlphaDialogueRunner.Ended += OnDialogueEnded;

        void OnDisable()
        {
            // 被收起来时对话可能还开着：让执行器照常收尾，别把人物留在「说话中」。
            Talking = false;
            LookWeight = 0f;
            AlphaDialogueRunner.Ended -= OnDialogueEnded;
        }

        void OnDialogueEnded(AlphaDialogueScript played)
        {
            // 提前中断时完成回调被丢弃，Talking 只能靠这里复位，否则这个 NPC 再也开不了口。
            if (played != null && played == playingScript)
            {
                playingScript = null;
                Talking = false;
            }
        }
    }
}
