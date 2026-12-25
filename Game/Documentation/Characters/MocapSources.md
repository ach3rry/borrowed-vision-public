# 四名 NPC 正式动作来源与许可（2026-12-18 Character Mainline Closure）

正式动画 7 段中，`Pray` 与 `Walk` 来自 **Adobe Mixamo** 的免费动作（公开仓库里的 Mixamo 导出副本，未购买任何付费素材），其余 5 段来自 **CMU Graphics Lab Motion Capture Database**（`mocap.cs.cmu.edu`）的 BVH 转换版（通过 [una-dinosauria/cmu-mocap](https://github.com/una-dinosauria/cmu-mocap) 镜像下载）。源 BVH 保留在本机 `Local/mocap`；仓库里只放 armature-only FBX（`Game/Assets/MVD/Characters/Animations/Mocap/`），不含原演员身份信息。

## 许可

### CMU

CMU 原文（`READMEFIRST.txt` / `mocap.cs.cmu.edu`）：

> "Use this data! This data is free for use in research and commercial projects worldwide. If you publish results obtained using this data, we would appreciate it if you would send the citation to your published paper to jkh+mocap@cs.cmu.edu, and also would add this text to your acknowledgments section: \"The data used in this project was obtained from mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217.\""
> 以及 Bruce Hahne 的 BVH 转换声明："CMU places no restrictions on the use of the original dataset, and I (Bruce) place no additional restrictions on the use of this particular BVH conversion."

仓库 `THIRD_PARTY_NOTICES` 或课程交付致谢中应保留上句。该数据不是 CC0 名义发布，但作者明确允许研究与商业使用，未要求署名（致谢为礼貌请求）。

### Mixamo（免费）

Mixamo Terms of Use 允许个人、商业、非营利项目使用从 Mixamo 导出的动作（见 Mixamo 官方条款与 three.ws 的许可记录 <https://raw.githubusercontent.com/nirholas/three.ws/refs/heads/main/public/animations/LICENSES.md>：“Mixamo (commercial use OK)… `pray` ← Praying”）。本次用的是 GitHub 公开仓库里他人导出的 Mixamo 动作副本；该仓库本身没有独立 LICENSE 文件，但动作轨/骨架为 Mixamo 导出（下详）。**没有购买 3DTexel 或其他付费素材。**

## 实际使用的片段

CMU 片段均由 BVH 经 Blender 5.3 以 `global_scale=0.075` 导入（约 1.75–1.85m 站高），保留 120 Hz 时间轴。Mixamo 两段（Pray/Walk）为 FBX 30fps。全部只导 armature，Unity 导入时 `animationType=Human`、`avatarSetup=CreateFromThisModel` 自动建 Humanoid Avatar，再重定向到各自模型。Unity clip 的 root rotation 与 root XZ 被烘焙锁定（in-place）；根位移与转向由 `InnerRoomTableau` / `AlphaStoryNpc` 的移动控制器拥有。

| 状态 | 来源 | 描述 | 源帧窗口 | 源时长 | Unity clip | 源文件 SHA-256 | 仓库 FBX SHA-256 |
|---|---|---|---|---|---|---|---|
| Idle | CMU `111_28` | Standing Still（压幅） | 121–960 | 1.00–8.00s | 6.99s | `B44410BE23D5895756B97960E0E40E78365F71A00CA4400EDEC6EA806D1A085D` | `6986E9504B7418BEA8CDD0744EA4B4D585D5773C9A6229D05B8D04979DE6B472` |
| Walk | Mixamo `Walking` | 正常步态循环（见下） | 1–32 @30fps | 1.033s | 1.033s | `F968B1C63DCEAC1230E2D3B67A1EAB0CDE4855CAE17443441D0695549F917EFC` | `2193F1A1660897BD63CE17A0B16FC40BBA52D9ADC02CDA3FF48FB3DE9E8C0FE6` |
| TalkGesture | CMU `18_08` | conversation with hand gestures（压幅） | 347–1904 | 2.89–15.87s | 12.97s | `B57E6BA15CF2BDE4E6E4233DA53425DDE6D91952FB2BFF17A89C5FCE18A1A0CE` | `974B90EE285018F894D258586609050CF392570F12AF924CA15E25A4434491CC` |
| Drowsy | CMU `111_32` | Stretch and yawn（压幅） | 1–749 | 0–6.23s | 6.23s | `92DF8D8CED5D00CAFE432DFFBDDA74F32DD7D466D31D2C7B32CCC464D9C687DB` | `23F4940C1E9AE67639B23BDBE54E3892A4548541B26114A395C9A53EDC4C5099` |
| Recover（一次性） | CMU `111_25` | Shrug（压幅） | 1–292 | 0–2.42s | 2.42s | `1105724204FCD10A7FC7C32DF7F0E8C29A0C2AC7A4FC21D9EDEEDC3BE38263A5` | `DEFD5E35C4BBC259FF564FA4744A5D8A208EF72122C81D200406C72C63312F14` |
| Pray | Mixamo `Praying` | 站立合十（见下） | 1–98 @30fps | 3.233s | 3.233s | `502B1B17ACE7ED69194FA4778E21D44D2DD0CD032F7808AF824819FBDFF504CD`（源 FBX） | `E88FB5E21896D8283B49AE5A08AA8129EFE1770B1593BB81185E6374586C7B4C` |
| Turn | CMU `69_16` | turn in place（压幅） | 95–1129 | 0.79–9.41s | 8.62s | `A4C6EB92819E35F052EE9180F238E72D4DCC6B58E455D8E7E1E15B70275E3D54` | `F72C60D595218B91B416D9380F8369DE1EB1BC122BD830DD80CDA80F53A47295` |

源路径：`https://raw.githubusercontent.com/una-dinosauria/cmu-mocap/master/data/<subject>/<trial>.bvh`；
例如 `111_28` 是 `data/111/111_28.bvh`，`18_08` 是 `data/018/18_08.bvh`。

### 非 CMU：Mixamo 两段（免费）

两份 FBX 都来自 GitHub 仓库 `orodrigzz/JUDGE-NOW` @ `c552eba27f444a7755c7328dbb6f4f0e6e51a1d0` 的 `Assets/Animations/Mannequins/`；该仓库无独立 LICENSE，但文件是 Mixamo 导出（动作轨 `Armature|mixamo.com|Layer0`，`mixamorig:*` 骨架）。**不付费**。

- **Pray**：`NPC_Cura_1@Praying.fbx`（498,960 bytes）= Mixamo `Praying`，98 帧@30fps=3.233s，原地（髋位移 0）。
- 下载副本 SHA-256 `502B1B17ACE7ED69194FA4778E21D44D2DD0CD032F7808AF824819FBDFF504CD`。许可说明见上。
- 处理：Blender 去掉头模型，只导 armature → `BV_Mixamo_Pray.fbx`（SHA 见上）。Unity `NpcAnimationSetup.RebuildPray` 经 `animationType=Human` 自动 Humanoid，生成 `extracted/Pray.anim` 3.233s；`Takes` 中 `Pray` 指向新 FBX，旧 `BV_CMU_Pray.fbx` 仅保留为历史候选，不再接线。
- 手型：Mixamo 原片双手腕已在胸前（约 0.02m 间距，躯干仅 5–14°），但重定向到主教模型后指骨交叉/张开。`NpcAnimationSetup.ClosePrayerFingers` 清零 `.Spread` 曲线；运行时由 `PrayerHandIK` 按当前掌骨几何求接触点与掌宽。实测两侧 `Cross(index-pinky, middle-wrist)` 同向，故 target normal 取 `+transform.right`：左手 raw normal 是掌心→朝内，右手 raw normal 是手背→掌心朝内。手骨朝向在 `OnAnimatorIK` 写，`LateUpdate`（IK 后）再把四指/拇指的 proximal→middle→distal→tip 世界方向 aim 到同一上举方向；不写死 2cm 世界偏移，也不把指骨强制拉回建模 rest。`CharacterActing` 的旧祷告补偿已删除。

- **Walk**：`Richard@Walking.fbx`（392,880 bytes）= Mixamo `Walking`，32 帧@30fps=1.0333s，2 步、位移 1.632m（→0.816m/步、步频 116/min、1.58m/s），髋起伏 0.07m、抬脚 0.14m、首尾脚位差 0mm。Blender 只导 armature → `BV_Mixamo_Walk.fbx`；`NpcAnimationSetup.RebuildWalk` → `Walk.anim` 1.0333s。摆臂的 Arm/Shoulder Front-Back 由 `CalmWalkArms` ×.72（源摆幅实测约 48°/61°，压后约 35°/44°）。**不再使用 `07_04` slow walk 的步幅缩放与压时长**；`InnerRoomTableau.WalkSpeed=1.58`，`StrideScale`/`CycleSeconds` 已删。旧 `BV_CMU_Walk.fbx` 不再被 controller 引用。
- 旧 `BV_CMU_Pray.fbx`（111_02 Bow）与 `BV_CMU_Walk.fbx`（07_04）只保留为历史候选，不接线；`NpcAnimationSetup.Takes` 中 Walk/Pray 已指向新文件。

## 说明 / 边界

- **没有把旧程序化 BV_Anthony_* 动画改名冒充动捕**：旧文件仍在 `Characters/Animations/BV_Anthony_*.fbx` 作为历史回退资料，不再被任何正式 controller 使用；当前控制器引用的是本目录 7 个 `extracted/*.anim`（5 个来自 CMU，Walk/Pray 来自 Mixamo）。
- CMU 无专门“祷告”动作：`Pray` 最终改用 Mixamo `Praying`（见上），不再用 `111_02 Bow`。`Drowsy` 用 `111_32` ×.06，`Recover` 用 `111_25` ×.10；压幅是本地后处理。
- 原 `Idle`（111_28）、`Drowsy`、`TalkGesture`、`Recover`、`Turn` 的源动作幅度很大（头转 56–183°、手最大移动 1–1.7m），不能直接用于常驻姿态：`NpcAnimationSetup.CalmMotion` 以各自静止参考帧压幅——**当前** Idle .08 / Drowsy .06 / Recover .10 / TalkGesture .08 / Turn .12；参考帧：Idle t0、Drowsy 4.95s、Recover 2.1s、TalkGesture/Turn t0。Walk 的骨架与节奏保持 Mixamo 原片，仅摆臂 ×.72。**仍待处理**：这些压幅系数是历史遗留的“压幅掩盖”做法，本轮没有把 CMU 原片逐窗重选，属于已知限制，不作为动作质量达标的依据。
- 步态与脚底：`NpcLocomotion` 用根节点真实水平位移动态设置 `Animator.speed`，并在脚底接近地面时锁定支撑脚、按误差有限补偿骨盆高度。`InnerRoomTableau` 现在祷告结束直接 `StartWalk`；初始约 83° 在走动中转，门洞后用 5 点二次 Bezier `DoorExitArc` 接到墙后点：正常路线 7 点 / 6.41m，不进入停步 `TurnToExit`。`TurnSpeed=180`，`Turn` 仅作 >100° 的异常改向兜底（不锁脚）。全段量得 sole p95=0.0029m、支撑脚 slide p95=0.0004m。未用 NavMesh 室内路径（起点采样落在室外，PathInvalid）；用静态胶囊扫掠 + 玩家阻挡检测验证。
- 所有源文件许可与哈希可在 `Game/Documentation/Characters/MocapSources.md` 复核；本文件也在那里。
