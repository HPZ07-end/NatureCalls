# Palace 宫殿

当前版本见 [Buckingham Palace](Buckingham.md)。下方为旧版施工记录，三梯、房间数量和选图显示名已经更新。

Palace 以用户提供的洛可可宫殿平面图为布局参考，家具比例、墙板与地面纹样参考用户提供的四张道具图鉴及三张纹样图。地图和规则定义见 [Glossary](../GLOSSARY.md)。

## 打开与生成

打开 `Assets/Scenes/Palace.unity` 后直接 Play，使用现有角色与第一人称控制自由走查。大厅选图中新增 `Palace`，加入随机选图范围，复用离线/联机的选图、冲水确认、吸入转场、HUD 与返回准备房流程。直接在编辑器 Play 仍用于无对局的自由走查。已有 `Gallery.unity` 及其宫廷房保留。

重建入口为 Unity 菜单 `NatureCalls/Build Palace`。也可以先保存并关闭该工程的 Unity GUI，再运行 `python scripts/unity.py palace`。命令用 Unity API 保存场景，创建或更新共享材质及 Prefab，并更新 MapCatalog 和构建列表。预览写入 `Artifacts/PalacePreview/`，其中 layout 临时隐藏顶棚和门楣以展示分区。

## 模块与素材

- Blender 源文件位于 [ArtSource/Palace.blend](../ArtSource/Palace.blend)，33 组按名称分集合。使用 `blender -b --python scripts/blender/palace_art.py -- <项目根目录>` 重建 [FBX 模块](../Assets/Art/Palace/Models)，并保留这些资源的 Unity meta。
- 建筑套件含墙段、地板、护墙板、门扇、双面门框、带帘窗和壁柱。门洞保持可走，部分服务门以靠墙打开的状态布置，主入口以闭合双扇作为背景。窗户为带蓝色磨砂玻璃材质的静态装饰窗。
- 家具套件含缎面沙发、扶手椅、餐椅、长凳、茶几、餐桌、书桌、工作台、床、矮柜、衣柜、书柜和储物架。配套资产包括壁炉、花瓶、灯具、桶箱、浴缸、马桶、柱座洗手池、墙挂水箱与镜框。卫浴模型随场景摆放，作为本轮美术和碰撞验收对象。
- [纹样目录](../Assets/Art/Palace/Textures) 中的地毯、花饰墙纸、楣饰、挂画和入口徽章由用户提供的参考图取样，已裁去图题与说明。棋盘大理石、蓝白瓷砖、服务区石砖和木地板用确定性脚本制作重复纹理。需要重新取样时，安装 Pillow 并运行 `python scripts/blender/palace_textures.py <参考图所在目录>`。
- [Unity Prefab](../Assets/Art/Palace/Prefabs) 引用 FBX 和共享的 URP 材质。家具、卫浴和大件陈设采用简化 BoxCollider，地毯、纹样、壁灯和挂画不阻挡通行。楼梯、地板、墙体和天花板沿用分开的结构碰撞。吊灯使用暖色点光与软阴影，壁灯补光，小房间降低主灯强度。

## 空间划分

坐标为 Unity 米制，+Z 为参考图北向，入口大厅地面标高 0，其余房间与走廊的地面标高 +1.80 米。整体包围范围 42 × 32 米（南侧收窄为 22 米宽入口大厅），墙厚 0.24 米。边界坐标表示墙体中心线，房间内实际净尺寸扣除相邻墙体厚度。

- 入口大厅：22 × 6 米；中央会客厅：16 × 12 米，二者净高 5.4 米。
- 西侧书房、东侧餐厅：各 7 × 12 米，净高 4.6 米。
- 北侧寝宫：11 × 10 米、净高 4.6 米；更衣室和浴室各 6 × 10 米；厕所 3 × 10 米，后三者净高 4.2 米。
- 东北储藏间和厨房：各 7 × 5 米，净高 4.2 米。
- 东西画廊及两侧服务走廊：宽 3 米；北侧服务走廊：宽 4 米；净高均为 4.2 米。
- 入口大厅三段楼梯：中央宽 3.60 米，左右各宽 2.20 米，均为 12 级，每级高 0.15 米、深 0.30 米，总升高 1.80 米、水平进深 3.60 米。楼梯位于 Z=2.00–5.60 米，顶端有 0.52 米长的落脚平台并与高层地板相接，两侧设灰盒扶手。
- 中央楼梯直通会客厅；左右楼梯分别接西、东画廊前部的平台（Z=6–9 米），平台在 Z=8 米设通往书房、餐厅的门洞。三段楼梯均可上下通行。入口门洞的下部基础延伸到高层标高，避免留下可钻的悬空底缝；高层天花板随地板一起抬升，保持原净高。
- 28 个真实无门槛门洞：普通房间宽 1.6–2.0 米，厕所宽 1.4 米，画廊入口宽 2.2–2.4 米，中央大厅主入口宽 3.6 米。净高统一 2.8 米。门框安装在门洞两侧，交互留在既有游戏系统范围。

Player 预制体实际序列化站立碰撞体高 2.05 米（Movement 代码默认值为 1.80 米）、第一人称眼高 1.65 米；净空检查另用顶端 2.17–2.27 米、半径 0.32 米的胶囊留余量。没有修改角色属性、移动和摄像机规则。三款角色模型实测渲染高度为 Swift 1.515 米、Balanced 1.715 米、Tall 1.959 米。区域名仅在俯视预览显示，门洞名称和宽度写在层级节点中。

## 路线

观众巡逻的空间规划为入口大厅 → 中央楼梯 → 中央会客厅 → 东平台 → 餐厅 → 东侧服务走廊 → 北侧服务走廊 → 西侧服务走廊 → 书房 → 西平台 → 左侧楼梯 → 入口大厅，首尾闭合。

服务路线的空间规划为西服务走廊 → 北服务走廊 → 东服务走廊 → 厨房 → 储藏间 → 东画廊 → 北服务走廊 → 厕所。厕所另有面向会客厅的南门、与浴室的连通门，便于后续调整暴露与绕行距离。

Palace 资产中已移除线路和路线节点。保留上述文字与测试坐标供通行回归，观众行为仍在设计范围。

## 选图与楼梯验证记录

- 选图：`LobbyLoadsPalaceWithFirstPersonAndOutfit`、`HostLoadsPalaceThroughMapSelection` 分别检查离线和单进程 LAN Host 选图、加载、外观、唯一玩家相机、HUD 与返回。`PalaceIsClickableAfterWalkingIntoTheLocalToilet` 实际走入大厅隔间，检查九个选项（八图及随机项）均处于水面并可射线点击，点击 Palace 后经实体冲水确认进入。保留 Gallery 点击回归。
- 楼梯与楼层：`PalaceThreeStairsConnectLowerFoyerToSalonLibraryAndDining` 调用现有 Movement.Move，逐一走上、走下三段楼梯，经过平台门洞进入对应房间，并核对地面高度；原巡逻路线测试增加高度断言。
- Windows / Unity 6000.3.26f1：最终场景生成与 Validate 通过（`Artifacts/20261202T104901Z-c6cb95-palace/`）；PlayMode 专项 6/6 通过（`Artifacts/20261202T104948Z-b9d2e0-test-playmode/`），ProjectTests EditMode 6/6 通过（`Artifacts/20261202T105117Z-09a790-test-editmode/`），均检查非空 XML、通过项和进程退出码。
- 初次生成因旧巡逻段仍从原餐厅门位穿墙而失败（`Artifacts/20261202T104807Z-d04dea-palace/`）；改为经过东平台新门洞后重新生成和测试全部通过。
- 当前没有重新打包或部署服务器，未做双设备联机与真人键鼠验收；Python 脚本本轮未改动，未重跑其单测。全仓库检查上轮已知 `work/pr50-merge/` 目录误报仍保留，本轮未重跑全仓库检查。

## 灰盒验证记录

采用现有 `Playground`、`Movement`、`CameraController` 名称；新增 `Editor/PalaceBuilder` 仅为静态场景生成工具，没有移除或替代既有运行时职责。场景生成自检覆盖全部区域地板与天花板、门洞胶囊净空、两条路线逐段胶囊扫描。`PalaceTests.PalaceHasCoveredZonesAndThePlayerCanWalkBothRoutes` 通过实际玩家 CharacterController 走完两条路线，并检查出生点、15 个天花板和外墙阻挡。

Windows / Unity 6000.3.26f1：场景生成、全部空间自检、标准 Validate 通过；最终场景 PlayMode 专项 1/1 通过（`Artifacts/20261202T103647Z-35662b-test-playmode/`，检查非空 XML 与退出码 0）。Python 单测 48/48 通过。全仓库 `scripts/check.py --require-generated` 失败：已有的未跟踪嵌套仓库目录 `work/pr50-merge/` 被检查器当作文件报告 `Tracked file missing from disk`；本任务未修改该目录或检查器。未做物品、贴图、装饰、可交互门扇或观众 AI，也未进行跨设备联机验收。

## 美术版验证

Blender 4.5.0 重开 `Palace.blend`，核对 33 个集合的 103 个网格对象与 33 个 FBX 逐项对应。Unity 6000.3.26f1 在 Windows 上生成场景、Prefab、材质和预览，保留 Palace 场景 GUID。Unity 生成和 Validate 通过（`Artifacts/20261202T115336Z-6aa7f9-palace/`）。PlayMode 5/5 通过（`Artifacts/20261202T115357Z-6e7d8a-test-playmode/`），覆盖三段楼梯、家具摆放后的两条通行路径、路线节点和 LineRenderer 缺失、离线点击及单进程 LAN Host 选图。ProjectTests EditMode 6/6 通过（`Artifacts/20261202T115426Z-c56d52-test-editmode/`），覆盖项目场景和 Prefab 引用。已检查两个非空 XML 和 Unity 退出码。首轮 PlayMode 因入口长凳阻挡旧规划路径失败，长凳靠墙收进后通过。未进行新构建、真人试玩和跨设备联机。全仓库检查仍只报告既有嵌套仓库目录 `work/pr50-merge/` 被当作文件。

## 本轮 Semantic Diff

Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Content/Map/Palace

Removed:
- none

Reason:
- 完成 Palace 洛可可美术施工，移除玩家可见的路线标记，保留原空间路线规划。标准运行时名称和选图流程保持既有定义。

Human Approval:
- 2026-12-02 本会话用户「接着完成地图加入美工的搭建，注意去掉路线标记」及所列 Blender/Unity 范围。

## 前两轮 Semantic Diff

Semantic-Diff: changed

Added:
- NatureCalls/Content/Map/Palace

Changed:
- NatureCalls/Content/Map/MapSelection

Removed:
- none

Reason:
- 用户授权新增 Palace 宫殿灰盒、空间与巡逻动线规划，并在后续同一会话明确要求接入选图，以及大厅低层、中央与左右楼梯通往高层房间的布局；不改变 Gallery 既有布局和规则。

Human Approval:
- 2026-12-02 本会话用户「现在我要实现gallery玩法下的宫殿风」请求，明确要求新建 Palace、先完成空间划分并延后物品和装饰；随后要求「将该场景接入选图」及中央、左右楼梯与不同楼层的连接。

此声明只覆盖本任务新增的 Palace；工作区已有 Gallery、Curtain 等语义修改应保留其原审批与独立记录。
## 2026-12-03 Palace 门 E 交互修复

任务起点 `69360528f223d298de1c71c94143d41df2738890`，公共 `origin/dev` 为 `27ff40dfd8b5591e3b56886e74264cf883e64497`。修复分支 `fix/palace-door-interaction` 基于尚未集成的 Palace/Gallery 美术分支，保留其内容和已有未跟踪 `work/`。

静态 Door 模型原先没有交互组件和门扇碰撞。现将原有门扇接入 `Facility/Door`、`InteractionRegistry` 与 `ISharedState`/`IInteractableProvider`；在线请求复用 `DoorSync.RequestInteract` 和服务器校验，不另建同步通道。`StallDoor` 保留隔间锁门职责，没有移除既有名称。房间门放回对应门洞、绕铰链转动；关闭时阻挡，打开后碰撞改为 trigger，仍可瞄准关门且不占用窄走廊。入口背景双扇门可各自开关，地图外墙边界保留。呕吐期间按既有允许开关门的规则接入。

场景及接线由 Unity API 生成，保留场景与已有资源 GUID。生成器重建产生较大的场景序列化差异；没有改动 Blender、模型、纹理或第三方资产。

Windows x86_64 / Unity 6000.3.26f1：

- Palace 生成及 Validate 通过：`Artifacts/20261202T165455Z-1d9c22-palace/`。
- PlayMode 6/6 通过：`Artifacts/20261202T165542Z-f47acb-test-playmode/`。覆盖所有可见门两侧准星选择、反复开关、超距拒绝、共享快照还原，原路线及三梯通行、离线和单进程 LAN Host 选图。
- ProjectTests EditMode 6/6 通过：`Artifacts/20261202T165635Z-8af3dc-test-editmode/`。两份 XML 均非空，Unity 进程退出码均为 0。
- 中间失败已保留：首次生成因门初始姿态挡住门洞；第二次因新增测试误用静态眼高常量而编译失败；首轮 PlayMode 5/6，打开的实体门扇阻挡服务走廊。以上均已修正并重跑通过。
- Python 脚本单测 48/48 通过；全仓库检查仅因任务前已有的未跟踪嵌套仓库 `work/pr50-merge/` 被当成缺失文件而失败，未修改该目录或检查器。`git diff --check` 通过。
- 未执行打包、部署、真人键鼠、双设备 LAN/Relay。单进程 Host 进图和共享快照断言不能代替真实两客户端的门同步验收。

Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Content/Map/Palace

Removed:
- none

Reason:
- 将 Palace 原静态门接入用户要求的 E 开关交互，沿用既有输入及设施共享状态契约。

Human Approval:
- 2026-12-03 本会话用户「在palace中修复门固定无法按E打开和关闭的问题，修复完传github」。


## 2026-12-03 通用维修点

新增水龙头可复用 Prefab、马桶三独立点、吊灯和壁炉配置接线。用户完整 I/D/S 分类见 Glossary；本轮实现范围、迁移边界、实际测试和 Semantic Diff 见 [维修实现](REPAIR.md)。增量入口为 `py -3 scripts/unity.py palace-repairs`。


## 2026-12-03 道具动作

现有可交互模型接入坐躺、搬放、柜门/窗帘/灯具/龙头开关、如厕冲水及镜中持物。控制和占用状态、三体型截图、服务器请求回归及 Semantic Diff 见 [道具动作](PROP_ACTIONS.md)。
