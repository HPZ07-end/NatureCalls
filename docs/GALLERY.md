# Gallery 地上原型

`gallery` 是独立的可选地图。四个有顶棚的厕所空间通过一条普通风格的走廊连接。角色从走廊的四个出生点出发，使用现有第一人称控制。大厅里完成准备后选 `gallery`，再沿用冲水确认进入。也可以直接在编辑器打开场景试玩。

## 房间与尺寸

- 洛可可宫廷房按[宫廷参考平面](design/map1-style-samples/palace-v2.png)摆放。带链条和水晶垂饰的吊灯悬于中央，后墙两间白瓷隔间外有金杆红帷幕。左侧是洗手台、金框镜、壁灯、毛巾架与地垫，右侧是花饰屏风与金饰台。室内净高 4.25 米。
- 印象派室外公厕按[街坊参考平面](design/map1-style-samples/neighborhood-v2.png)摆放。左后是隔间，右后是并排小便池和接管。左前补给区集中放桶、工具箱、卷纸、清洁瓶和布条，右侧洗手台旁有皂液器、毛巾架和垃圾桶。地漏在小便池前，右侧高窗保留园景和自然光。室内净高 3.32 米。
- 表现主义扭曲房按[扭曲房参考平面](design/map1-style-samples/distorted-v2.png)摆放。右后是歪门、歪水箱与不规则马桶，左前是弯镜、洗手盆、弯立管和变形垃圾桶。上方蛇形铜管接阀门，中央偏左的曲线隔板可以搬走。室内净高 3.32 米。
- 波普艺术马赛克厕所采用[最终马赛克样图](design/map1-style-samples/mosaic-v3.png)。左前为木沿红砖浴缸，左墙百叶窗下有瓶罐、绿植和挂画，后面绿石洗手台上方为红边镜。开放式马桶在右后，黄铜阀门紧邻洗手台右下方的进水管。室内净高 3.32 米。

马赛克房平面外尺寸为 6.40 × 5.75 米，其余三房为 10.32 × 7.70 米。普通走廊宽 3.00 米，净高 3.12 米。房门入口宽 2.20 米，净高 2.64 米。玩家碰撞体站立高 1.80 米，门与天花板按实际通路检查。自动化预览在 `Artifacts/GalleryPreview/` 保存各房玩家视角及去除顶棚的布局图。

## 高处取物

印象派公厕和马赛克厕所各有一个约 2.10 米高的卷纸拾取点、一只 0.42 米高的可搬凳子。试玩触及高度为高伸 2.24 米、均衡 2.00 米、矮快 1.78 米。指定道具才使用这个判定。矮快型按 E 搬凳、靠近架子按 F 放下，再用 Space 跳上凳子后按 E 取纸。单独跳起不能绕过限制。联机中，主机或专用服务器校验取放，其他端读取共享物品状态。

## 道具与设施

- 卷纸按 E 拾取，持有时 F 擦拭、R 丢放。拖把可从市井房的支架拿走或放回工具箱，F 长按清理。水桶在有供水、排水正常的洗手台按 E 接水或倒回去，满桶按 F 朝地面倒水，空桶按 F 摆放。
- 扳手、疏通器在街坊补给架旁分别取用，沿用现有维修动作。扳手对有损坏状态的水龙头和冲水件生效，疏通器对已堵塞的马桶支路生效。扭曲房和马赛克房先用 E 关阀，再疏通，最后用 E 恢复供水。各房支路单独结算。
- 布条、宫廷屏风、金饰、两块地垫及扭曲隔板各自可拾取，能在有净空的地面或合适台面按 F 按面向放下。携带每种物品都占用共用的单件手持位置。
- 宫廷帷幕空手按 E 开合，保持中央通路。帷幕打开时持布条对挂点按 E 固定，挂点上有布条时空手按 E 解开并收回。宫廷房、扭曲房和马赛克房的镜面使用现有实时反射组件。

## 资产与再生成

- [Gallery Unity 场景](../Assets/Scenes/Gallery.unity)通过 [GalleryBuilder](../Assets/Editor/GalleryBuilder.cs) 生成。目录和构建列表通过 Unity API 登记。
- [Blender 源文件](../ArtSource/Gallery.blend)包含 29 组原创网格，分别导出为 FBX 到 [Gallery 美术目录](../Assets/Art/Gallery)。屏风、金饰、地垫、隔板、水桶、布条和维修工具的 Unity 预制体在 [Props](../Assets/Art/Gallery/Props) 目录。基础设施和玩家动作复用现有组件。
- Windows 重新生成时，先保存并关掉同工程的 Unity GUI。运行 Blender 脚本后使用 Unity 生成命令。Unity 版本是 6000.3.26f1。Blender 首次生成使用 4.5.0。

```powershell
& $GalleryBlender --background --factory-startup --python-exit-code 20 --python scripts/blender/gallery_art.py -- (Get-Location).Path
python scripts/unity.py gallery
```

地上道具的动作可独立测试。[Map1 画内世界玩法提案](design/map1-painted-world.md)继续记录地下检修、持续劳损、扶持交班、监视和定稿。Gallery 的布局以本页各房最终样图为依据。

## 首版 Semantic Diff

- `Semantic-Diff: changed`
- Added: `NatureCalls/Content/Map/Gallery`
- Changed: `NatureCalls/Content/Map/MapSelection`、`NatureCalls/Gameplay/Player/CharacterProfile`
- Removed: none
- Reason: 增加经批准的 Gallery 地上原型与选图入口，并让指定高处物品依据角色触及高度拾取。
- Human Approval: 2026-12-02 本会话的 Gallery 实施请求，见 [Glossary 批准记录](../GLOSSARY.md)。

## 房间和道具修订 Semantic Diff

- `Semantic-Diff: changed`
- Added: `NatureCalls/Gameplay/Facility/Bucket`、`NatureCalls/Gameplay/Facility/Curtain`、`NatureCalls/Gameplay/Facility/ClothStrip`
- Changed: `NatureCalls/Content/Map/Gallery`
- Removed: none
- Reason: 在既有 Gallery 加入会话批准的道具使用、摆放和供水隔离。
- Human Approval: 2026-12-02 本会话要求按原样图调整布局并实现文档中的道具交互，见 [Glossary 批准记录](../GLOSSARY.md)。
