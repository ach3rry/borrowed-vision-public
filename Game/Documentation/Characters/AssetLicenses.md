# 正式人物资产来源

四名人物沿用 MakeHuman 的 HM08 拓扑、形态目标、默认基础配件和兼容 Mixamo 命名的骨架。基础资产按 [MakeHuman 系统资产包](https://static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html) 的 CC0 条款使用。MPFB 仅用于制作，授权见 [MakeHuman 许可说明](https://www.makehumancommunity.org/about/license.html)。

| 使用位置 | 原资产与作者 | 许可和修改 |
|---|---|---|
| 安东尼针织衫 | [Mindfront · Knitted Sweater 01](https://static.makehumancommunity.org/assets/assetpacks/shirts02.html) | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)。适配少年体型，调整底色，保留原始法线。 |
| 伊万衬衫和马甲 | [Elvaerwyn · Male Shirt Untucked](https://static.makehumancommunity.org/assets/assetpacks/shirts02.html) | 原件标注 CC BY。衬衫适配伊万体型并调整颜色，马甲从同一服装裁片派生。 |
| 安东尼、伊万布裤 | [Mindfront · Male Trousers 1、Elvaerwyn · Male Trouser](https://static.makehumancommunity.org/assets/assetpacks/pants02.html) | CC BY。分别适配人物身形，保留两个独立版型。 |
| 伊万胡须 | [Elvaerwyn · Scruffy Beard 1](https://static.makehumancommunity.org/assets/assetpacks/bodyparts06.html) | CC BY。灰白着色，沿用 HM08 附件表情和蒙皮映射。 |
| 主教胡须 | [grinsegold · Beard Sigmund](https://static.makehumancommunity.org/assets/assetpacks/bodyparts05.html) | CC0。灰白着色，保留原始法线。 |
| 主教、摆渡人长袍与摆渡人兜帽 | [Donitz · Monk Robe / Monk Robe Hood](https://static.makehumancommunity.org/assets/assetpacks/suits02.html) | CC0。主教拆分披肩材质，摆渡人加深帽檐并重配颜色。 |
| 安东尼、主教皮肤色图 | [MargaretToigo · Light Skin Male Freckles、OnlyTheGhosts · Old Eurasian Male](https://static.makehumancommunity.org/assets/assetpacks/skins02.html) | CC0。两者原生兼容 HM08 UV。 |
| 摆渡人皮靴 | [punkduck · Medieval Boots](https://static.makehumancommunity.org/assets/assetpacks/shoes03.html) | CC BY 4.0。改为低光泽皮革并适配摆渡人脚型。 |
| 衬衫、布裤、鞋靴微表面 | [Poly Haven · Rough Linen](https://polyhaven.com/a/rough_linen)、[Fabric Leather 01](https://polyhaven.com/a/fabric_leather_01) | CC0。使用原生 4K OpenGL 法线，按各自织纹或皮纹设置平铺及强度。 |
| 主教头饰、白领 | 项目自制 | 骨骼绑定随人物源文件保留。 |
| 皮肤微观法线 | [britdawgmasterfunk · Human Materials 1](https://sketchfab.com/3d-models/human-materials-1-cc0-be48a7526b304914b7c9f45c289b2ecf) | CC0。取原包 `textures/human_skin_pores_1_2k_norm.png` 到素材根目录 `surface/textures/`，按人设置细节强度。 |
| 主教披肩扣 | 项目自制，轮廓和八个扣孔见 `Tools/Blender/Characters/cope_clasp.forma` | 建模工具 [Forma 3D 0.4.6](https://www.npmjs.com/package/forma-3d/v/0.4.6) 采用 GPL-3.0-or-later。Unity 只使用自制网格和材质，未打包工具或第三方模型。 |

在仓库根目录执行以下命令生成以毫米为单位的肩扣。Blender 通过 OBJ 导入器读取顶点和面，换算为米并绑定胸椎。编辑现有 `.blend` 或使用 Unity Prefab 无需运行 Forma。

```powershell
npx --yes forma-3d@0.4.6 eval --strict --out Game/.scratch/cope_clasp.obj Tools/Blender/Characters/cope_clasp.forma
```

从 [资源选型记录](Character_Asset_Catalog.md) 中列出的包提取所选资产目录，与 MakeHuman 系统资源合并到同一个素材根目录。将 Poly Haven 的两个法线原文件放入素材根目录的 `surface/textures/`。用 `Tools/Blender/Characters/build_character.py` 分别生成 `anthony`、`ivan`、`bishop`、`ferryman`。在 Unity 执行 **Tools → Group 9 → Characters → Refresh Town NPCs** 更新正式小镇已有 Prefab。

服饰年代参考 [V&A 针织衫历史](https://www.vam.ac.uk/articles/a-history-of-sweaters) 和 [19 世纪罗马教士着装](https://www.newliturgicalmovement.org/2010/09/clerical-dress-in-city-of-rome-in-19th.html)。
