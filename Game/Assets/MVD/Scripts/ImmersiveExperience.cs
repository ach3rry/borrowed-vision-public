using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    [DefaultExecutionOrder(100)]
    public sealed class ImmersiveExperience : MonoBehaviour
    {
        const string ArrivalMessage = "街道左边的书店亮着灯。";
        public PrototypeGameManager Game;
        public PlayerInteractor Interactor;
        public SpatialSoundscape Sound;
        public ItemInspection Inspection;
        public ImmersiveVision Vision;
        public SwingDoor BookDoor,ArchiveDoor;
        public Transform Drawer;
        public EvidenceRecord[] Records;
        public ImmersiveProgress Progress=new ImmersiveProgress();
        public ImmersiveOptions Options=new ImmersiveOptions();
        /// <summary>α0.1 新版谜题状态；与旧五幕状态分开保存，旧档缺字段时新建（#71）。</summary>
        public AlphaPuzzleState AlphaState=new AlphaPuzzleState();
        public EvidenceRecord Reading {get;private set;}
        public int DialogueStep {get;private set;}
        public PerspectiveId PendingPerspective;
        public bool CanBorrow=>DialogueStep>=2;
        public bool CanFinish=>Progress.Evidence.Contains("archive_final");
        [Tooltip("「书店」足迹判定区 (xMin, xMax, zMin, zMax)。默认 = Town_Immersive 原值；V03 的书店在 z=18，由 P1GameplayWire 改写。")]
        public Vector4 BookshopZone=new Vector4(-53f,-45f,7f,11.5f);
        public string savePathOverride;
        /// <summary>存档槽位。savePathOverride 非 null 时走它（测试隔离用：绝不碰玩家真实存档）。</summary>
        public string SavePath=>savePathOverride ?? DefaultSavePath;
        /// <summary>标题「继续」按钮与自动读档共用的默认存档位置。</summary>
        public static string DefaultSavePath=>Path.Combine(Application.persistentDataPath,"BorrowedVision_Immersion.json");
        /// <summary>标题「继续」置位：SimpleTitleUI 在闭瞳转场前设置，进入场景后由 Start 自动读取。</summary>
        public static bool PendingTitleLoad;
        /// <summary>默认存档是否存在（决定标题「继续」是否可点）。</summary>
        public static bool HasDefaultSave()=>File.Exists(DefaultSavePath);
        string OptionsPath=>Path.Combine(Application.persistentDataPath,"BorrowedVision_Options.json");
        public bool HasSave=>File.Exists(SavePath);
        public string DialogueSpeaker=>Game.DialogueId=="station_master"?"老站长":"档案管理员";
        public string DialogueLine=>dialogues[Game.DialogueId=="station_master"?0:1][Mathf.Clamp(DialogueStep,0,2)];
        readonly string[][] dialogues={
            new[]{"鞋底湿透了吧。棚底还有一块干地方，别急着赶路。","我每天把时刻表理一遍。以前末班车经过，桥那头的联络台总会应一声。","想看看旧路？那就借我的眼睛。过桥以后，记得给后面的人留一盏灯。"},
            new[]{"先把雨水留在门外。纸比人怕潮。","我在整理十二年前的设备清单。站长记得钟声，我只能按记录往下查。","有些编号还在漆底下。借我的眼睛看看吧，但别急着把看到的都当成结论。"}};
        string lastDialogue;
        float holdAt;
        bool qOpened,started;
        Vector3 drawerClosed;

        void Start()
        {
            if(Game==null||Sound==null||Inspection==null||Vision==null||BookDoor==null||ArchiveDoor==null||Records==null||Drawer==null||Interactor==null)
                throw new InvalidOperationException("沉浸式流程引用不完整。");
            drawerClosed=Drawer.localPosition;
            // 场景接管复用现有会话；只有全新一局才用组件默认状态（#90 复审第 2 条）。
            AlphaState=AlphaPuzzleRuntime.AdoptSession(this,AlphaState);
            Game.Changed+=Changed;
            var loadedOptions=TryLoadOptions(OptionsPath);
            if(loadedOptions!=null)Options=loadedOptions;   // 空文件/损坏/越界一律保留默认值，原文件不动（#15）
            ApplyOptions();
            if(GetComponent<PhotoMode>()==null)gameObject.AddComponent<PhotoMode>();   // 运行时注册照片模式：存量场景免重建（#30/#47）
            started=true;
            if(PendingTitleLoad)
            {
                PendingTitleLoad=false;
                LoadGame();   // 成功/失败都自带提示，开局语不再覆盖它（#15）
            }
            else Game.Notify(ArrivalMessage);
        }
        // 场景卸载不结束会话：普通切场景也要保住进行中的状态，会话只由显式「返回标题」结束。
        void OnDestroy(){if(Game!=null)Game.Changed-=Changed;}
        void Changed()
        {
            if(Game.Mode==GameplayMode.Dialogue&&lastDialogue!=Game.DialogueId)
            {lastDialogue=Game.DialogueId;DialogueStep=0;Remember(Progress.People,DialogueSpeaker);}
            if(Game.Mode!=GameplayMode.Dialogue)lastDialogue=null;
            if(Game.State.UnlockedStationMaster)Remember(Progress.People,"老站长");
            if(Game.State.UnlockedArchivist)Remember(Progress.People,"档案管理员");
            if(Game.State.ClueACollected)Remember(Progress.Evidence,"clue_a");
            if(Game.State.ClueBCollected)Remember(Progress.Evidence,"clue_b");
        }
        static void Remember(System.Collections.Generic.List<string> values,string value){if(!values.Contains(value))values.Add(value);}
        void Update()
        {
            if(!started)return;
            Vector3 p=Game.Player.transform.position;
            if(p.x<-57)Remember(Progress.Places,"旧车站");
            if(p.x>BookshopZone.x&&p.x<BookshopZone.y&&p.z>BookshopZone.z&&p.z<BookshopZone.w)Remember(Progress.Places,"书店");
            if(p.x>-20&&p.x<24)Remember(Progress.Places,"湿漉漉的广场");
            if(p.x>65&&Mathf.Abs(p.z)<15)Remember(Progress.Places,"档案馆");
            Drawer.localPosition=Vector3.MoveTowards(Drawer.localPosition,drawerClosed+(Progress.DrawerOpen?Vector3.left*.35f:Vector3.zero),Time.deltaTime*.6f);
        }
        public void HandleInput()
        {
            // 叠层同帧已消费 ESC/B（#90 复审）；不从 PrototypeGameManager 调用时也要短路。
            // 协调器持有叠层时输入全归它管：旧入口在同帧先跑的话会跟 Pop 抢同一个 ESC，
            // 留下模式残留（近景关了还要再按一次 ESC 才恢复），所以只要叠层在就整体让位。
            if(AlphaInputCoordinator.InputConsumedThisFrame||AlphaInputCoordinator.OverlayActive)return;
            var k=Keyboard.current;if(k==null)return;
            if(Game.Perspectives.Busy)return;
            if(k.escapeKey.wasPressedThisFrame)
            {
                if(Game.Mode==GameplayMode.Inspect){Inspection.End();return;}
                if(Game.Mode==GameplayMode.Read){CloseReading();return;}
                if(Game.Mode==GameplayMode.Settings){ApplyOptions();SaveOptions();Game.SetMode(GameplayMode.Pause);return;}
                if(Game.Mode==GameplayMode.Complete)return;
                if(Game.Mode==GameplayMode.Journal){Resume();return;}
                Game.SetMode(Game.Mode==GameplayMode.Explore?GameplayMode.Pause:GameplayMode.Explore);return;
            }
            if(k.tabKey.wasPressedThisFrame&&(Game.Mode==GameplayMode.Explore||Game.Mode==GameplayMode.Journal))
            {if(Game.Mode==GameplayMode.Journal)Resume();else Game.SetMode(GameplayMode.Journal);return;}
            if(k.qKey.wasPressedThisFrame){holdAt=Time.unscaledTime;qOpened=false;}
            if(k.qKey.isPressed&&!qOpened&&Game.Mode==GameplayMode.Explore&&Time.unscaledTime-holdAt>.28f)
            {qOpened=true;PendingPerspective=Game.State.ActivePerspective;Game.SetMode(GameplayMode.VisionSelect);}
            if(k.qKey.wasReleasedThisFrame)
            {if(Game.Mode==GameplayMode.VisionSelect)ChooseVision(PendingPerspective);qOpened=false;}
            if(Game.Mode!=GameplayMode.Explore)return;
            if(k.digit1Key.wasPressedThisFrame)Game.Perspectives.RequestSwitch(PerspectiveId.Reality);
            if(k.digit2Key.wasPressedThisFrame)Game.Perspectives.RequestSwitch(PerspectiveId.StationMaster);
            if(k.digit3Key.wasPressedThisFrame)Game.Perspectives.RequestSwitch(PerspectiveId.Archivist);
        }
        public void AdvanceDialogue(){if(Game.Mode==GameplayMode.Dialogue)DialogueStep=Mathf.Min(2,DialogueStep+1);}
        public void AcceptBorrow(){if(Game.Mode==GameplayMode.Dialogue&&CanBorrow)Game.AgreeBorrow();}
        public void ChooseVision(PerspectiveId id)
        {Game.SetMode(GameplayMode.Explore);Game.Perspectives.RequestSwitch(id);}
        public void Resume(){if(Game.Mode==GameplayMode.Inspect)Inspection.End();else if(Game.Mode==GameplayMode.Read)CloseReading();else Game.SetMode(Game.Mode==GameplayMode.Journal&&Game.State.DemoCompleted?GameplayMode.Complete:GameplayMode.Explore);}
        public void Use(SceneInteraction item)
        {
            switch(item.Action)
            {
                case SceneAction.BookDoor:
                    if(BookDoor.SetOpen(!BookDoor.IsOpen))Progress.BookDoorOpen=BookDoor.IsOpen;
                    break;
                case SceneAction.ArchiveDoor:TryOpenArchiveDoor();break;
                case SceneAction.Radio:
                    Sound.SetRadio(!Sound.RadioOn);Progress.RadioOn=Sound.RadioOn;Progress.RadioSuppressed=Sound.RadioSuppressed;
                    Sound.PlayInteraction("switch");Game.Notify(Sound.RadioOn?"旧广播开始播放。":"收音机安静下来。");
                    if(Sound.RadioOn)AddEvidence(item.Evidence);break;
                case SceneAction.Drawer:
                    Progress.DrawerOpen=true;Sound.PlayInteraction("paper");Inspection.Begin(item);break;
                case SceneAction.Inspect:Inspection.Begin(item);break;
                case SceneAction.Read:
                case SceneAction.MemoryMark:
                    Reading=item.Evidence;Sound.PlayInteraction("page");Game.SetMode(GameplayMode.Read);AddEvidence(item.Evidence);break;
            }
        }
        public void CloseReading(){Reading=null;Game.SetMode(GameplayMode.Explore);}
        public EvidenceRecord FindRecord(string id)=>Records.First(r=>r.Id==id);
        public void AddEvidence(EvidenceRecord evidence)
        {
            if(evidence==null)throw new InvalidOperationException("调查点缺少记录。");
            if(Progress.Evidence.Contains(evidence.Id))return;
            Progress.Evidence.Add(evidence.Id);Remember(Progress.Places,evidence.Place);
            Game.Notify("记下了 · "+evidence.Title+"   /   Tab 调查笔记");
        }
        public bool TryOpenArchiveDoor()
        {
            if(Game.State.ArchiveDoorOpen)return true;
            if(!Game.State.ClueACollected||!Game.State.ClueBCollected){Game.Notify("封存条上缺了另一份记录。去听听另一位见证者。");return false;}
            if(Game.State.ActivePerspective!=PerspectiveId.Reality){Game.Notify("回到自己的眼睛，再把两份记录放在一起。");return false;}
            Game.State.ArchiveDoorOpen=true;ArchiveDoor.SetOpen(true);
            Game.Notify("门锁松开了。里面的抽屉还留着一份设备清单。");return true;
        }
        public void ApplyOptions(bool screen=true)
        {
            if(Options==null)throw new InvalidDataException("设置文件为空。");
            Options.Fov=Mathf.Clamp(Options.Fov,68,80);Options.Sensitivity=Mathf.Clamp(Options.Sensitivity,.03f,.3f);
            Options.SubtitleSize=Mathf.Clamp(Options.SubtitleSize,16,30);Options.Quality=Mathf.Clamp(Options.Quality,0,QualitySettings.names.Length-1);
            // 头晃从开关改成强度（#24）：V03 的存档只有开/关，开就按中等强度、关就是 0。
            Game.Player.Sensitivity=Options.Sensitivity;Game.Player.View.fieldOfView=Options.Fov;
            Game.Player.HeadBob=Options.HeadBob?.45f:0f;
            QualitySettings.SetQualityLevel(Options.Quality,true);
            Sound.ApplyVolumes(Options.Environment,Options.Voice,Options.Interaction,Options.Music);
            if(screen)Screen.SetResolution(Options.Width,Options.Height,FullScreenMode.Windowed);
        }
        /// <summary>设置保存失败走通知而非抛出：Esc 关设置与「应用并返回」两条入口都不能被异常打断（#15 评审）。</summary>
        public void SaveOptions()
        {
            try{Write(OptionsPath,JsonUtility.ToJson(Options,true));}
            catch(IOException error){Game.Notify("设置保存失败（原设置未改动）："+error.Message);}
            catch(UnauthorizedAccessException error){Game.Notify("设置保存失败（无权限，原设置未改动）："+error.Message);}
        }
        /// <summary>原子写：先写 .pending 临时文件再整体替换；失败清理临时文件并保留旧档，原始异常交给调用方（#15 评审）。</summary>
        static void Write(string path,string json)
        {
            path=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(path));
            string staging=path+".pending";
            try
            {
                File.WriteAllText(staging,json);
                if(File.Exists(path))File.Replace(staging,path,null);else File.Move(staging,path);
            }
            catch
            {
                try{File.Delete(staging);}catch(IOException){}catch(UnauthorizedAccessException){}   // 清理失败不掩盖原始异常
                throw;
            }
        }
        /// <summary>读设置文件（静态可测，#15）：不存在/空/损坏/数值越界/权限不足都返回 null（=用默认值），原文件永远不动。</summary>
        public static ImmersiveOptions TryLoadOptions(string path)
        {
            try
            {
                if(!File.Exists(path))return null;
                var loaded=JsonUtility.FromJson<ImmersiveOptions>(File.ReadAllText(path));
                if(loaded==null)return null;
                ValidateOptions(loaded);
                return loaded;
            }
            catch(ArgumentException){return null;}
            catch(InvalidDataException){return null;}
            catch(IOException){return null;}
            catch(UnauthorizedAccessException){return null;}   // 权限异常不是 IOException 子类，同样降级默认值（#15 评审）
        }
        public void SaveGame()=>SaveTo(SavePath);
        public void SaveTo(string path)
        {
            if(Game.Perspectives.Busy||Inspection.Active||Game.Mode==GameplayMode.Read)throw new InvalidOperationException("请先结束检查或借眼过渡，再保存。");
            Progress.BookDoorOpen=BookDoor.IsOpen;Progress.RadioOn=Sound.RadioOn;Progress.RadioSuppressed=Sound.RadioSuppressed;
            // 保存与运行时必须同一对象：读档 ReplaceState 后 AlphaState 就是 Current（#90 复审）。
            AlphaState=AlphaPuzzleRuntime.Current??AlphaState??new AlphaPuzzleState();
            var save=new ImmersiveSave{Scene=gameObject.scene.name,Core=Game.State,Progress=Progress,Options=Options,Alpha=AlphaState,Position=Game.Player.transform.position,Yaw=Game.Player.transform.eulerAngles.y,Pitch=Game.Player.Pitch};
            try{Write(path,JsonUtility.ToJson(save,true));}
            catch(IOException error){Game.Notify("保存失败（原档未改动）："+error.Message);return;}
            catch(System.UnauthorizedAccessException error){Game.Notify("保存失败（无权限，原档未改动）："+error.Message);return;}
            Game.Notify("调查进度已保存。");
        }
        public void LoadGame()
        {
            try{LoadFrom(SavePath);}
            catch(InvalidDataException error){Game.Notify("存档无法读取（版本或场景不匹配）："+error.Message+"。原档未改动，按 Esc 继续调查。");}
            catch(IOException error){Game.Notify("读取失败："+error.Message+"。原档未改动，按 Esc 继续调查。");}
            catch(UnauthorizedAccessException error){Game.Notify("读取失败："+error.Message+"。原档未改动，按 Esc 继续调查。");}   // 权限异常不是 IOException 子类，同走读档失败分支（#15 评审）
            catch(ArgumentException error){Game.Notify("存档格式无法读取："+error.Message+"。原档未改动，按 Esc 继续调查。");}
            catch(InvalidOperationException error){Game.Notify("现在不能读档："+error.Message+"。稍后再试。");}
        }
        public void LoadFrom(string path)
        {
            ImmersiveSave save;
            try{save=JsonUtility.FromJson<ImmersiveSave>(File.ReadAllText(path));}
            catch(ArgumentException error){throw new InvalidDataException("存档 JSON 无法解析："+error.Message);}   // 解析失败统一为 InvalidDataException（#15）
            if(save==null||save.Version!=1||save.Scene!=gameObject.scene.name||save.Core==null||save.Progress==null||save.Options==null)
                throw new InvalidDataException("存档版本、场景或必要状态无效。");
            // 旧档没有 Alpha 字段，JsonUtility 反序列化为 null；补默认实例而不是拒绝旧档（#71）。
            if(save.Alpha==null)save.Alpha=new AlphaPuzzleState();
            if(save.Alpha.Solved==null)save.Alpha.Solved=new System.Collections.Generic.List<string>();
            if(save.Alpha.Doors==null)save.Alpha.Doors=new System.Collections.Generic.List<AlphaDoorState>();
            if(!save.Alpha.Validate())throw new InvalidDataException("存档中的 α0.1 谜题状态无效（重复 ID 或非法日程）。");
            if(Game.Perspectives.Busy)throw new InvalidOperationException("请结束借眼过渡后读取存档。");
            if(!Enum.IsDefined(typeof(PerspectiveId),save.Core.ActivePerspective)||!Finite(save.Position.x)||!Finite(save.Position.y)||!Finite(save.Position.z)||!Finite(save.Yaw)||!Finite(save.Pitch)||Mathf.Abs(save.Pitch)>85)
                throw new InvalidDataException("存档视角或位置参数无效。");
            if(save.Progress.Evidence==null||save.Progress.People==null||save.Progress.Places==null||save.Progress.RadioOn&&save.Progress.RadioSuppressed)
                throw new InvalidDataException("存档调查记录或广播状态无效。");
            if(!save.Core.Unlocked(save.Core.ActivePerspective))throw new InvalidDataException("存档使用了未借到的视角。");
            foreach(string id in save.Progress.Evidence)if(!Records.Any(r=>r.Id==id))throw new InvalidDataException("存档包含未知资料："+id);
            if(save.Core.ClueACollected&&!save.Core.UnlockedStationMaster||save.Core.ClueBCollected&&!save.Core.UnlockedArchivist||save.Core.ArchiveDoorOpen&&(!save.Core.ClueACollected||!save.Core.ClueBCollected)||save.Core.DemoCompleted&&(!save.Core.ArchiveDoorOpen||!save.Progress.Evidence.Contains("archive_final")))
                throw new InvalidDataException("存档谜题状态不一致。");
            ValidateOptions(save.Options);
            bool wasEnabled=Game.Player.Body.enabled,bookWas=BookDoor.IsOpen,archiveWas=ArchiveDoor.IsOpen;
            var priorState=Game.State;var priorProgress=Progress;var priorOptions=Options;
            var priorAlpha=AlphaState==null?new AlphaPuzzleState():AlphaState.Clone();
            var priorPosition=Game.Player.transform.position;var priorYaw=Game.Player.transform.eulerAngles.y;var priorPitch=Game.Player.Pitch;
            var priorDoorActive=Game.Door.activeSelf;
            try
            {
                Game.Player.Body.enabled=false;
                BookDoor.SetOpen(save.Progress.BookDoorOpen,true);ArchiveDoor.SetOpen(save.Core.ArchiveDoorOpen,true);
                Vision.ApplyPhysics(save.Core.ActivePerspective);Physics.SyncTransforms();
                bool support=Physics.Raycast(save.Position+Vector3.up*.3f,Vector3.down,.8f,1<<8,QueryTriggerInteraction.Ignore);
                bool blocked=Physics.CheckCapsule(save.Position+Vector3.up*.36f,save.Position+Vector3.up*1.44f,.28f,(1<<8)|(1<<9),QueryTriggerInteraction.Ignore);
                if(!support||blocked)throw new InvalidDataException("存档中的玩家位置没有安全落脚点。");
                Inspection.CancelForLoad();Reading=null;
                // 地点改名迁移（#46）：旧档里的「雨中的广场」原位改写为「湿漉漉的广场」，避免同地两条记录。
                int legacy=save.Progress.Places.IndexOf("雨中的广场");
                if(legacy>=0&&!save.Progress.Places.Contains("湿漉漉的广场"))save.Progress.Places[legacy]="湿漉漉的广场";
                // 从首次门/物理/玩家改动起都在同一回滚区内（#15：落脚检查前也不能泄漏状态）。
                Game.State=save.Core;Progress=save.Progress;Options=save.Options;Game.Door.SetActive(false);
                Vision.ApplyInstant(Game.State.ActivePerspective);
                Game.Player.Place(save.Position,save.Yaw);Game.Player.RestoreLook(save.Pitch);
                Sound.RestoreRadio(Progress.RadioOn,Progress.RadioSuppressed);ApplyOptions();Changed();
                // 状态与玩家都落地后才把谜题状态推回模块；前面任一检查失败都不会触碰它们（#71）。
                AlphaState=save.Alpha;AlphaPuzzleRuntime.ReplaceState(AlphaState);
                var restoreErrors=AlphaPuzzleBridge.RestoreAll();
                // 局部恢复失败不能吞成读档成功：整笔回滚，原档不动（#90 复审第 3 条）。
                if(restoreErrors.Length>0)throw new InvalidDataException("谜题状态恢复失败："+string.Join("；",restoreErrors));
                Game.SetMode(Game.State.DemoCompleted?GameplayMode.Complete:GameplayMode.Explore);Game.Notify("接着上一次的调查。");
            }
            catch
            {
                Game.State=priorState;Progress=priorProgress;Options=priorOptions;
                AlphaState=priorAlpha;AlphaPuzzleRuntime.ReplaceState(AlphaState);AlphaPuzzleBridge.RestoreAll();
                BookDoor.SetOpen(bookWas,true);ArchiveDoor.SetOpen(archiveWas,true);
                if(priorDoorActive)Game.Door.SetActive(true);else Game.Door.SetActive(false);
                Vision.ApplyInstant(priorState.ActivePerspective);
                Game.Player.Place(priorPosition,priorYaw);Game.Player.RestoreLook(priorPitch);
                if(!Game.Player.Body.enabled)Game.Player.Body.enabled=wasEnabled;
                Physics.SyncTransforms();
                Sound.RestoreRadio(priorProgress.RadioOn,priorProgress.RadioSuppressed);ApplyOptions();Changed();
                Game.SetMode(GameplayMode.Explore);
                throw;
            }
        }
        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        static void ValidateOptions(ImmersiveOptions value)
        {
            if(!Finite(value.Sensitivity)||value.Sensitivity<.03f||value.Sensitivity>.3f||!Finite(value.Fov)||value.Fov<68||value.Fov>80||value.SubtitleSize<16||value.SubtitleSize>30||value.Quality<0)   // Quality 上界不校验：档数随环境变化，ApplyOptions 会钳制（#15）
                throw new InvalidDataException("存档中的控制或显示设置无效。");
            foreach(float volume in new[]{value.Environment,value.Voice,value.Interaction,value.Music})if(!Finite(volume)||volume<0||volume>1)throw new InvalidDataException("存档音量超出范围。");
            if(!((value.Width==1920&&value.Height==1080)||(value.Width==1600&&value.Height==900)||(value.Width==1280&&value.Height==720)))throw new InvalidDataException("存档分辨率无效。");
        }
        public void ResetProgress()
        {
            Inspection.CancelForLoad();Reading=null;Progress=new ImmersiveProgress();DialogueStep=0;
            AlphaState=new AlphaPuzzleState();AlphaPuzzleRuntime.ReplaceState(AlphaState);AlphaPuzzleBridge.RestoreAll();
            BookDoor.SetOpen(false,true);ArchiveDoor.SetOpen(false,true);Game.Door.SetActive(false);
            Sound.RestoreRadio(false,false);Vision.ApplyInstant(PerspectiveId.Reality);
        }
        public void NewGame(){Game.ResetDemo();Game.Notify(ArrivalMessage);}
    }
}
