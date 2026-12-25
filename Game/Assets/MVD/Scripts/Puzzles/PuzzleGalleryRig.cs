using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>
    /// 独立试玩场景的装配层（不是正式主流程）。
    ///
    /// 职责：唯一输入所有者——F1–F8 切站、E 射线交互、B 开资料、Esc 返回/收起；
    /// 把面板的 OnUse 接到 Open(View)，把 OnReward 接到随身物品，把日记第一次阅读接到教堂盒揭示目标。
    /// 这些正是正式集成时由 #71 的模式栈与 #64 的场景锚点承担的部分，这里用最小的等价物先跑通。
    ///
    /// 不改 GameplayMode / 玩家控制器 / 公共存档：样板间自带一台相机。
    /// </summary>
    public sealed class PuzzleGalleryRig : MonoBehaviour
    {
        public Camera View;
        public Transform Overview;
        public FocusPanel[] Stations = new FocusPanel[0];
        public Transform[] StationViews = new Transform[0];
        public string[] StationNames = new string[0];
        public PuzzleInventory Inventory;
        public PuzzleInventoryPanel Bag;
        [Tooltip("读到这本日记后，教堂钥匙盒的目标轮廓变为可见")]
        public ItemExamine Diary;
        public BoxProjectionPuzzle ChurchBox;
        public AudioSource Speaker;
        public AudioClip GrantSound;
        public float Range = 3.5f;

        PuzzleHud hud;
        int station = -1;
        FocusPanel active;

        static readonly Key[] StationKeys =
        {
            Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8,
        };

        void Start()
        {
            if (View == null) View = Camera.main;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            foreach (var panel in Stations)
            {
                if (panel == null) continue;
                var captured = panel;
                panel.OnUse.AddListener(() => OpenStation(captured));
            }
            foreach (var module in Stations)
            {
                if (module is PuzzleModule puzzle && Inventory != null)
                {
                    var captured = puzzle;
                    puzzle.OnReward.AddListener(() => Collect(captured));
                }
            }
            foreach (var panel in Stations)
            {
                if (panel is ItemExamine examine && Inventory != null)
                {
                    var captured = examine;
                    examine.OnFirstRead.AddListener(() => Read(captured));
                }
            }

            hud = PuzzleHud.Create("GalleryHud", transform, View, "谜题样板间 · 独立试玩场景");
            hud.SetControls("F1–F8 切换站点 · E 交互 · B 随身资料 · Esc 返回");
            hud.SetFeedback("");
            if (Overview != null) View.transform.SetPositionAndRotation(Overview.position, Overview.rotation);
            Describe(-1);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.bKey.wasPressedThisFrame && Bag != null)
            {
                Bag.Toggle(View);
                Suspend(Bag.IsOpen);
                return;
            }
            if (Bag != null && Bag.IsOpen)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    Bag.Close();
                    Suspend(false);
                }
                return;
            }

            for (int i = 0; i < StationKeys.Length && i < Stations.Length; i++)
                if (keyboard[StationKeys[i]].wasPressedThisFrame) GoToStation(i);

            if (keyboard.eKey.wasPressedThisFrame) Interact();

            if (keyboard.escapeKey.wasPressedThisFrame && (active == null || !active.IsOpen))
            {
                if (Overview != null) View.transform.SetPositionAndRotation(Overview.position, Overview.rotation);
                station = -1;
                Describe(-1);
            }
        }

        public void GoToStation(int index)
        {
            if (index < 0 || index >= Stations.Length) return;
            if (active != null && active.IsOpen) active.Close();
            station = index;
            var anchor = index < StationViews.Length ? StationViews[index] : null;
            if (anchor != null) View.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
            active = Stations[index];
            Describe(index);
        }

        /// <summary>与正式流程一致：面板的 OnUse 由装配层接手，装配层负责相机与光标。</summary>
        public void OpenStation(FocusPanel panel)
        {
            if (panel == null || panel.IsOpen) return;
            panel.Open(View);
        }

        void Interact()
        {
            if (active != null && active.IsOpen) return;
            if (Physics.Raycast(View.transform.position, View.transform.forward, out var hit, Range,
                    ~0, QueryTriggerInteraction.Ignore))
            {
                var target = hit.collider.GetComponentInParent<IInteractable>();
                if (target != null)
                {
                    target.Interact();
                    return;
                }
            }
            if (hud != null) hud.SetFeedback("准星没有对准可交互的东西。");
        }

        void Collect(PuzzleModule puzzle)
        {
            if (Inventory != null && Inventory.Grant(puzzle.RewardId))
            {
                if (hud != null) hud.SetFeedback($"放进随身物品：{puzzle.RewardId}");
                if (Speaker != null) PuzzleAudio.Play(Speaker, GrantSound, .7f);
            }
        }

        void Read(ItemExamine examine)
        {
            if (Inventory != null && examine.Data != null)
            {
                Inventory.Record(examine.Data);
                if (examine.Data.RevealClueIds != null)
                    foreach (var clue in examine.Data.RevealClueIds) Inventory.RememberClue(clue);
            }
            if (ChurchBox != null && Diary != null && examine == Diary)
            {
                ChurchBox.RevealTarget(true);
                if (hud != null) hud.SetFeedback("日记里的图样和钥匙盒对上了。");
            }
        }

        void Suspend(bool suspended)
        {
            foreach (var panel in Stations)
                if (panel != null) panel.InputSuspended = suspended;
        }

        void Describe(int index)
        {
            if (hud == null) return;
            string name = index >= 0 && index < StationNames.Length ? StationNames[index] : "总览";
            hud.SetTitle($"谜题样板间 · {name}");
        }
    }
}
