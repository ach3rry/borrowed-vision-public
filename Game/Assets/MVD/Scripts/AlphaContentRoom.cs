using System;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 内容样板间的装配层（#78/#71 接口预留）。只做接线，不做玩法：
    /// 订阅各模块的 OnUse/OnClosed，取得相机后打开，退出时恢复原先的 GameplayMode 和光标。
    /// 正式地图接入时由 #64 的装配组件替换本类的挂载位置即可；各模块的 Open/Close/RestoreSolved 契约不变。
    /// </summary>
    public sealed class AlphaContentRoom : MonoBehaviour
    {
        public PrototypeGameManager Game;
        public FirstPersonController Player;

        public SudokuPuzzle Sudoku;
        public KnowledgeLock Lock;
        public EndingComic Comic;
        public ReadableNote Note;
        public BoxProjectionPuzzle KeyBox;
        public Keyring Keys;
        [Tooltip("面板打开时暂时关掉 IMGUI 抬头显示：MVDHUD 在非 Explore 模式下会画大暂停面板，盖住 uGUI。")]
        public MVDHUD Hud;

        [Tooltip("关闭时是否恢复进入前的 GameplayMode。由统一输入协调器接管时置 false。")]
        public bool ManageMode = true;

        GameplayMode priorMode = GameplayMode.Explore;
        CursorLockMode priorCursor;
        bool priorCursorVisible;
        bool hudWasEnabled = true;
        bool anyOpen;

        public bool AnyOpen => anyOpen;

        void Awake()
        {
            if (Game == null) Game = FindAnyObjectByType<PrototypeGameManager>();
            if (Player == null && Game != null) Player = Game.Player;
            if (Hud == null) Hud = FindAnyObjectByType<MVDHUD>();
        }

        void Start()
        {
            Subscribe();
        }

        void OnDestroy() => Unsubscribe();

        void Subscribe()
        {
            if (Sudoku != null) { Sudoku.OnUse.AddListener(OpenSudoku); Sudoku.OnClosed.AddListener(OnChildClosed); }
            if (Lock != null) { Lock.OnUse.AddListener(OpenLock); Lock.OnClosed.AddListener(OnChildClosed); }
            if (Comic != null) { Comic.OnUse.AddListener(OpenComic); Comic.OnClosed.AddListener(OnChildClosed); }
            if (Note != null) { Note.OnUse.AddListener(OpenNote); Note.OnClosed.AddListener(OnChildClosed); }
            if (KeyBox != null)
            {
                KeyBox.OnUse.AddListener(OpenKeyBox);
                KeyBox.OnClosed.AddListener(OnChildClosed);
                KeyBox.OnReward.AddListener(GrantKey);
            }
        }

        void Unsubscribe()
        {
            if (Sudoku != null) { Sudoku.OnUse.RemoveListener(OpenSudoku); Sudoku.OnClosed.RemoveListener(OnChildClosed); }
            if (Lock != null) { Lock.OnUse.RemoveListener(OpenLock); Lock.OnClosed.RemoveListener(OnChildClosed); }
            if (Comic != null) { Comic.OnUse.RemoveListener(OpenComic); Comic.OnClosed.RemoveListener(OnChildClosed); }
            if (Note != null) { Note.OnUse.RemoveListener(OpenNote); Note.OnClosed.RemoveListener(OnChildClosed); }
            if (KeyBox != null)
            {
                KeyBox.OnUse.RemoveListener(OpenKeyBox);
                KeyBox.OnClosed.RemoveListener(OnChildClosed);
                KeyBox.OnReward.RemoveListener(GrantKey);
            }
        }

        Camera View => Player != null ? Player.View : Camera.main;

        public void OpenSudoku()
        {
            if (Sudoku == null || Sudoku.IsOpen || !Sudoku.Open(View)) return;
            Enter();
        }

        public void OpenLock()
        {
            if (Lock == null || Lock.IsOpen || !Lock.Open(View)) return;
            Enter();
        }

        public void OpenComic()
        {
            if (Comic == null || Comic.IsOpen || !Comic.Open(View)) return;
            Enter();
        }

        public void OpenNote()
        {
            if (Note == null || Note.IsOpen || !Note.Open(View)) return;
            Enter();
        }

        void OpenKeyBox()
        {
            if (anyOpen || Keys == null || !KeyBox.Open(View)) return;
            // 2026-12-17 BV-12：教堂盒目标轮廓只出现在日记，独立教堂场景也不再自动揭示。
            Enter();
        }

        void GrantKey() => Keys.Add(KeyBox.RewardId);

        void Enter()
        {
            if (anyOpen) return;
            anyOpen = true;
            priorMode = Game != null ? Game.Mode : GameplayMode.Explore;
            priorCursor = Cursor.lockState;
            priorCursorVisible = Cursor.visible;
            if (Hud != null) { hudWasEnabled = Hud.enabled; Hud.enabled = false; }
            if (ManageMode && Game != null) Game.SetMode(GameplayMode.Inspect);
            else { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        void OnChildClosed()
        {
            if (!anyOpen) return;
            anyOpen = false;
            if (Hud != null) Hud.enabled = hudWasEnabled;
            if (ManageMode && Game != null) Game.SetMode(priorMode);
            else { Cursor.lockState = priorCursor; Cursor.visible = priorCursorVisible; }
        }

        /// <summary>强制收起所有面板（读档/重开/切场景）。</summary>
        public void CloseAll()
        {
            if (Sudoku != null && Sudoku.IsOpen) Sudoku.Close();
            if (Lock != null && Lock.IsOpen) Lock.Close();
            if (Comic != null && Comic.IsOpen) Comic.Close();
            if (Note != null && Note.IsOpen) Note.Close();
            if (KeyBox != null && KeyBox.IsOpen) KeyBox.Close();
        }

        /// <summary>读档恢复入口（#90 AlphaPuzzleBridge 的 ApplyRestored 可拖到这四个方法）。</summary>
        public void RestoreSudoku(bool solved, string snapshot = null) { if (Sudoku != null) Sudoku.RestoreSolved(solved, snapshot); }
        public void RestoreLock(bool solved, string chosenId = null) { if (Lock != null) Lock.RestoreSolved(solved, chosenId); }
        public void RestoreComic(bool finished) { if (Comic != null) Comic.RestoreFinished(finished); }
        public void RestoreNote(bool read) { if (Note != null) Note.RestoreRead(read); }

        // UnityEvent<bool> 只认单参数方法；上面带可选参数的重载在 Inspector 下拉里选不到。
        public void ApplyRestoredSudoku(bool solved) => RestoreSudoku(solved);
        public void ApplyRestoredLock(bool solved) => RestoreLock(solved);
        public void ApplyRestoredComic(bool finished) => RestoreComic(finished);
        public void ApplyRestoredNote(bool read) => RestoreNote(read);

        /// <summary>一次恢复四项，供没有逐项连线时的装配层使用。</summary>
        public void RestoreAll(bool sudoku, bool knowledgeLock, bool comic, bool note)
        {
            RestoreSudoku(sudoku);
            RestoreLock(knowledgeLock);
            RestoreComic(comic);
            RestoreNote(note);
        }
    }
}
