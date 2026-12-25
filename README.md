# 目之所及 · Borrowed Vision

一款以 19 世纪末欧洲工业小镇为背景的第一人称叙事解谜游戏。你是一名维修师，平日负责校准镇上的钟。第三天，巨钟停摆。沿着电话、酒馆和教堂里的线索，你将借用他人的视角，找回小镇共同遗失的记忆。

**[下载 Windows 64 位试玩版](https://github.com/ach3rry/borrowed-vision-public/releases/download/v1.0-course/BorrowedVision-Win64-DX11.zip)** · [全部下载与附件](https://github.com/ach3rry/borrowed-vision-public/releases/tag/v1.0-course) · [浏览游戏源码](Game/Assets/MVD/Scripts)

![Windows 试玩版的标题菜单](Title.png)

## 开始游戏

1. 在 Windows 电脑上下载上方的 **BorrowedVision-Win64-DX11.zip**，约 828 MiB。游玩只需要这一个文件，无需安装 Unity。
2. 将压缩包完整解压到一个新文件夹。保留同目录下的 `BorrowedVision_Data`、`UnityPlayer.dll` 和其他文件，双击 `BorrowedVision.exe`。
3. 在主菜单选择「开始新游戏」。用 **W A S D** 移动，鼠标转动视角，**E** 与物件交互，**Esc** 退出近景或暂停。

试玩版采用 DirectX 11，包内没有剧情存档。游戏会识别当前 Windows 账户以前保存的进度。希望保留旧进度时请选择「继续游戏」。

如果有声音但画面呈洋红色，先确认下载的是 DX11 版、已完整解压且没有混用旧版文件。反馈时请附显卡型号及 `%USERPROFILE%\AppData\LocalLow\第9组\目之所及\Player.log` 中与图形设备或 Shader 有关的报错，分享前请隐去个人路径。

## 阅读源码和打开工程

课程项目使用 **Unity 6000.6.0f1**、URP 17.6.0 和 Input System。下列三个下载组成公开工程，试玩包无需放进工程目录。

| 下载 | 内容 |
| --- | --- |
| [源码 ZIP](https://github.com/ach3rry/borrowed-vision-public/archive/refs/heads/main.zip) | C#、Shader、正式场景、包依赖、工程设置和构建工具 |
| [BorrowedVision-Art.zip](https://github.com/ach3rry/borrowed-vision-public/releases/download/v1.0-course/BorrowedVision-Art.zip) | 建筑、道具、贴图和界面美术 |
| [BorrowedVision-World.zip](https://github.com/ach3rry/borrowed-vision-public/releases/download/v1.0-course/BorrowedVision-World.zip) | 角色、预制体、剧情、音频、字体和渲染资源 |

先解压源码，进入能看到本 README 和 `Game` 的目录。把两个资源包都解压到这一层，合并同名目录。确认出现 `Game/Assets/Art` 和 `Game/Assets/MVD/Resources`，再用 Unity Hub 添加 `Game`。首次打开需要联网还原 Packages。打开 [Title.unity](Game/Assets/MVD/Scenes/Title.unity) 进入标题菜单，主要玩法在 [Town.unity](Game/Assets/MVD/Scenes/Town.unity)。

**公开工程的限制**　部分第三方原始素材未随源码分发，包括 Mixamo 的行走与祈祷动作及其提取片段、Fab 的烧焦木柴模型和贴图、历史站长模型。相应动画、预制体和材质可能显示缺失引用。完整成品由团队原工程构建，公开工程尚未验证能独立复现相同成品。体验游戏请使用上方 Windows 包。

## 代码导览

| 入口 | 负责内容 |
| --- | --- |
| [AlphaStoryDirector.cs](Game/Assets/MVD/Scripts/AlphaStoryDirector.cs) | 剧情阶段、对话与进入阶段时触发的事件 |
| [AlphaMainlineFlow.cs](Game/Assets/MVD/Scripts/AlphaMainlineFlow.cs) | 主线进度、场景机关和结局 |
| [Puzzles](Game/Assets/MVD/Scripts/Puzzles) · [PianoBassChallenge.cs](Game/Assets/MVD/Scripts/PianoBassChallenge.cs) | 机关谜题和钢琴演奏 |
| [AlphaProgressFile.cs](Game/Assets/MVD/Scripts/AlphaProgressFile.cs) | 剧情存档、校验和备份 |
| [Editor](Game/Assets/MVD/Editor) · [Tests](Game/Assets/MVD/Tests) | 场景制作工具、构建入口与自动化测试 |

### Windows 构建

安装对应版本的 Windows Build Support，补齐所需资源引用，关闭打开该工程的 Unity 编辑器。在仓库根目录用 PowerShell 执行以下命令，将 Unity 路径改为本机安装位置。

```powershell
.\Tools\Unity\BuildWindowsPlayer.ps1 -UnityPath "C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe"
```

输出位于 `Game/Builds/Windows/`。构建器依次打入 Title 和 Town，使用 DirectX 11，构建结束后恢复编辑器图形设置。

## 作者与使用范围

《计算机游戏设计》课程第 9 组作品。团队公开源码用于课程展示与学习查阅，暂未授予开源许可。代码、美术、剧情和音乐的权利由相应权利人保留。第三方内容适用各自许可。

[角色与服饰](Game/Documentation/Characters/AssetLicenses.md) · [动作来源](Game/Documentation/Characters/MocapSources.md) · [钢琴录音](Game/Documentation/Audio-Attribution.md) · [思源宋体](Game/Documentation/SourceHanSerif-LICENSE.txt) · [星图数据](Game/Documentation/ConstellationData-LICENSE.md)。其他模型、贴图和字体的署名及许可请查看资源包内对应目录的 CREDITS、LICENSE 和 OFL 文件。
