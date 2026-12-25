using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Group9.MVD.FigmaMenuUi;

namespace Group9.MVD
{
    internal sealed class FigmaSavePanel : MonoBehaviour
    {
        const string Town = "Town";
        const string Owner = "figma.saves";
        AlphaMainlineFlow flow;
        Action close, loadTown;
        FigmaConfirmationDialog confirmation;
        RectTransform board;
        readonly Text[] stamps = new Text[AlphaProgressFile.ManualSlotCount];
        readonly Text[] progress = new Text[AlphaProgressFile.ManualSlotCount];
        readonly Button[] loads = new Button[AlphaProgressFile.ManualSlotCount];
        Text status;

        internal static FigmaSavePanel Build(Transform parent, AlphaMainlineFlow flow, Action closed, Action load)
        {
            var root = BVUi.Node(parent, "SaveLoad");
            BVUi.Stretch(root);
            var view = root.gameObject.AddComponent<FigmaSavePanel>();
            view.flow = flow;
            view.close = closed;
            view.loadTown = load;
            view.CreateRows();
            root.gameObject.SetActive(false);
            return view;
        }

        void CreateRows()
        {
            var scrim = BVUi.Img(transform, "Scrim", null, new Color(0f, 0f, 0f, .28f));
            scrim.raycastTarget = true;
            BVUi.Stretch(scrim.rectTransform);
            board = Board(transform, "SaveLoad panel", 1326f, 867f);
            Panel(board, "存读档", ClosePanel);
            Label(board, "Slot heading", "档位", 23, Cream, 56, 200, 380, 40);
            Label(board, "Progress heading", "进度", 23, Cream, 614, 200, 300, 40);
            Label(board, "Action heading", "操作", 23, Cream, 1053, 200, 211, 40);
            for (int i = 0; i < stamps.Length; i++)
            {
                int slot = i + 1;
                float y = 248f + i * 79f;
                Block(board, "Slot rule " + slot, BVUi.Hex("#42392D"), 56, y, 1208, 1);
                Label(board, "Slot " + slot, $"存档 {slot:00}", 25, Cream, 56, y + 8, 270, 33);
                stamps[i] = Label(board, "Time " + slot, "", 19, Cream, 56, y + 45, 490, 28);
                progress[i] = Label(board, "Progress " + slot, "", 23, Cream, 614, y + 8, 425, 63);
                loads[i] = RowButton("Load " + slot, "读取", 1157, y + 16, () => Read(slot));
                if (flow) RowButton("Save " + slot, "保存", 1047, y + 16, () => Write(slot));
            }
            status = Label(board, "Status", "", 21, Cream, 56, 656, 1208, 50);
        }

        Button RowButton(string name, string caption, float x, float y, Action click)
        {
            var button = BVUi.Btn(board, name, null, null, caption, 22, Cream, BVUi.Hex("#30271F"));
            button.onClick.AddListener(() => click());
            At((RectTransform)button.transform, x, y, 104, 44);
            return button;
        }

        internal void Open()
        {
            if (gameObject.activeSelf) return;
            if (flow && (AlphaObserverMode.BlocksSave ||
                !flow.Input.Push(Owner, GameplayMode.Pause, Hide, this))) return;
            status.text = "";
            Refresh();
            gameObject.SetActive(true);
        }

        void LateUpdate()
        {
            FitSettings(board, ((RectTransform)transform).rect.width);
            if (!flow && !confirmation && Keyboard.current?.escapeKey.wasPressedThisFrame == true) ClosePanel();
        }

        void ClosePanel()
        {
            if (confirmation) return;
            if (flow && flow.Input.TopOwner == Owner) flow.Input.Pop();
            else Hide();
        }

        void Hide()
        {
            gameObject.SetActive(false);
            close?.Invoke();
        }

        void Refresh()
        {
            for (int i = 0; i < stamps.Length; i++)
            {
                int slot = i + 1;
                var state = AlphaProgressFile.LoadSlot(slot);
                stamps[i].text = state != null ? AlphaProgressFile.SlotTime(slot).ToString("yyyy-MM-dd  HH:mm")
                    : AlphaProgressFile.HasSlot(slot) ? "存档无法读取" : "空档位";
                progress[i].text = Describe(state);
                loads[i].interactable = state != null;
            }
        }

        static readonly AlphaStoryData Story = Resources.Load<AlphaStoryData>("AlphaStory/AlphaStory");

        /// <summary>
        /// 档位里能证实的进度：日程表上第一个还没完成的阶段。存档不记区域和站位，所以这里只报阶段，
        /// 不从章节名反推人当时在哪。
        /// </summary>
        internal static string Describe(AlphaPuzzleState state)
        {
            if (state == null) return "—";
            if (Story == null) return $"已完成 {state.Solved.Count} 项";
            int index = AlphaStoryRules.Current(Story, state);
            if (index >= Story.Stages.Length) return "主线已完成\n巨钟恢复运转";
            var stage = Story.Stages[index];
            string goal = !string.IsNullOrEmpty(stage.StepTitle) ? stage.StepTitle : stage.Hint;
            int stop = goal.IndexOf('。');
            if (stop > 0) goal = goal.Substring(0, stop);
            if (goal.Length > 20) goal = goal.Substring(0, 19) + "…";
            return stage.Title + "\n" + goal;
        }

        void Write(int slot)
        {
            if (!flow || confirmation) return;
            void Save()
            {
                status.text = flow.SaveToSlot(slot) ? $"已保存到存档 {slot:00}" : "保存失败。";
                Refresh();
            }
            if (AlphaProgressFile.HasSlot(slot))
                confirmation = FigmaConfirmationDialog.Open(transform, FigmaConfirmationDialog.ActionKind.Overwrite, Save, flow.Input);
            else Save();
        }

        void Read(int slot)
        {
            if (confirmation) return;
            confirmation = FigmaConfirmationDialog.Open(transform, FigmaConfirmationDialog.ActionKind.Load, () =>
            {
                var state = AlphaProgressFile.LoadSlot(slot);
                if (state == null || !Application.CanStreamedLevelBeLoaded(Town) || AlphaObserverMode.BlocksSave)
                {
                    status.text = "无法读取此存档。";
                    Refresh();
                    return;
                }
                if (flow && !flow.TryLoadScene(Town))
                {
                    status.text = "无法进入小镇，原存档已保留。";
                    return;
                }
                AlphaMainlineFlow.RequestLoad(state);
                if (!flow) loadTown();
            }, flow ? flow.Input : null);
        }
    }
}
