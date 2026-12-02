# Gallery 地上原型

`gallery` 是独立的可选地图。四个有顶棚的厕所空间通过一条普通风格的走廊连接。角色从走廊的四个出生点出发，使用现有第一人称控制。大厅里完成准备后选 `gallery`，再沿用冲水确认进入。也可以直接在编辑器打开场景试玩。

## 房间与尺寸

- 洛可可宫廷房入口通往方形主厅。左边的绿釉柱座洗手台盆沿高约 1.03 米，盆口有卷边、盆底有可见的黄铜排水口。均衡型站在台前能照镜，薄置物架上有五件可逐件拾取的香水和护肤品，右上方壁灯用偏下的柔和光线。沿左墙走到净宽约 1.09 米的马桶间门洞。象牙色门扇两面都有双线镀金边、花纹门芯和黄铜拉手。室内有冲水水箱和进水管，右墙纸架上的卷纸可按 E 拾取。入口正对四扇滑动屏风，屏风后是位于主厅外的浴缸壁龛，内宽和净深按浴缸外廓布置，红绒凳在壁龛前。主入口右边是换装间，布面屏风装在换装间门口，屋内摆有凳子、衣杆和工具箱。主厅中央为 4.12 × 4.12 米的酒红金纹地毯，大吊灯居于同一轴线。墙面由象牙白和灰绿墙裙、镀金卷草、花卉油画及双线描金墙板构成。
- 印象派室外公厕按[街坊参考平面](design/map1-style-samples/neighborhood-v2.png)摆放。左后是隔间，右后是并排小便池和接管。左前补给区集中放桶、工具箱、卷纸、清洁瓶和布条，右侧洗手台旁有皂液器、毛巾架和垃圾桶。地漏在小便池前，右侧高窗保留园景和自然光。室内净高 3.32 米。
- 表现主义扭曲房按[扭曲房参考平面](design/map1-style-samples/distorted-v2.png)摆放。右后是歪门、歪水箱与不规则马桶，左前是弯镜、洗手盆、弯立管和变形垃圾桶。上方蛇形铜管接阀门，中央偏左的曲线隔板可以搬走。室内净高 3.32 米。
- 波普艺术马赛克厕所采用[最终马赛克样图](design/map1-style-samples/mosaic-v3.png)。左前为木沿红砖浴缸，左墙百叶窗下有瓶罐、绿植和挂画，后面绿石洗手台上方为红边镜。开放式马桶在右后，黄铜阀门紧邻洗手台右下方的进水管。室内净高 3.32 米。

宫廷房主厅平面外尺寸为 8.00 × 8.00 米，净高 4.25 米。马赛克房的外尺寸为 6.40 × 5.75 米，印象派和表现主义房间为 10.32 × 7.70 米。普通走廊宽 3.00 米，净高 3.12 米。主入口宽 2.20 米，净高 2.64 米。玩家碰撞体站立高 1.80 米，门与天花板按实际通路检查。自动化预览在 `Artifacts/GalleryPreview/` 保存布局图和玩家视角，包括宫廷房屏风开合及盥洗区近景。

## 高处取物

印象派公厕和马赛克厕所各有一个约 2.10 米高的卷纸拾取点、一只 0.42 米高的可搬凳子。试玩触及高度为高伸 2.24 米、均衡 2.00 米、矮快 1.78 米。指定道具才使用这个判定。矮快型按 E 搬凳、靠近架子按 F 放下，再用 Space 跳上凳子后按 E 取纸。单独跳起不能绕过限制。联机中，主机或专用服务器校验取放，其他端读取共享物品状态。

## 道具与设施

- 卷纸按 E 拾取，持有时 F 擦拭、R 丢放。拖把可从市井房的支架拿走或放回工具箱，F 长按清理。水桶在有供水、排水正常的洗手台按 E 接水或倒回去，满桶按 F 朝地面倒水，空桶按 F 摆放。
- 扳手、疏通器在街坊补给架旁分别取用，沿用现有维修动作。扳手对有损坏状态的水龙头和冲水件生效，疏通器对已堵塞的马桶支路生效。扭曲房和马赛克房先用 E 关阀，再疏通，最后用 E 恢复供水。各房支路单独结算。
- 布条、宫廷洗手台上的香水和护肤品、马赛克地垫及扭曲隔板可按 E 拾取，能在有净空的地面或合适台面按 F 放下。携带道具占用共用的单件手持位置。
- 宫廷房的浴缸屏风和换装间门口的布面屏风都按 E 操作，两组屏面用约 0.85 秒向左右滑开或合拢。换装间的屏风拉开后可持布条按 E 固定，空手按 E 解开并收回布条。换装间工具箱可按 E 取还扳手。宫廷房、扭曲房和马赛克房的镜面使用实时反射。

## 宫廷房油画表现

- 墙面用较宽的斜向笔触铺色，木纹纵向拉长，花绸保留细密的织纹，绿釉沿盆面转折，镀金边缘保留短促亮部。不同材质使用相应的法线、粗糙度和反光。
- 中远景先读到象牙白、灰绿、酒红和金色的色块。靠近后才显出纹理浮起的边缘与小笔触。笔触贴在物件表面，纹理启用 MIP 过滤以减少远距离闪烁。
- 既有污渍在宫廷房内使用局部厚涂材质。干污是哑光堆色，浓湿污有亮边，薄水痕可透出部分地面底色。材质由房间范围决定，污物和清洁继续使用现有规则。

## 资产与再生成

- [Gallery Unity 场景](../Assets/Scenes/Gallery.unity)通过 [GalleryBuilder](../Assets/Editor/GalleryBuilder.cs) 生成。目录和构建列表通过 Unity API 登记。
- [Blender 源文件](../ArtSource/Gallery.blend)包含 45 组原创网格，分别导出为 FBX 到 [Gallery 美术目录](../Assets/Art/Gallery)。宫廷房模型包括洗手台、浴缸、屏风扇、凳子、衣架、五件台面摆件、镀金卷草浮雕、马桶间门扇与拉手、纸架和进水管。可携带道具的 Unity 预制体在 [Props](../Assets/Art/Gallery/Props) 目录。内置 imagegen 生成了花园壁板，石材、墙裙、绿釉、花绸和纹章地毯使用程序绘制的油画笔触贴图。[花园壁板贴图](../Assets/Art/Gallery/Textures/Rococo%20Garden%20Boiserie.png)

<details>
<summary>洛可可花园壁板生成提示词</summary>

```text
Use case: stylized-concept. Asset type: an upright, full-bleed wall-panel albedo texture for an original Rococo palace level in Unity, flat orthographic elevation, portrait 4:5 composition. The attached historic salon painting is a style reference for its carved gilt rocaille, warm cream moldings, muted sage panels and tonal oil-painted floral decoration. Draw a single eighteenth-century French boiserie panel, in pale celadon, warm ivory, antique gold and a few muted dusty pink flower accents. A semitransparent atmospheric pastoral garden vignette with climbing flowers, cypress, a low carved urn and pale sky in the center, entirely hand-painted oil texture with visible fine brushwork. Elaborate shell crown and acanthus flourishes, fine S and C scrolls, clusters of small roses, white-and-gold double mouldings, gilded details distributed over top, bottom and sides; asymmetric organic tracery inside a rectangular panel outline. All borders and ornament stay in frame, with two percent clearance. Color and detail should still read at a distance. Soft painted appearance, low contrast central foliage, precise but aged decorative scrollwork. Straight flat frontal texture from edge to edge, diffuse even base color, no baked spot lighting or glossy modern glare. No perspective angles, real frame shadow, interiors or furniture, people, watermarks, lettering, or external reference reproduction.
```
</details>
- Windows 重新生成时，先保存并关掉同工程的 Unity GUI。运行 Blender 脚本后使用 Unity 生成命令。Unity 版本是 6000.3.26f1。Blender 首次生成使用 4.5.0。

```powershell
& $GalleryBlender --background --factory-startup --python-exit-code 20 --python scripts/blender/gallery_art.py -- (Get-Location).Path
python scripts/unity.py gallery-palace
```

用 `gallery-palace` 更新宫廷房，整图再生成使用 `gallery`。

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

## 宫廷房布局修订 Semantic Diff

- `Semantic-Diff: changed`
- Added: none
- Changed: `NatureCalls/Content/Map/Gallery`、`NatureCalls/Gameplay/Facility/Curtain`
- Removed: none
- Reason: 按用户指定的方形主厅重排宫廷房，调整换装间门口屏风、洗手台与镜面，增加屏风左右平移动画与洛可可花卉墙饰。
- Human Approval: 2026-12-02 本会话的宫廷房布局要求与柱座洗手台参考图，见 [Glossary 批准记录](../GLOSSARY.md)。

## 宫廷房盥洗区与马桶间 Semantic Diff

- `Semantic-Diff: changed`
- Added: none
- Changed: `NatureCalls/Content/Map/Gallery`
- Removed: none
- Reason: 宫廷房内的马桶间增加可按既有规则拾取的卷纸补给点。盆体和门饰、油画材质、灯光属于场景表现。
- Human Approval: 2026-12-02 本会话的宫廷房截图和马桶间修订要求，见 [Glossary 批准记录](../GLOSSARY.md)。
