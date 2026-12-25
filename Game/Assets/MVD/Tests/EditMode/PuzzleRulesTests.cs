using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 谜题纯逻辑与配置的定向测试（#73 / #78 / #77 / #27）。
    /// 不加载正式场景、不跑生成器、不写盘：只测规则、题面数据与 prefab 引用是否成立。
    /// </summary>
    public sealed class PuzzleRulesTests
    {
        // ———— 积木盒 ————

        static readonly Vector3Int Grid = new Vector3Int(4, 3, 3);

        static Vector3Int[] Cells(params int[] xyz)
        {
            var cells = new Vector3Int[xyz.Length / 3];
            for (int i = 0; i < cells.Length; i++) cells[i] = new Vector3Int(xyz[i * 3], xyz[i * 3 + 1], xyz[i * 3 + 2]);
            return cells;
        }

        [Test]
        public void Box_RejectsOverlapFloatAndOutOfBounds()
        {
            var rules = new BoxProjectionRules(Grid, Cells(0, 0, 0));
            Assert.That(rules.CanPlace(new Vector3Int(0, 0, 0), out var overlap), Is.False);
            Assert.That(overlap, Does.Contain("已经有积木"));
            Assert.That(rules.CanPlace(new Vector3Int(1, 2, 1), out var floating), Is.False);
            Assert.That(floating, Does.Contain("悬空"));
            Assert.That(rules.CanPlace(new Vector3Int(4, 0, 0), out var outside), Is.False);
            Assert.That(outside, Does.Contain("超出"));
            Assert.That(rules.CanPlace(new Vector3Int(0, 1, 0), out _), Is.True);
        }

        [Test]
        public void Box_CannotTakeBlockWithSomethingOnTop()
        {
            var rules = new BoxProjectionRules(Grid, Cells(0, 0, 0, 0, 1, 0));
            Assert.That(rules.CanTake(new Vector3Int(0, 0, 0), out var reason), Is.False);
            Assert.That(reason, Does.Contain("压着"));
            Assert.That(rules.CanTake(new Vector3Int(0, 1, 0), out _), Is.True);
        }

        [Test]
        public void Box_MoveKeepsCountAndRejectsNoOps()
        {
            var rules = new BoxProjectionRules(Grid, Cells(0, 0, 0, 2, 0, 2));
            Assert.That(rules.Count, Is.EqualTo(2));
            Assert.That(rules.TryMove(new Vector3Int(0, 0, 0), new Vector3Int(0, 0, 0), out var same), Is.False);
            Assert.That(same, Does.Contain("没有移动"));
            Assert.That(rules.TryMove(new Vector3Int(0, 0, 0), new Vector3Int(0, 1, 0)), Is.False, "不能把自己当作支撑");
            Assert.That(rules.TryMove(new Vector3Int(0, 0, 0), new Vector3Int(2, 1, 2)), Is.True);
            Assert.That(rules.Count, Is.EqualTo(2), "搬动不能改变积木数量。");
            Assert.That(rules.TopOf(0, 0), Is.EqualTo(-1));
        }

        [Test]
        public void Box_DropOntoColumnKeepsStacksPhysical()
        {
            var rules = new BoxProjectionRules(Grid, Cells(0, 0, 0, 1, 0, 1, 1, 1, 1));
            Assert.That(rules.TryDropOnto(new Vector2Int(0, 0), new Vector2Int(0, 0), out var same), Is.False);
            Assert.That(same, Does.Contain("同一列").Or.Contain("这一列"));
            Assert.That(rules.TryDropOnto(new Vector2Int(0, 0), new Vector2Int(2, 2), out _), Is.True);
            Assert.That(rules.TopOf(2, 2), Is.EqualTo(0));
        }

        [Test]
        public void Box_ProjectionAndMatchFollowTheSameConvention()
        {
            // 只有 (1,0,0) 和 (2,0,0) 两块：正视图在第 0 层，侧视图在第 0 层，俯视图两格。
            var rules = new BoxProjectionRules(Grid, Cells(1, 0, 0, 2, 0, 0));
            var front = rules.Project(BoxProjectionFace.Front);
            Assert.That(front[1 + 4 * 0], Is.True);
            Assert.That(front[2 + 4 * 0], Is.True);
            Assert.That(front[0 + 4 * 0], Is.False);
            Assert.That(front[0 + 4 * 1], Is.False);

            var side = rules.Project(BoxProjectionFace.Side);
            Assert.That(side[0 + 3 * 0], Is.True);
            Assert.That(side[0 + 3 * 1], Is.False);

            var top = rules.Project(BoxProjectionFace.Top);
            Assert.That(top[1 + 4 * 0], Is.True);
            Assert.That(top[1 + 4 * 1], Is.False);

            Assert.That(rules.Matches(front, side, top), Is.True, "自己和自己必须判成一致。");
            Assert.That(rules.Matches(front, side, null), Is.True, "未提供的面不参与判定。");
        }

        [Test]
        public void Box_TallStackShowsInEveryHeightRow()
        {
            var rules = new BoxProjectionRules(Grid, Cells(0, 0, 0, 0, 1, 0, 0, 2, 0));
            var front = rules.Project(BoxProjectionFace.Front);
            Assert.That(front[0 + 4 * 0], Is.True);
            Assert.That(front[0 + 4 * 1], Is.True);
            Assert.That(front[0 + 4 * 2], Is.True);
            Assert.That(front[1 + 4 * 2], Is.False);
        }

        // ———— 题面数据 ————

        static BoxProjectionData Box(string name)
        {
            var data = Resources.Load<BoxProjectionData>("Puzzles/" + name);
            Assert.That(data, Is.Not.Null, "缺少 Resources/Puzzles/" + name);
            return data;
        }

        [Test]
        public void BoxData_BothBoxesAreLegalAndNotAlreadySolved()
        {
            foreach (var name in new[] { "Box_Anthony", "Box_ChurchKey" })
            {
                var data = Box(name);
                Assert.That(data.Validate(out var error), Is.True, $"{name}：{error}");
                Assert.That(data.Initial.Length, Is.EqualTo(data.Target.Length),
                    $"{name} 的初始与目标积木数不同，玩家没法靠搬动达成。");
                Assert.That(string.IsNullOrWhiteSpace(data.PuzzleId), Is.False);
            }
        }

        [Test]
        public void BoxData_TargetsAreReachableByColumnMoves()
        {
            // 规则只允许「把某一列顶上的积木挪到另一列顶上」，所以只要总数相同、每列不超过格子高度就一定能到。
            foreach (var name in new[] { "Box_Anthony", "Box_ChurchKey" })
            {
                var data = Box(name);
                var target = new int[data.Size.x * data.Size.z];
                foreach (var cell in data.Target) target[cell.x + data.Size.x * cell.z]++;
                Assert.That(target.Max(), Is.LessThanOrEqualTo(data.Size.y), $"{name} 的目标超过格高。");
                Assert.That(target.Sum(), Is.EqualTo(data.Initial.Length));
            }
        }

        [Test]
        public void BoxData_ChurchBoxStartsHiddenWithReward()
        {
            var church = Box("Box_ChurchKey");
            Assert.That(church.TargetVisibleFromStart, Is.False, "教堂盒的目标应当来自日记，而不是一开始就看得见。");
            Assert.That(church.RewardId, Is.EqualTo("item.church_key"));
            var anthony = Box("Box_Anthony");
            Assert.That(anthony.TargetVisibleFromStart, Is.True);
        }

        [Test]
        public void BoxData_InitialDiffersFromTargetInEveryProjection()
        {
            foreach (var name in new[] { "Box_Anthony", "Box_ChurchKey" })
            {
                var data = Box(name);
                var rules = new BoxProjectionRules(data.Size, data.Initial);
                int different = 0;
                foreach (var face in new[]
                         { BoxProjectionFace.Front, BoxProjectionFace.Side, BoxProjectionFace.Top })
                    if (!BoxProjectionLayout.Same(rules.Project(face), data.TargetProjection(face))) different++;
                Assert.That(different, Is.GreaterThanOrEqualTo(2), $"{name} 开局和目标太像了。");
            }
        }

        // ———— 数独 ————

        [Test]
        public void Sudoku_GivenCellsAreLockedAndConflictsExplained()
        {
            var rules = new Sudoku4x4Rules(new[] { 1, 0, 3, 0, 0, 3, 0, 2, 0, 0, 4, 0, 0, 4, 0, 0 });
            Assert.That(rules.Set(0, 2, out var locked), Is.False);
            Assert.That(locked, Does.Contain("改不了"));
            Assert.That(rules.Set(1, 1, out var row), Is.False, "第 0 行已经有 1 了。");
            Assert.That(row, Does.Contain("这一行"));
            Assert.That(rules.Set(1, 2, out _), Is.True);
            Assert.That(rules.Set(1, 0, out _), Is.True, "清空是合法的。");
            Assert.That(rules[1], Is.EqualTo(0));
        }

        [Test]
        public void Sudoku_DetectsSolvedOnlyWhenCompleteAndLegal()
        {
            var given = new[] { 1, 0, 3, 0, 0, 3, 0, 2, 0, 0, 4, 0, 0, 4, 0, 0 };
            var rules = new Sudoku4x4Rules(given);
            Assert.That(rules.IsSolved(), Is.False);
            rules.Load(new[] { 1, 2, 3, 4, 4, 3, 1, 2, 2, 1, 4, 3, 3, 4, 2, 1 });
            Assert.That(rules.IsSolved(), Is.True);
        }

        [Test]
        public void SudokuData_HasExactlyOneSolutionMatchingTheStoredAnswer()
        {
            var data = Resources.Load<Sudoku4x4Data>("Puzzles/Sudoku_Newspaper");
            Assert.That(data, Is.Not.Null);
            Assert.That(data.Validate(out var error), Is.True, error);
            Assert.That(Sudoku4x4Rules.CountSolutions(data.Given, 3), Is.EqualTo(1), "题面必须唯一解。");
        }

        [Test]
        public void Sudoku_SolverCountsRejectsInconsistentGivens()
        {
            Assert.That(Sudoku4x4Rules.CountSolutions(new[] { 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }), Is.EqualTo(0));
            Assert.That(Sudoku4x4Rules.CountSolutions(new int[16], 3), Is.GreaterThan(1), "空盘不可能唯一。");
        }

        // ———— 知识锁 / 石柱 ————

        [Test]
        public void KnowledgeLockData_IsConfigurableAndPointsAtARealOption()
        {
            var data = Resources.Load<KnowledgeLockData>("Puzzles/KnowledgeLock_Job");
            Assert.That(data, Is.Not.Null);
            Assert.That(data.Validate(out var error), Is.True, error);
            Assert.That(data.Correct, Is.InRange(0, data.Options.Length - 1));
            Assert.That(data.PuzzleId, Is.EqualTo("lock.job"));
        }

        [Test]
        public void PillarData_AnswerUsesStableIdsAndNoDuplicates()
        {
            var data = Resources.Load<PillarSequenceData>("Puzzles/Pillar_Church");
            Assert.That(data, Is.Not.Null);
            Assert.That(data.Validate(out var error), Is.True, error);
            CollectionAssert.AllItemsAreUnique(data.Answer);

            data.Answer = new[] { "I", "I" };
            Assert.That(data.Validate(out var duplicate), Is.False);
            Assert.That(duplicate, Does.Contain("重复"));
        }

        // ———— 曲谱 ————

        static string ScoreFile()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..",
                "SourceAssets/Audio/Scores/sunken-church-bass.score.txt"));
            Assert.That(File.Exists(path), Is.True, path);
            return path;
        }

        [Test]
        public void PianoScore_SourceParsesAndValidates()
        {
            var score = PianoScoreData.Parse(File.ReadAllText(ScoreFile()));
            Assert.That(score.Validate(out var error), Is.True, error);
            Assert.That(score.Tempo, Is.EqualTo(52));
            Assert.That(score.BassTargets().Length, Is.GreaterThan(8), "低音目标事件太少，接不上 #26。");
            Assert.That(score.DurationBeats, Is.GreaterThan(0f));
            Object.DestroyImmediate(score);
        }

        [Test]
        public void PianoScore_BakedAssetMatchesSourceAndStaysInRange()
        {
            var asset = Resources.Load<PianoScoreData>("Puzzles/Score_SunkenChurchBass");
            Assert.That(asset, Is.Not.Null, "先跑 Tools/Group 9/Assets/Build Puzzle Content");
            Assert.That(asset.Validate(out var error), Is.True, error);
            var parsed = PianoScoreData.Parse(File.ReadAllText(ScoreFile()));
            Assert.That(asset.Notes.Length, Is.EqualTo(parsed.Notes.Length), "资产和源文件不一致，需要重新烘焙。");
            Assert.That(asset.Notes.All(n => n.Midi >= 21 && n.Midi <= 108), Is.True);
            Assert.That(asset.BassTargets().All(n => n.Voice == 1), Is.True);
            Object.DestroyImmediate(parsed);
        }

        // ———— Prefab 引用 ————

        [Test]
        public void Prefabs_ExistAndKeepTheirSerializedReferences()
        {
            const string dir = "Assets/MVD/Art/Props/Puzzles/";
            foreach (var file in new[] { "PuzzleBlock", "Box_Anthony", "Box_ChurchKey", "StonePillar", "DocumentProp" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(dir + file + ".prefab");
                Assert.That(prefab, Is.Not.Null, "缺少 prefab：" + dir + file);
            }

            var box = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "Box_Anthony.prefab");
            var puzzle = box.GetComponent<BoxProjectionPuzzle>();
            Assert.That(puzzle, Is.Not.Null);
            Assert.That(puzzle.Data, Is.Not.Null, "积木盒 prefab 丢了题面引用。");
            Assert.That(puzzle.BoxRoot, Is.Not.Null);
            Assert.That(puzzle.TargetMaterial, Is.Not.Null);
            // 安东尼盒不发物品：日记由装配层在解开时显示，盒身没有奖励表现。
            if (!string.IsNullOrEmpty(puzzle.Data.RewardId))
                Assert.That(puzzle.RewardVisual, Is.Not.Null, "发奖励的盒子丢了奖励表现。");

            var pillar = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "StonePillar.prefab")
                .GetComponent<SequencedPillar>();
            Assert.That(pillar, Is.Not.Null);
            Assert.That(pillar.Sink, Is.Not.Null, "石柱没有可下沉的节点。");
            Assert.That(pillar.Seal, Is.Not.Null);
        }
    }
}
