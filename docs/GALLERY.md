# Gallery 地上原型

`gallery` 是独立的可选地图。四个有顶棚的厕所空间通过一条普通风格的走廊连接。角色从走廊的四个出生点出发，使用现有第一人称控制。大厅里完成准备后选 `gallery`，再沿用冲水确认进入。也可以直接在编辑器打开场景试玩。

## 房间与尺寸

- 洛可可宫廷房有两间木隔间，中央是带链条、八个灯头和水晶垂饰的吊灯。红帷幕、金边和花饰都以中央干路为基准摆放。室内净高 4.25 米。
- 印象派室外公厕是有顶棚的公园厕所。侧窗朝向花箱和园景，内部有一个隔间、两个小便池、洗手台和补给处。室内净高 3.32 米。
- 表现主义扭曲房用橙红与蓝紫的波纹、斜门扇、弯管、异形镜框和斜隔板表现变形。保留从入口到隔间的路线。室内净高 3.32 米。
- 波普艺术马赛克厕所以蓝绿小方砖和红色边线为主。木沿浴缸、红框镜、百叶窗、彩灯和洗手台下侧的一只阀门来自用户认可的样图。阀门是静态场景道具。室内净高 3.32 米。

四间房的平面外尺寸各为 10.32 × 7.70 米。普通走廊宽 3.00 米，净高 3.12 米。连接房间的入口宽 2.20 米、净高 2.64 米。玩家碰撞体站立高 1.80 米，门与天花板按碰撞体和实际通路检查。

## 高处取物

印象派公厕和马赛克厕所各有一个约 2.10 米高的卷纸拾取点、一只 0.42 米高的可搬凳子。试玩触及高度为高伸 2.24 米、均衡 2.00 米、矮快 1.78 米。指定道具才使用这个判定。矮快型按 E 搬凳、靠近架子按 F 放下，再用 Space 跳上凳子后按 E 取纸。单独跳起不能绕过限制。联机中，主机或专用服务器校验取放，其他端读取共享物品状态。

## 资产与再生成

- [Gallery Unity 场景](../Assets/Scenes/Gallery.unity)通过 [GalleryBuilder](../Assets/Editor/GalleryBuilder.cs) 生成。目录和构建列表通过 Unity API 登记。
- [Blender 源文件](../ArtSource/Gallery.blend)包含 12 组原创网格，分别导出为 FBX 到 [Gallery 美术目录](../Assets/Art/Gallery)。Unity 使用原项目的马桶、洗手台、小便池、拖把与卷纸模型。旧的 [Map1 玩法说明](design/map1-painted-world.md)仍是扩展玩法讨论稿，Gallery 比例按本场景为准。
- Windows 重新生成时，先保存并关掉同工程的 Unity GUI。运行 Blender 脚本后使用 Unity 生成命令。Unity 版本是 6000.3.26f1。Blender 首次生成使用 4.5.0。

```powershell
& $GalleryBlender --background --factory-startup --python-exit-code 20 --python scripts/blender/gallery_art.py -- (Get-Location).Path
python scripts/unity.py gallery
```

首版范围是地上静态场景、既有基础设施、可搬凳与选图。地下管路、故障演变、监视与定稿仍见设计提案。

## Semantic Diff

- `Semantic-Diff: changed`
- Added: `NatureCalls/Content/Map/Gallery`
- Changed: `NatureCalls/Content/Map/MapSelection`、`NatureCalls/Gameplay/Player/CharacterProfile`
- Removed: none
- Reason: 增加经批准的 Gallery 地上原型与选图入口，并让指定高处物品依据角色触及高度拾取。
- Human Approval: 2026-12-02 本会话的 Gallery 实施请求，见 [Glossary 批准记录](../GLOSSARY.md)。
