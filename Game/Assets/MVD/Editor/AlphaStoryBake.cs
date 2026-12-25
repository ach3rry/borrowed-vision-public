using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// α0.2 三日主线的资产（#71/#18）：巨钟每天的面板、对话与旁白、日程表、日记里的盒样图。
    /// 只写自己拥有的东西（Assets/MVD/Resources/AlphaStory/、面板 Prefab、一张线索图），不碰正式场景。
    /// 对白按策划《目之所及》主线剧情录入：改词在这里改，重跑本针。
    /// 可重复执行：同名资产就地覆盖。
    /// </summary>
    public static class AlphaStoryBake
    {
        public const string DataDir = "Assets/MVD/Resources/AlphaStory/";
        public const string StoryAsset = DataDir + "AlphaStory.asset";
        public const string DiaryCluePng = "Assets/MVD/Resources/Puzzles/Doc_Diary_Clue.png";
        public const string Day1 = "grid.day1", Day2 = "grid.day2", Day3 = "grid.day3", Day4 = "grid.day4", Stall = "grid.stall";
        const string AnthonyRoute = "前往安东尼的住所。";
        // 12-20 用户：任务提示行末尾不要句号。
        const string TavernRoute = "前往地下酒馆，调查神秘人物的身份";
        const string ChurchRoute = "前往教堂，向主教了解神秘人物。";

        // 团队署名见 README，音乐、角色来源见 Audio_LaCathedrale_Sources 和 Characters/AssetLicenses。
        static AlphaStoryPage[] Credits() => new[]
        {
            new AlphaStoryPage { Top = 376, Height = 381,
                Text = "钟楼之外的世界\n目之所及\n我却无法触及" },
            new AlphaStoryPage { Top = 300, Height = 590,
                Text = "<size=192>目之所及</size>\n<size=36><color=#B39770>终　章</color></size>\n\n<size=54>第九组　制作</size>" },
            new AlphaStoryPage { Top = 224, Height = 690,
                Text = "钢琴曲\n\n<size=56>《沉没的教堂》</size>\n<size=44>作曲　Claude Debussy</size>\n<size=44>钢琴演奏　Ivan Ilić（2006）</size>\n<size=36>Wikimedia Commons · CC BY 3.0</size>\n<size=32>录音节选 30 秒，重新编码、调整低频与响度</size>\n<size=30>来源与许可见随附的音频来源说明</size>" },
            new AlphaStoryPage { Top = 224, Height = 690,
                Text = "人物与服饰\n\n<size=44>人物基础模型　MakeHuman HM08</size>\n<size=44>服装与鞋靴　Mindfront、Elvaerwyn、Donitz、punkduck</size>\n<size=44>胡须　grinsegold、Elvaerwyn</size>\n<size=44>皮肤贴图　MargaretToigo、OnlyTheGhosts</size>" },
            new AlphaStoryPage { Top = 224, Height = 690,
                Text = "角色动作\n\n<size=44>祈祷与行走　Adobe Mixamo</size>\n<size=44>动作捕捉　CMU Graphics Lab Motion Capture Database</size>\n\n<size=32>The data used in this project was obtained from mocap.cs.cmu.edu.</size>\n<size=32>The database was created with funding from NSF EIA-0196217.</size>" },
            new AlphaStoryPage { Top = 224, Height = 690,
                Text = "小镇与室内陈设\n\n<size=44>建筑与道具贴图　Poly Haven、ambientCG</size>\n<size=44>灯具、木箱与酒桶　Poly Haven</size>\n<size=44>维修师住所围裙　Mint · Kitchen Apron</size>\n<size=44>壁炉音效　alexanderche</size>" },
            new AlphaStoryPage { Top = 224, Height = 690,
                Text = "电话与线索\n\n<size=44>旋转电话　Old Phone · audriusm</size>\n<size=36>Sketchfab · CC BY 4.0　拆分模型、调整材质与拨盘印刷</size>\n\n<size=44>电话谜题　星座符号与电话簿</size>" },
            new AlphaStoryPage { Top = 224, Height = 690,
                Text = "声音与字体\n\n<size=40>电话、机关与巨钟音效制作工具　Earshot · Leon Lin</size>\n<size=40>标题　汇文明朝体 · 特里王、bosswnx 修正版</size>\n<size=40>正文　思源宋体 · Adobe</size>\n<size=40>界面　Noto Serif SC · Google</size>\n\n<size=32>第三方素材版权归各自权利人所有</size>" }
        };

        [MenuItem("Tools/Group 9/Alpha/Update Credits")]
        public static void UpdateCredits()
        {
            var story = AssetDatabase.LoadAssetAtPath<AlphaStoryData>(StoryAsset);
            if (!story) throw new FileNotFoundException("找不到正式剧情资产。", StoryAsset);
            story.Stages.Single(stage => stage.Id == "done").Pages = Credits();
            if (!story.Validate(out string error)) throw new InvalidOperationException(error);
            EditorUtility.SetDirty(story);
            AssetDatabase.SaveAssetIfDirty(story);
            Debug.Log("[AlphaStoryBake] CREDITS_SAVED");
        }

        internal static void UpdateFlatStreetHints()
        {
            var story = AssetDatabase.LoadAssetAtPath<AlphaStoryData>(StoryAsset);
            if (!story) throw new FileNotFoundException("找不到正式剧情资产。", StoryAsset);
            story.Stages.Single(stage => stage.Id == "anthony.door").Hint = AnthonyRoute;
            story.Stages.Single(stage => stage.Id == "tavern.door").Hint = TavernRoute;
            story.Stages.Single(stage => stage.Id == "church.talk").Hint = ChurchRoute;
            EditorUtility.SetDirty(story);
            AssetDatabase.SaveAssetIfDirty(story);
        }

        [MenuItem("Tools/Group 9/Alpha/Build Story Assets")]
        public static void Run()
        {
            Directory.CreateDirectory(DataDir);
            if (!AssetDatabase.IsValidFolder(DataDir.TrimEnd('/')))
                AssetDatabase.CreateFolder("Assets/MVD/Resources", "AlphaStory");
            BuildPanels();
            BuildData();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AlphaStoryBake] DONE 面板 5 份 · 对话与日程已写入 " + DataDir);
        }

        /// <summary>只重建面板 Prefab，不重写对白和存档数据；修复必经点资产时用。</summary>
        [MenuItem("Tools/Group 9/Alpha/Rebuild Clock Panels")]
        public static void RebuildClockPanels()
        {
            BuildPanels();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AlphaStoryBake] CLOCK_PANELS_REBUILT");
        }

        // ———— 巨钟面板：四天由浅入深，最后一块干净利落 ————

        static Vector2Int[] P(params int[] xy)
        {
            var points = new Vector2Int[xy.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector2Int(xy[i * 2], xy[i * 2 + 1]);
            return points;
        }

        /// <summary>n×n 个节点（n-1 见方），起点左下、终点右上。题面用参考解和禁用边描述，烘焙时按规则核对。</summary>
        static GridLineLayout Layout(int cells, Vector2Int[] witness, Vector2Int[] required = null, Vector2Int[][] missing = null)
        {
            var allowed = GridLineWorkshopBake.AllEdges(cells, cells).ToList();
            if (missing != null)
                foreach (var pair in missing)
                {
                    var edge = new GridLineEdge(pair[0], pair[1]);
                    allowed.RemoveAll(item => item.Equals(edge));
                }
            return new GridLineLayout
            {
                Rule = GridLineRule.RequiredPath,
                Width = cells, Height = cells, Cells = Enumerable.Repeat(-1, cells * cells).ToArray(),
                Routes = new[] { new GridLineRoute { Start = witness[0], End = witness[witness.Length - 1], Required = required ?? Array.Empty<Vector2Int>() } },
                AllowedEdges = allowed.ToArray(),
            };
        }

        static Vector2Int[][] Missing(params int[][] pairs)
        {
            var result = new Vector2Int[pairs.Length][];
            for (int i = 0; i < pairs.Length; i++) result[i] = P(pairs[i][0], pairs[i][1], pairs[i][2], pairs[i][3]);
            return result;
        }

        static GridLineLayout Checked(string name, GridLineLayout layout, Vector2Int[] witness)
        {
            GridLineWorkshopBake.Validate(layout, witness);
            foreach (var node in layout.Routes[0].Required)
                if (!witness.Contains(node)) throw new InvalidOperationException(name + "：参考解没有经过必经点 " + node + "。");
            return layout;
        }

        static void BuildPanels()
        {
            BuildRepairPanels();
            // 保留历史面板资产，供独立工坊及历史场景引用。
            var day3 = P(0, 0, 1, 0, 2, 0, 2, 1, 1, 1, 1, 2, 2, 2, 3, 2, 3, 3);
            var day4 = P(0, 0, 1, 0, 2, 0, 3, 0, 3, 1, 3, 2, 2, 2, 2, 1, 1, 1, 0, 1, 0, 2, 0, 3, 1, 3, 2, 3, 3, 3);

            var panels = new[]
            {
                ("ClockDay3", "查看巨钟的检修面板", Checked("第三天",
                    Layout(3, day3, P(2, 0, 1, 2), Missing(new[] { 1, 0, 1, 1 }, new[] { 2, 1, 2, 2 }, new[] { 0, 2, 0, 3 })), day3)),
                ("ClockDay4", "查看巨钟的检修面板", Checked("第四天",
                    Layout(3, day4, P(3, 0, 1, 1, 2, 2, 0, 3), Missing(new[] { 1, 0, 1, 1 }, new[] { 2, 1, 3, 1 },
                        new[] { 0, 2, 1, 2 }, new[] { 2, 2, 2, 3 }, new[] { 3, 2, 3, 3 })), day4)),
            };
            foreach (var (file, label, layout) in panels)
                GridLineWorkshopBake.Panel(file, label, layout);
        }

        static void BuildRepairPanels(bool includeDayTwo = true)
        {
            // 三块钟面按 Figma「巨钟维修谜题」的原稿：没有禁用轨道，起终点与必经点都在原图上，
            // 解不唯一（第一天 108、第二天 42、最终 1311 条），这里只拿一条最短解做参考解核对规则。
            const string label = "查看巨钟的检修面板";
            // 第一天：3×3 格，起点左下、终点右上，经过 (1,1) 与 (3,2)。
            var dayOne = P(0, 0, 1, 0, 1, 1, 2, 1, 3, 1, 3, 2, 3, 3);
            // 第二天：起点左上、终点右边中上，经过 (1,1)、(2,0)、(2,3)。
            var dayTwo = P(0, 3, 1, 3, 2, 3, 2, 2, 2, 1, 1, 1, 1, 0, 2, 0, 3, 0, 3, 1);
            // 最终维修：4×4 格，经过五个实心六边形，最短 14 条边。
            var final = P(0, 2, 0, 1, 1, 1, 1, 0, 2, 0, 3, 0, 3, 1, 2, 1, 2, 2,
                2, 3, 2, 4, 3, 4, 3, 3, 4, 3, 4, 4);
            GridLineWorkshopBake.Panel("ClockDay1", label, Checked("第一天", Layout(3, dayOne, P(1, 1, 3, 2)), dayOne));
            if (includeDayTwo)
                GridLineWorkshopBake.Panel("ClockDay2", label, Checked("第二天", Layout(3, dayTwo, P(2, 3, 1, 1, 2, 0)), dayTwo));
            GridLineWorkshopBake.Panel("ClockFinal", label, Checked("最终维修",
                Layout(4, final, P(2, 4, 4, 3, 2, 2, 1, 1, 3, 0)), final));
        }

        // ———— 数据：对话、旁白、日程 ————

        // 写台词用的小工具：N 旁白、M 主角独白、S 人物说话、T 电话、R 神明揭示（带黑边）、Q 带选项。
        // 每个都能带 Label（分支落点）和 go（说完跳到的 Label）：分支的答话靠它们绕回问题、汇到主线。
        static AlphaDialogueLine N(string text, string label = "", string go = "") => new AlphaDialogueLine
        { Style = AlphaLineStyle.Narration, Text = text, Label = label ?? "", Goto = go ?? "" };
        static AlphaDialogueLine M(string text, string setEvent = "", string label = "", string go = "") => new AlphaDialogueLine
        { Style = AlphaLineStyle.Monologue, Text = text, SetEvent = setEvent ?? "", Label = label ?? "", Goto = go ?? "" };
        static AlphaDialogueLine S(string speaker, string text, string label = "", string go = "",
            string setEvent = "", string grant = "", string solve = "", AlphaDialogueChoice[] choices = null,
            bool end = false) =>
            new AlphaDialogueLine
            {
                Style = AlphaLineStyle.Speech, Speaker = speaker, Text = text, Label = label ?? "", Goto = go ?? "",
                SetEvent = setEvent ?? "", GrantDocument = grant ?? "", SolvePuzzle = solve ?? "", Choices = choices,
                EndAfterLine = end,
            };
        /// <summary>电话：带选项时把选项直接写在该行上（Q 的等价物，风格仍是电话）。</summary>
        static AlphaDialogueLine T(string speaker, string text, string label = "", string go = "",
            AlphaDialogueChoice[] choices = null) => new AlphaDialogueLine
        {
            Style = AlphaLineStyle.Phone, Speaker = speaker, Text = text, Label = label ?? "", Goto = go ?? "", Choices = choices,
        };
        static AlphaDialogueLine R(string speaker, string text, string label = "", string go = "", string setEvent = "",
            AlphaDialogueChoice[] choices = null) => new AlphaDialogueLine
            {
                Style = AlphaLineStyle.Revelation, Speaker = speaker, Text = text, Label = label ?? "",
                Goto = go ?? "", SetEvent = setEvent ?? "", Choices = choices,
            };
        static AlphaDialogueLine Q(string speaker, string text, params AlphaDialogueChoice[] choices) => new AlphaDialogueLine
        { Style = AlphaLineStyle.Revelation, Speaker = speaker, Text = text, Choices = choices };
        /// <summary>只列选项、不再生成引导台词的节点：运行时保留上一句原稿对白、人物名和语气。
        /// ContinueGoto/ContinueChoiceId 是选项区外独立的「继续」控件；空 = 本节点不允许退出。</summary>
        static AlphaDialogueLine P(string label, AlphaDialogueChoice[] choices,
            string continueGoto = "", string continueChoiceId = "") => new AlphaDialogueLine
        {
            Label = label ?? "", Choices = choices, ContinueGoto = continueGoto ?? "", ContinueChoiceId = continueChoiceId ?? "",
        };
        static AlphaDialogueChoice C(string text, string label, string id, AlphaDialogueChoiceKind kind = AlphaDialogueChoiceKind.Decision) =>
            new AlphaDialogueChoice { Text = text, Goto = label, ChoiceId = id, Kind = kind };

        static AlphaDialogueScript Script(string id, string note, params AlphaDialogueLine[] lines)
        {
            string path = DataDir + "D_" + id + ".asset";
            var script = AssetDatabase.LoadAssetAtPath<AlphaDialogueScript>(path);
            if (script == null)
            {
                script = ScriptableObject.CreateInstance<AlphaDialogueScript>();
                AssetDatabase.CreateAsset(script, path);
            }
            script.Id = id;
            script.Note = note;
            script.CompletionId = id;
            string legacyCompletion = "";
            foreach (var line in lines)
                if (line != null && !string.IsNullOrEmpty(line.SetEvent)) legacyCompletion = line.SetEvent;
            script.LegacyCompletionEvent = legacyCompletion;
            script.Lines = lines;
            if (!script.Validate(out string error)) throw new InvalidOperationException("对话数据无效：" + error);
            EditorUtility.SetDirty(script);
            return script;
        }

        const string Doc = "按策划《目之所及》主线剧情录入（2026-12-10）。";

        static AlphaStoryData StoryAssetOf(List<AlphaStoryStage> stages)
        {
            var story = AssetDatabase.LoadAssetAtPath<AlphaStoryData>(StoryAsset);
            if (story == null)
            {
                story = ScriptableObject.CreateInstance<AlphaStoryData>();
                AssetDatabase.CreateAsset(story, StoryAsset);
            }
            story.Stages = stages.ToArray();
            if (!story.Validate(out string error)) throw new InvalidOperationException("日程表无效：" + error);
            EditorUtility.SetDirty(story);
            return story;
        }

        static AlphaStoryStage Stage(string id, string title, AlphaStoryKind kind, string require, AlphaWorldPeriod period,
            string hint, AlphaDialogueScript intro = null, AlphaDialogueScript outro = null,
            bool introAtTableau = false)
        {
            var stage = new AlphaStoryStage
            {
                Id = id, Title = title, Hint = hint, Period = period,
                Require = new AlphaStoryRequire { Kind = kind, Id = require },
                Intro = intro, Outro = outro, IntroAtTableau = introAtTableau,
            };
            return stage;
        }

        static void BuildData()
        {
            // 台词按策划《目之所及》主线剧情（2026-12-10）录入。同一个人的几句话并进一个文本框；
            // 能反复问的几组问题用小选项绕回问题本身，汇合处给出往下走的选项。

            // ——— 第一幕：时间秩序 · 第一天 ———
            var day1 = Script("day1.intro", Doc,
                N("施达沃尔夫小镇，一座依靠工业生产维持生计的小镇。时间被划分成分秒，人们依赖时钟确认并安排自己的生活。"),
                N("早上八点，街心巨钟敲响三声，小镇苏醒。而负责维护这座巨钟的，是一名年轻的机械维修师。"),
                M("又是新的一天。检查完街心那块，还要回家修好几块表，希望能赶上工期。"));
            var day1Out = Script("day1.outro", Doc,
                M("这些年，工厂越来越多。以前需要几个人完成的工作，现在只需要一台机器。大家都说这是好事。"));

            // ——— 第二天 ———
            var day2Intro = Script("day2.intro", Doc,
                M("听父辈说，广场先前来来往往都是艺术展品摊贩。现在，似乎所有人都有赶不完的事情，很少有人停下来。"));
            // 12-20 用户：原来 day2 收尾重复了早上那句。改成短短一句收束，不再复读原话。
            var day2Out = Script("day2.outro", Doc,
                M("第二天的钟也修好了。天色不早，该回去了。"));

            // ——— 第三天：停摆 ———
            var stallIntro = Script("stall.intro", Doc,
                N("维修师醒来时，天色已经大亮。"),
                N("工厂没有响起汽笛，街道上也没有往日的喧闹。"),
                M("今天好像没听到钟声……"),
                M("指针怎么停了！齿轮卡住了？还是传动结构出了问题？"));
            var stallOutro = Script("stall.outro", Doc,
                N("但无论如何操作，钟表都无法重新启动。"));
            var brokenDays = new[]
            {
                new AlphaStoryPage { Text = "「喂，醒醒！已经天亮了。」\n「……听得见吗？」\n\n没有回应。", Top = 310f, Height = 447f },
                new AlphaStoryPage
                {
                    Text = "一天后，\n小镇重新醒来，\n工厂的工人忘了机器的操作方式，\n老板认不出熟悉的顾客，\n有人甚至忘了自己姓甚名谁。\n\n但维修师什么都还记得。",
                    Top = 157f, Height = 854f,
                },
            };

            // ——— 第二幕：遗失的记忆 · 电话 ———
            var callIntro = Script("call.intro", Doc,
                M("得用那台电话向镇中心报告。"));
            var callOutro = Script("call.outro", Doc,
                T("维修师", "我是街心巨钟的维修师。今天早上，巨钟停止了运转。"),
                T("接线员", "停止运转？什么时候的事？"),
                T("维修师", "凌晨三点。镇上的居民也出现了异常。"),
                T("接线员", "……原来你那里也是这样。"),
                P("ask", new[]
                {
                    C("其他地方也有人失忆吗？", "ask.a", "call.ask.other", AlphaDialogueChoiceKind.RepeatableQuestion),
                    C("巨钟以前发生过类似的故障吗？", "ask.b", "call.ask.history", AlphaDialogueChoiceKind.RepeatableQuestion),
                    C("镇中心现在有什么应对措施？", "ask.c", "call.ask.measures", AlphaDialogueChoiceKind.RepeatableQuestion),
                }, "ask.join", "call.ask.leave"),
                T("接线员", "已经有好几处工厂报告了类似的情况。有些工人甚至忘记了怎么启动机器。", "ask.a", "ask"),
                T("接线员", "据我所知没有。那座钟已经正常运转了几十年。", "ask.b", "ask"),
                T("接线员", "我们正在尝试联系各处负责人。但说实话，这边的人也开始忘记一些事情了。", "ask.c", "ask"),
                T("接线员", "如果你还发现什么异常，请尽快告诉我们。", "ask.join"),
                M("我知道了。"),
                M("如果有人在巨钟停摆之前做过什么，也许安东尼会知道，总见他在街心广场上晃悠。"));

            // ——— 安东尼 ———
            var anthonyTalk = Script("anthony.talk", Doc,
                S("安东尼", "你好呀维修师，怎么今天有空登门拜访呀？"),
                S("维修师", "巨钟坏了。你昨天有没有看见什么？"),
                S("安东尼", "我忘了很多东西……日记本的锁我都不记得了怎么打开了，怎么会记得这些。"),
                M("（日记本？说不定里面会有写着谁对巨钟动过手脚。）"),
                S("维修师", "我可以帮你开这个锁。"),
                S("维修师", "……", "anthony.ask", choices: new[]
                {
                    C("我需要看看里面有没有巨钟的线索。", "anthony.a", "anthony.ask.inside"),
                    C("可以借给我看看吗？", "anthony.b", "anthony.ask.borrow"),
                }),
                S("安东尼", "好吧……但你不许告诉妈妈我逃课的事。", "anthony.a", setEvent: "talk.anthony.1", end: true),
                S("安东尼", "那你看完记得还给我。", "anthony.b", setEvent: "talk.anthony.1", end: true));
            var diaryOutro = Script("anthony.diary.outro", Doc,
                M("戴着兜帽的人……"),
                M("如果他真的在巨钟停摆前出现过，也许酒馆老板会知道些什么。他记忆力很好，小镇所有人他都认识。"));

            // ——— 伊万 ———
            var ivan1 = Script("ivan.1", Doc,
                S("伊万", "欢迎光临！虽然今天好像也没什么生意。"),
                P("ivan.ask", new[]
                {
                    C("你知道巨钟停摆的事吗？", "ivan.a", "ivan.ask.clock", AlphaDialogueChoiceKind.RepeatableQuestion),
                    C("我想打听一个人。", "ivan.b", "ivan.ask.person", AlphaDialogueChoiceKind.RepeatableQuestion),
                }, "ivan.join", "ivan.ask.leave"),
                S("伊万", "别说了。没有钟声，连什么时候该开门都不知道了。", "ivan.a", "ivan.ask"),
                S("伊万", "找人？你以前算是找对地方了。可惜我现在连昨天来了哪些客人都记不住。", "ivan.b", "ivan.ask"),
                S("伊万", "不过，你来得正好。帮我看看这个。", "ivan.join"),
                N("伊万指着桌面上的报纸。"),
                S("伊万", "以前我每天都会做这上面的数独游戏。今天却怎么也做不出来。真是见鬼了。"),
                S("维修师", "我来试试。", setEvent: "talk.ivan.1"));
            var ivan2 = Script("ivan.2", Doc,
                S("维修师", "我想向你打听一个戴着兜帽有些像巫师的人。"),
                S("维修师", "他可能是最近来到镇上的外地人。"),
                S("伊万", "外地人倒是不少。不过穿成那样的人，应该很容易让人记住。"),
                S("伊万", "他好像在这里弹过琴。"),
                S("维修师", "什么？"),
                S("伊万", "曲名我忘了。要是能听到那段旋律，说不定能想起来。", setEvent: "talk.ivan.2"));
            var ivan3 = Script("ivan.3", Doc,
                N("演奏结束后，伊万陷入沉默。"),
                S("伊万", "对……正是这首。"),
                S("伊万", "那个人坐在这里弹了很久。弹完以后，他问我，镇上的教堂还开着吗？"),
                S("伊万", "我告诉他，教堂当然还开着，只不过现在没多少人去了。"),
                S("维修师", "你觉得他是教堂里的人吗？"),
                S("伊万", "不像主教，也不像我见过的任何一个传教士。"),
                S("伊万", "你去教堂看看吧。主教也许认识他。"),
                S("伊万", "对了，这本书你带上。"),
                S("维修师", "圣经故事书？"),
                S("伊万", "主教之前总喜欢问人上面的问题，说不定能用它套套近乎。", setEvent: "talk.ivan.3", grant: "doc.bible"));

            // ——— 第三幕：被遗忘的信仰 · 主教 ———
            var bishop1 = Script("bishop.1", Doc,
                S("主教", "已经很久没有人主动走进这里了。"),
                S("主教", "孩子，你为何而来？", "bishop.why", choices: new[]
                {
                    C("我在寻找一个戴兜帽的人。", "bishop.a", "bishop.why.hood"),
                    C("我想知道居民失忆的原因。", "bishop.b", "bishop.why.memory"),
                    C("巨钟停止了运转，我需要找到解决办法。", "bishop.c", "bishop.why.clock"),
                }),
                S("主教", "有些人来到这里，并不需要向任何人通报自己的姓名。", "bishop.a", "bishop.join"),
                S("主教", "人们终于开始在意自己遗忘了什么吗？", "bishop.b", "bishop.join"),
                S("主教", "你还是和以前一样关心那座钟。", "bishop.c", "bishop.join"),
                S("维修师", "你是不是知道些什么？", "bishop.join"),
                S("主教", "在回答你的问题之前，我想先问你一个问题。"),
                S("主教", "这些年，你还记得多少过去的故事？"),
                P("bishop.past", new[]
                {
                    C("我对宗教没有太多了解。", "bishop.pa", "bishop.past.knowledge", AlphaDialogueChoiceKind.RepeatableQuestion),
                    C("我读过一些圣经故事。", "bishop.pb", "bishop.past.stories", AlphaDialogueChoiceKind.RepeatableQuestion),
                    C("这和居民失忆有什么关系？", "bishop.pc", "bishop.past.memory", AlphaDialogueChoiceKind.RepeatableQuestion),
                }, "bishop.past.join", "bishop.past.continue"),
                S("主教", "无妨。承认自己不知道，也是一件难得的事情。", "bishop.pa", "bishop.past"),
                S("主教", "那么，希望你仍然记得其中的内容。", "bishop.pb", "bishop.past"),
                S("主教", "也许等你回答完，就会明白。", "bishop.pc", "bishop.past"),
                S("主教", "我曾拥有一切，一日之间却失去所有。", "bishop.past.join", setEvent: "talk.bishop.1"),
                S("主教", "三位友人曾试图解释我的苦难，却无人能够解答我的疑问。"),
                S("主教", "我转头求助摆渡人，神却在旋风中问我："),
                S("主教", "「我立大地根基之时，你在何处？」"),
                S("主教", "这个人是谁？", "bishop.ask", choices: new[]
                {
                    C("摩西", "bishop.ask.moses", "bishop.job.moses", AlphaDialogueChoiceKind.AnswerAttempt),
                    C("约伯", "bishop.ask.job", "bishop.job.job", AlphaDialogueChoiceKind.AnswerAttempt),
                    C("亚伯拉罕", "bishop.ask.abraham", "bishop.job.abraham", AlphaDialogueChoiceKind.AnswerAttempt),
                    C("请让我再想一想。", "bishop.ask.think", "bishop.job.defer", AlphaDialogueChoiceKind.Continue),
                }),
                S("主教", "摩西曾带领他的族人离开苦难之地，但我所说的那个人，并没有承担这样的使命。", "bishop.ask.moses", "bishop.ask"),
                S("主教", "正是约伯。", "bishop.ask.job", solve: "lock.job"),
                S("主教", "约伯失去了一切。他试图理解自己的苦难，却发现自己无法理解摆渡人的全部意图。"),
                S("维修师", "那他最后得到了答案吗？"),
                S("主教", "或许你可以亲自去问问。", end: true),
                S("主教", "亚伯拉罕的信仰也曾受到考验。不过，他的故事与你听见的这些经历并不相同。", "bishop.ask.abraham", "bishop.ask"),
                S("主教", "当然，时间还很充裕。", "bishop.ask.think", "bishop.leave"),
                M("我可以翻一翻伊万给的那个本子。", label: "bishop.leave"));
            // 主教首次开口的 talk.bishop.1 是首次到达标记（重谈走 bishop.1b），不是整段完成。
            bishop1.LegacyEventIsOpeningGate = true;
            EditorUtility.SetDirty(bishop1);
            // 同一个问题第二次开口：只问谜题本身，选项原样。
            var bishopAgain = Script("bishop.1b", Doc,
                S("主教", "这个人是谁？", "bishop.ask2", choices: new[]
                {
                    C("摩西", "bishop.ask2.moses", "bishop.job.moses", AlphaDialogueChoiceKind.AnswerAttempt),
                    C("约伯", "bishop.ask2.job", "bishop.job.job", AlphaDialogueChoiceKind.AnswerAttempt),
                    C("亚伯拉罕", "bishop.ask2.abraham", "bishop.job.abraham", AlphaDialogueChoiceKind.AnswerAttempt),
                    C("请让我再想一想。", "bishop.ask2.think", "bishop.job.defer", AlphaDialogueChoiceKind.Continue),
                }),
                S("主教", "摩西曾带领他的族人离开苦难之地，但我所说的那个人，并没有承担这样的使命。", "bishop.ask2.moses", "bishop.ask2"),
                S("主教", "正是约伯。", "bishop.ask2.job", solve: "lock.job"),
                S("主教", "约伯失去了一切。他试图理解自己的苦难，却发现自己无法理解摆渡人的全部意图。"),
                S("维修师", "那他最后得到了答案吗？"),
                S("主教", "或许你可以亲自去问问。", end: true),
                S("主教", "亚伯拉罕的信仰也曾受到考验。不过，他的故事与你听见的这些经历并不相同。", "bishop.ask2.abraham", "bishop.ask2"),
                S("主教", "当然，时间还很充裕。", "bishop.ask2.think", "bishop.leave2"),
                M("我可以翻一翻伊万给的那个本子。", label: "bishop.leave2"));
            var columnsIntro = Script("church.columns.intro", Doc,
                S("主教", "墙壁上是当年留下的铭文。"),
                S("维修师", "你能直接告诉我该怎么打开吗？"),
                S("主教", "我记得铭文本身的意义，却也已经忘记了点燃石柱的正确顺序。"));
            Script("church.key.intro", Doc,
                M("这个结构……和安东尼的积木盒很像。"));
            Script("church.key.outro", Doc,
                S("主教", "你找到了钥匙。"),
                P("key.ask", new[]
                {
                    C("安东尼居然知道这个盒子的秘密。", "key.a", "key.ask.secret"),
                    C("这么重要的钥匙，为什么要藏起来？", "key.b", "key.ask.hidden"),
                }, "key.join", "key.ask.leave"),
                S("主教", "那孩子总喜欢跑到教堂里来。他对这些老东西还蛮感兴趣的。", "key.a", "key.ask"),
                S("主教", "以前，人们相信进入这里之前，需要经历一些考验。", "key.b", "key.ask"),
                S("主教", "跟我来吧。", "key.join", setEvent: AlphaStoryDirector.OutroKey("church.key")));

            // ——— 第四幕：借我一双慧眼 ———
            var innerIntro = Script("church.inner.intro", Doc,
                S("主教", "愿过去仍被记得。愿时间重新流动。"));
            var god = Script("god", Doc,
                R("摆渡人", "你终于来了。", "start"),
                S("维修师", "你究竟是谁？"),
                R("摆渡人", "这里的人曾经给过我许多名字。如今，他们大概连其中一个也记不住了。"),
                S("维修师", "为什么所有人都失去了记忆？"),
                R("摆渡人", "在巨钟停摆之前，他们就已经开始遗忘了。"),
                R("摆渡人", "你来到这里，是为了修好那座钟，还是为了寻找一个答案？", "god.purpose", choices: new[]
                {
                    C("我是维修师，修好巨钟是我的职责。", "god.pa", "god.purpose.duty"),
                    C("我想知道这个世界究竟发生了什么。", "god.pb", "god.purpose.truth"),
                    C("我想让所有人恢复记忆。", "god.pc", "god.purpose.memory"),
                }),
                R("摆渡人", "你倒是记得很清楚自己的职责。", "god.pa", "god.join"),
                R("摆渡人", "那你需要看见一些你过去未曾看见的东西。", "god.pb", "god.join"),
                R("摆渡人", "你知道他们真正遗忘了什么吗？", "god.pc", "god.join"),
                S("维修师", "我不知道。", "god.join"),
                S("维修师", "我可能要借一下你的慧眼，看看这里究竟发生了什么。"),
                R("摆渡人", "我见过这里第一座房屋的建成，也见过人们第一次敲响教堂的钟。后来，你们建起了工厂，发明了越来越精密的机器。"),
                R("摆渡人", "你们不再需要等待太阳升起，也不再需要遵循季节的变化。"),
                R("摆渡人", "你们拥有了越来越多的时间，却越来越没有时间。"),
                R("摆渡人", "曾经有人在这里向我祷告，希望来年的收成能够更好。如今，他们只希望机器能够再快一些。"),
                P("god.industry", new[]
                {
                    C("工业发展让许多人的生活变得更好了。", "god.ia", "god.industry.progress", AlphaDialogueChoiceKind.RepeatableQuestion),
                    C("所以你认为工业化本身是错误的？", "god.ib", "god.industry.doubt", AlphaDialogueChoiceKind.RepeatableQuestion),
                    C("人们有权选择自己相信什么。", "god.ic", "god.industry.choice", AlphaDialogueChoiceKind.RepeatableQuestion),
                }, "god.join2", "god.industry.continue"),
                R("摆渡人", "我见过那些变化。饥饿的人有了食物，寒冷的人有了住所。可后来呢？当他们已经拥有足够多的东西之后，又在追求什么？", "god.ia", "god.industry"),
                R("摆渡人", "铁与煤炭从未向任何人许诺过任何东西。如何使用它们，是你们自己的选择。", "god.ib", "god.industry"),
                R("摆渡人", "当然。他们可否还记得，自己为何作出这样的选择？", "god.ic", "god.industry"),
                R("摆渡人", "于是，我让他们停了下来。", "god.join2"),
                S("维修师", "所以，失忆也是你造成的？"),
                R("摆渡人", "是。"),
                S("维修师", "你夺走他们的记忆，和他们主动遗忘有什么区别？"),
                R("摆渡人", "主动遗忘的人，往往意识不到自己失去了什么。"),
                R("摆渡人", "我希望他们能够察觉这一点。"),
                S("维修师", "失去记忆真的能让他们重新思考吗？"),
                R("摆渡人", "我无法替他们思考。我只是给了他们停下来的机会。"),
                R("摆渡人", "未来存在于过去，而你们为了未来正在抛弃过去曾拥有的东西。"),
                R("摆渡人", "你们对这个世界来说跑得太快了。终有一天，你们会忘记自己是谁。"),
                S("维修师", "为什么只有我没有失去记忆？"),
                R("摆渡人", "总要有人记得时间原本如何流动。"),
                R("摆渡人", "你是这座钟的维修师。你比任何人都清楚，它为什么需要有人维护。"),
                P("god.why", new[]
                {
                    C("所以你早就知道我会来找你？", "god.wa", "god.why.knew"),
                    C("你把这一切都交给了我？", "god.wb", "god.why.entrusted"),
                    C("就算知道这些，我又能改变什么？", "god.wc", "god.why.powerless"),
                }),
                R("摆渡人", "我知道你会尝试修好它。至于你是否会来到这里，那是你自己的选择。", "god.wa", "god.join3"),
                R("摆渡人", "我从未要求你承担整个小镇的命运。", "god.wb", "god.join3"),
                R("摆渡人", "那正是你需要自己回答的问题。", "god.wc", "god.join3"),
                S("维修师", "如果我修好巨钟，他们就能恢复记忆吗？", "god.join3"),
                R("摆渡人", "我会让这场停滞结束。"),
                R("摆渡人", "但你已经看见了，这座钟真正停摆之前，小镇就已经遗忘了许多东西。"),
                R("摆渡人", "你能够修好它。至于其他的呢？"),
                P("god.choose", new[]
                {
                    C("至少，我可以做好自己应该做的事情。", "god.ca", "god.choose.duty"),
                    C("我还是希望他们能够有所改变。", "god.cb", "god.choose.hope"),
                    C("我不知道修好巨钟究竟是不是正确的决定", "god.cc", "god.choose.uncertain"),
                }),
                R("摆渡人", "那么，去履行你的职责吧。", "god.ca", "god.join4"),
                R("摆渡人", "希望并没有错。只是你无法代替他们作出选择。", "god.cb", "god.join4"),
                R("摆渡人", "你不必等到理解世间的一切，才决定自己今天该做什么。", "god.cc", "god.join4"),
                R("摆渡人", "去吧，维修师。", "god.join4"),
                R("摆渡人", "时间已经停得够久了。", setEvent: "seen.god"));

            var ending = BuildEnding();

            // ——— 日程表 ———
            const AlphaWorldPeriod Normal = AlphaWorldPeriod.Normal, Stalled = AlphaWorldPeriod.Stalled, Restored = AlphaWorldPeriod.Restored;
            const AlphaStoryKind Puzzle = AlphaStoryKind.Puzzle, Event = AlphaStoryKind.Event, Read = AlphaStoryKind.Read, Narrative = AlphaStoryKind.Narrative;
            var stages = new List<AlphaStoryStage>
            {
                Day("day1", "第一天", Day1, "打开巨钟下方的检修面板。", day1, day1Out),
                Day("day2", "第二天", Day2, "去钟表广场，查看巨钟下方的检修面板。", day2Intro, day2Out),
                Wake("stall", "第三天 · 停摆", Stall, "第三天清晨。八点没响——镇上安静得反常。", stallIntro, stallOutro),
                Stage("call", "巨钟停摆", Puzzle, AlphaPuzzleState.PhonePuzzleId, Stalled, "致电镇中心。", callIntro, callOutro),
                Stage("anthony.door", "安东尼家", Puzzle, "grid.anthony", Stalled, AnthonyRoute),
                Stage("anthony.talk", "安东尼", Event, "talk.anthony.1", Stalled, "和安东尼谈谈。"),
                Stage("anthony.box", "积木盒", Puzzle, "box.anthony", Stalled, "看看安东尼卧室书桌上的积木盒。"),
                Stage("anthony.diary", "日记", Read, "doc.diary", Stalled, "翻开盒里的日记，读到最后一页。B 可以随时重读。", null, diaryOutro),
                Stage("tavern.door", "金匙酒馆", Puzzle, "grid.tavern", Stalled, TavernRoute),
                Stage("tavern.talk1", "酒馆老板", Event, "talk.ivan.1", Stalled, "吧台后面的就是伊万。和他谈谈。"),
                Stage("tavern.sudoku", "报纸数独", Puzzle, "sudoku.tavern", Stalled, "伊万给的报纸在吧台转角。把中缝的数独填完。"),
                Stage("tavern.talk2", "伊万的记忆", Event, "talk.ivan.2", Stalled, "把数独填完了。回去告诉伊万。"),
                Stage("tavern.piano", "沉没的教堂", Puzzle, "piano.bass", Stalled, "走到吧台旁的钢琴前，补上那首曲子缺的低音。"),
                Stage("tavern.talk3", "伊万的答复", Event, "talk.ivan.3", Stalled, "回吧台找伊万。"),
                Stage("church.talk", "教堂", Puzzle, "lock.job", Stalled, ChurchRoute),
                Stage("church.columns", "石柱机关", Puzzle, "pillar.church", Stalled, "读墙上的铭文，按铭文给的次序按下石柱。", columnsIntro),
                Stage("church.key", "教堂钥匙盒", Puzzle, "box.church_key", Stalled, "寻找教堂内室的钥匙。", null),
                Stage("church.return", "黄铜钥匙", Event, AlphaStoryDirector.OutroKey("church.key"), Stalled, "回中殿与主教交谈。"),
                Stage("church.inner", "内室", Event, "seen.god", Stalled, "用黄铜钥匙打开祭坛后的门。", innerIntro, null, true),
                Stage("ending", "结局", Puzzle, "comic.ending", Stalled, "看完内室里的分镜。"),
                Stage("final", "巨钟", Puzzle, "grid.clock", Stalled, "返回街心广场，修复巨钟。"),
                Finale("done", "恢复", "巨钟恢复运转。可以继续在小镇上走走。", ending),
            };
            stages.Single(stage => stage.Id == "stall").Pages = brokenDays;
            stages.Single(stage => stage.Id == "done").Pages = Credits();

            AlphaStoryStage Day(string id, string title, string require, string hint, AlphaDialogueScript intro, AlphaDialogueScript outro)
            {
                var stage = Stage(id, title, Puzzle, require, Normal, hint, intro, outro);
                stage.StepTitle = "巨钟的检修面板";
                stage.StartAtHome = true;
                stage.ClockHour = 7;
                stage.ClockMinute = 40;
                stage.ChimeOnComplete = true;
                return stage;
            }

            // 停摆那天是过场：醒来、发现、尝试都写在旁白里，玩家原地听完，屏幕黑下去接故事页。
            AlphaStoryStage Wake(string id, string title, string require, string hint, AlphaDialogueScript intro, AlphaDialogueScript outro)
            {
                var stage = Stage(id, title, Narrative, require, Stalled, hint, intro, outro);
                stage.StepTitle = "巨钟停摆";
                stage.StartAtHome = true;
                stage.ClockHour = 3;
                return stage;
            }

            static AlphaStoryStage Finale(string id, string title, string hint, AlphaDialogueScript outro)
            {
                var stage = Stage(id, title, Puzzle, "", AlphaWorldPeriod.Restored, hint, null, outro);
                stage.ClockHour = 8;
                return stage;
            }

            stages.Single(stage => stage.Id == "final").ClockHour = 3;
            stages.Single(stage => stage.Id == "ending").OpenOnEnter = "comic.ending";
            stages.Single(stage => stage.Id == "anthony.door").LockedLine = "门锁着。现在先回住所，用电话向镇中心报告。";
            stages.Single(stage => stage.Id == "tavern.door").LockedLine = "酒馆是要去的。可先得弄清楚要问什么——先去找安东尼。";
            stages.Single(stage => stage.Id == "tavern.sudoku").LockedLine = "报纸是伊万的。先和他打个招呼。";
            stages.Single(stage => stage.Id == "tavern.piano").LockedLine = "琴不该由一个外人先弹。先听听伊万怎么说。";
            stages.Single(stage => stage.Id == "church.talk").LockedLine = "主教在等。先和他说上话。";
            stages.Single(stage => stage.Id == "church.columns").LockedLine = "石柱纹丝不动。先回答主教的问题。";
            stages.Single(stage => stage.Id == "call").LockedLine = "上班之前不打电话。巨钟八点要响。";
            stages.Single(stage => stage.Id == "church.key").StepTitle = "寻找教堂内室的钥匙";
            stages.Single(stage => stage.Id == "church.key").Hint = "寻找教堂内室的钥匙。";
            StoryAssetOf(stages);

            // 没有对应阶段的台词时说的闲话。
            Script("idle.anthony", Doc, S("安东尼", "盒子……我以前真的会开的。"),
                S("安东尼", "等我记起来怎么开，第一个告诉你。"));
            Script("idle.ivan", Doc, S("伊万", "镇上从前的事，你去问别的老人吧。我这记性，不提也罢。"),
                S("伊万", "琴你随便弹，别把酒杯碰倒就行。"));
            Script("idle.bishop", Doc, S("主教", "愿你看清自己脚下的路。"));
            Script("idle.ferryman", Doc, S("摆渡人", "去吧。"));

            // 日记里的盒样图：和教堂钥匙盒用同一份几何配置导出，改题面后重跑本针图样自动跟着变。
            var diary = AssetDatabase.LoadAssetAtPath<ItemDocumentData>("Assets/MVD/Resources/Puzzles/Doc_Diary.asset");
            var key = AssetDatabase.LoadAssetAtPath<BoxProjectionData>("Assets/MVD/Resources/Puzzles/Box_ChurchKey.asset");
            if (diary == null || key == null) throw new FileNotFoundException("缺少日记或钥匙盒数据，先运行 Build Puzzle Data。");
            diary.Pages = PuzzleContentBake.DiaryPages();
            diary.PageImages = new Sprite[] { null, DrawDiaryClue(key) };
            diary.PageClueIds = PuzzleContentBake.DiaryPageClues();
            EditorUtility.SetDirty(diary);
        }

        /// <summary>按转盒顺序画出四个立面，背面和左面水平镜像。</summary>
        static Sprite DrawDiaryClue(BoxProjectionData key)
        {
            const int Cell = 44, Pad = 16, Gap = 30;
            int width = Pad * 2 + Cell * (key.Size.x + key.Size.z) * 2 + Gap * 3;
            int height = Pad * 2 + Cell * key.Size.y;
            var pixels = new Color32[width * height];
            var ink = new Color32(58, 60, 66, 236);
            var grid = new Color32(96, 90, 78, 110);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "DiaryClue" };

            void View(bool[] mask, int columns, int origin, bool mirror = false)
            {
                int rows = mask.Length / columns;
                for (int row = 0; row < rows; row++)
                for (int col = 0; col < columns; col++)
                for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    bool border = x == 0 || y == 0;
                    bool filled = mask[(mirror ? columns - 1 - col : col) + columns * row];
                    var color = filled ? ink : new Color32(0, 0, 0, 0);
                    if (border) color = grid;
                    int px = origin + col * Cell + x, py = Pad + row * Cell + y;
                    if (px < width && py < height) pixels[py * width + px] = color;
                }
            }

            View(key.TargetProjection(BoxProjectionFace.Front), key.Size.x, Pad);
            View(key.TargetProjection(BoxProjectionFace.Side), key.Size.z, Pad + Cell * key.Size.x + Gap);
            int back = Pad + Cell * (key.Size.x + key.Size.z) + Gap * 2;
            View(key.TargetProjection(BoxProjectionFace.Front), key.Size.x, back, true);
            View(key.TargetProjection(BoxProjectionFace.Side), key.Size.z, back + Cell * key.Size.x + Gap, true);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(DiaryCluePng, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(DiaryCluePng);
            var importer = (TextureImporter)AssetImporter.GetAtPath(DiaryCluePng);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(DiaryCluePng)
                ?? throw new InvalidOperationException("教堂木盒的日记插图未生成：" + DiaryCluePng);
        }

        internal static AlphaDialogueScript BuildEnding() => Script("ending.outro", "《目之所及》｜结尾叙事",
            N("清晨八点，巨钟再次敲响。沉睡的小镇重新恢复了往日的秩序，工厂响起汽笛，居民陆续回到自己的工作岗位。"),
            M("一切似乎都恢复了正常。但我知道，巨钟的停摆只是一个开始。机械可以修复，遗失的记忆可以找回，而这个时代积累的问题，依然存在。"),
            M("我终究只是一名维修师。我能够修复自己负责的机械装置，却无法改变整个世界。但明天，巨钟依然需要维护，而我也仍然要继续自己的工作。"));
    }
}
