# 镜前换色和地图服装

在开头换装准备房靠近任一面镜子，空手对准镜面。按住鼠标左键或右键向上拖，短距离抬到领口，继续上拖到头部。接触后松开，预览下一种颜色。快速上拖会先完成伸手动作。每次松开最多切换一次。也可以按 E 打开原有面板，直接选择体型和色块。确认后沿用原有外观保存和房间同步，取消恢复原来已确认的选择。

| 场景 | 表现 |
| --- | --- |
| Palace | 三角帽、翻领、肩章、双排扣和开襟长外套 |
| Prison | 条纹帽、条纹制服、腰带和动态编号 |
| SpaceMapV2Prototype | 颈环、护肩、胸前面板、背包和气瓶 |

每个体型的 MapOutfit 持有四套蒙皮网格，准备房和普通场景默认使用常服。三种主题服装共用对应体型的原骨架、动画路径和材质槽 1 的选色逻辑。玩家主色来自 OutfitCatalog，沿用 LocalProfile、LobbyRoom 和 AvatarAppearance。太空走现有单人试玩场景。玩法场景的反射镜没有换色入口。

### 重新导入

用 Blender 4.5 在后台执行 `scripts/blender/clay_outfits.py`，在 `--` 之后传入含 `NatureCalls-Clay-{Daily,Palace,Prison,Space}.blend` 的源文件目录。脚本将每套分件按原绑定骨骼转到骨架空间，生成十二个中间文件。把环境变量 `CLAY_INPUT` 指向该目录，在 Unity 中执行 `NatureCalls.Editor.ClayImport.Import`。导入器核对骨骼位置并复用原绑定矩阵，更新 `Assets/Art/Models/Characters/Clay` 中的网格和材质以及三个视觉预制体。中间文件留在工程外。

### 色彩与截图检查

Blender 的 `material.diffuse_color` 是线性 RGB。导出时保留原值，`ClayImport` 在写入 `Pigments.asset` 前用 `Color.gamma` 编码一次，并将贴图标为 sRGB。固定色使用材质槽 0，服装槽 1 直接使用目录颜色，透明面罩使用槽 2。不要对目录、房间身份色或 HUD 再做一次转换。未启用 Clothing 的场景保留原网格上的裤腿与配色。

运行 PlayMode 的 `MapOutfitTests`，再用 Windows 客户端参数 `-map-shot Assets/Scenes/Palace.unity -map-shot-out D:/shots/Palace.png -map-shot-outfits` 生成同机位正面图。输出目录需已存在。依次替换场景和输出文件名为 DressingRoom、Palace、Prison、SpaceMapV2Prototype，与 `Artifacts/OutfitPreview` 同名图比较。每个场景有三种体型和四种颜色。该相机只拍角色，不含 HUD。

## 验证记录

Windows Unity 6000.3.26f1。PlayMode 30/30、EditMode 12/12 通过。PlayMode 使用虚拟鼠标在两面准备房镜子测试三种体型、左右手、快慢拖动、取消和确认。地图测试遍历三种体型和四种色值，检查衣服和存在的第一人称手臂材质，另覆盖单进程 Host 载入与镜面反射。截图写到 Artifacts/OutfitPreview 和本次 PlayMode 结果目录。

结果目录为 Artifacts/20261214T181604Z-084a8a-test-playmode 和 Artifacts/20261214T181732Z-d08d9f-test-editmode。测试工作区同时保留本地 Palace 美术修改，本次 PR 只提交换装部分。未执行 macOS、双设备联机、独立构建和真人手势验收。
