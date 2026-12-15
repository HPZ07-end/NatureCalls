# 当前开发状态

## 2026-12-15 十二套黏土角色接入

Swift、Balanced、Tall 的视觉预制体已接入常服、宫廷服、囚服和航天服。MapOutfit 持有每种体型的四套网格，PlayerAppearance 和 Uniform 使用现有 SkinnedMeshRenderer、15 骨 Generic 骨架和动画控制器。服装切换沿用玩家对象与换装间颜色，Unity 使用 URP Lit 色板与透明面罩。Blender 程序化凹凸和独立眼球控制未移植。

Windows Unity 6000.3.26f1，基线 ea85f5b。Artifacts/clay-import.log 记录 12 套网格的绑定校验。筛选 PlayMode 13/13 通过（20261215T072107Z-ddbf3d-test-playmode），EditMode 12/12 通过（20261215T072349Z-d2f1a6-test-editmode），含每套网格的 Jump、SquatHold、Crawl 采样与 BakeMesh。未做双设备联机和独立构建。Semantic-Diff: none

## 2026-12-15 换装间镜前换色与地图服装

准备房两面镜子可按住任一鼠标键向上拖动，伸手摸到领口或头后松开，预览下一种颜色。确认保存体型和颜色，取消恢复。宫廷服与太空服按当前肩宽和躯干长度定位，囚服保留体型网格、编号和接缝。沿用 LocalProfile、LobbyRoom 和 AvatarAppearance。详细验证见 [换装记录](mirror-outfits.md)。

## 2026-12-15 Buckingham Palace 弧顶和黏土表面

[高度和材质说明](Buckingham.md)。33 个区域新增带碰撞的弧顶，舞厅顶心 13.5 m。保留已有房间平面和吊灯维修点。Windows Unity 6000.3.26f1 生成和 Validate 通过，证据见 Artifacts/20261214T171146Z-1713cd-palace。首轮 Palace PlayMode 46/47，短按步幅断言失败。将该段虚拟输入测试改为项目已有的 100 Hz 模拟时钟，保留原断言和运行时步态。重新执行 Palace PlayMode 47/47、Palace|ProjectTests EditMode 22/22，结果见 Artifacts/20261214T172025Z-ff8440-test-playmode 和 Artifacts/20261214T172449Z-603e63-test-editmode。未验收独立构建、双设备及实际帧率。此次美术修订 Semantic-Diff: none。

## 2026-12-15 Buckingham Palace

[重构、操作与 Semantic Diff](Buckingham.md)。Unity 6000.3.26f1 已重建 Palace 场景，33 个区域、51 个门洞、双弧梯、四处取物展示架，选图显示 Buckingham Palace。原有供排水、检修夹层和十分钟对局保留。Windows 场景生成与 Validate 通过。PlayMode 过滤 Palace，47/47 通过，覆盖离线选图、单进程 Host、双弧梯与路线、手部扫掠、按钮回弹、花瓶衰减和移桌后茶杯下落。EditMode 过滤 Palace|ProjectTests，22/22 通过。证据目录为 Artifacts/20261214T161322Z-9ea269-palace、20261214T161358Z-1aba2a-test-playmode、20261214T161815Z-ea8a05-test-editmode。尚未进行真人、双设备、独立构建和性能验收。

## 2026-12-14 三体型低面数角色模型

Blender 4.5 美术源文件位于 [ArtSource/CharacterStudies](../ArtSource/CharacterStudies)，按 Swift、Balanced、Tall 分为三个可编辑集合，每套 3,144 个三角面。建模展示高度为 1.64、2.00 和 2.30 米。手与手臂、脚与腿分别使用连续的低面数网格，已查看肩、肘、膝和踝的正面、侧面及后侧预览。模型为静态分件，骨骼、蒙皮与 Unity 导入留待后续。生成脚本为 `scripts/blender/character_studies.py`，顺序传入源文件和预览输出目录。Semantic-Diff: none

## 2026-12-14 E 三体型对照

同机位、单位缩放渲染 Swift、Balanced、Tall 原预制体，新增 E-lineup 和三张单人图，保留 E-player。Windows Unity 6000.3.26f1 art-preview 通过，已检查正面合照，记录见 `Artifacts/20261214T115530Z-13e81d-art-preview`。仅静态样板。Semantic-Diff: none

## 2026-12-14 原人物光影样板 E

菜单 `NatureCalls/Preview Art ABCDE` 或 `python scripts/unity.py art-preview`。E 复用 Characters-Balanced 原预制体与贴图，展示三种试色、暖光和冷色阴影。已检查 `Artifacts/ArtStudy/E-player.png` 和 `E-room.png`。Windows Unity 6000.3.26f1 预览通过，记录在 `Artifacts/20261214T114717Z-d7ed92-art-preview`。独立静态预览，场景为简化模型，未验证运行时镜头、动作与实时反射。Semantic-Diff: none

## 2026-12-14 圆润清洁员样板 D

在 ABC 基础上加入独立的静态造型和俯视卫生间。菜单更新为 `NatureCalls/Preview Art ABCD`，原命令 `python scripts/unity.py art-preview` 输出八张图。Windows Unity 6000.3.26f1 渲染通过，已检查 `Artifacts/ArtStudy/D-player.png` 和 `D-room.png`，日志见 `Artifacts/20261214T113751Z-627a28-art-preview`。人物由预览几何体搭建，未绑定骨骼，未验证动作和可玩场景。Semantic-Diff: none

## 2026-12-14 人物与卫生间美术样板

基于 dev `93a1aef`。Unity 菜单 `NatureCalls/Preview Art ABC` 或关闭 GUI 后运行 `python scripts/unity.py art-preview`，在独立预览场景中渲染均衡型人物及卫生间。A 细线分色、B 保留贴图、C 粗线高饱和。六张 PNG 输出到 `Artifacts/ArtStudy/`。描边在截图阶段处理，投影使用平面投射，镜面为静态示意。未修改正式场景或玩家资源。

Windows Unity 6000.3.26f1 预览成功，已查看六图对比。记录位于 `Artifacts/20261214T104649Z-ab30f7-art-preview`。Python 单测 48/48 通过。未执行 EditMode、PlayMode、构建或联机测试。Semantic-Diff: none

## 2026-12-14 同步 #68 与 dev

`feat/prison-gameplay` 从 `ce43fe4` 同步已包含 #67 的 `origin/dev`（`250e9a2`），`origin/main` 为 `e43122a`。监狱沿用 PrisonHud 管理警戒、越狱进度和结算，VersusHud 只显示身体面板与边缘提示。太空离线练习和 Palace 保留各自的身体面板。同步本身未改动 Glossary，#68 整体仅更新 Prison 实现状态，数值仍待试玩。

Windows Unity 6000.3.26f1 完整 EditMode 108/108、专项 PlayMode 45/45 通过，结果见 `Artifacts/20261214T091749Z-55c104-test-editmode` 和 `Artifacts/20261214T091632Z-cef79d-test-playmode`。专项包含监狱 18 项、太空 24 项、Map3、Palace 和对抗 HUD 各 1 项。新增监狱 HUD 回归，确认身体面板与边缘提示存在且没有重复的身份牌、干净值和结算卡。已查看监狱开局截图。Python 48/48 通过，仓库检查排除未跟踪的旧工作树后通过。此次未运行全量 PlayMode、联机探针、构建或部署。

## #68 原分支记录

2026-12-14，`feat/prison-gameplay`，美术基线 `3af3ff3`，公共分支 `origin/dev` 为 `75a02f6`，`origin/main` 为 `e43122a`。范围为 Stage 1 与获批 M1，语义变更见 [Glossary](../GLOSSARY.md) 的 PC-1、PC-6 和 Prison。以下为同步 #67 之前的记录。

## 地图与运行时

- MapCatalog 按路径选取 MapRules。8 张目录地图、DressingRoom、Default 共 10 份配置均启用 Gait 和低头俯视。Palace 保持原衣物、完整如厕、供排水和专属对局。Map3 启用衣物、入座、自动擦拭并保留对抗与原管路。Prison 启用完整如厕、统一管网、步态难度 2 和玩家推挤。其他地图沿用简易如厕与原管路。
- PlayerInput 分发 Intent。玩家预制体上的 7 个同步组件分别处理物品、门和设施、如厕、用水、步态、清洁和越狱请求。工具箱在建立物品索引前完成初始化。Match 选择对局规则，Hud 管理显示条件。模块接入和保留的兼容代码见[架构](ARCHITECTURE.md)、[复用指南](REUSE_GUIDE.md)和[名称对照](design/module-architecture.md#名称对照)。
- Map1 双向风道、Map2 竖井与五步维修、Map3 携纸穿过接缝和入座排便有 PlayMode 回归。接缝测试使用步态位移后显式调用触发回调。本次没有改名或修改 Palace 场景与美术。基线 248 份脚本的 GUID 均保留。

- [Prison](PRISON.md) 按出生槽分配牢房与囚服编号。Match 通过 PrisonRules 启动 8 分钟合作局。点名、封锁、越狱、清洁和体型参数在 Prison.asset，数值待真人试玩。HUD 视图与只读模型分离。广播采用提示音和屏幕文字。

## 监狱验证

2026-12-14，macOS Apple Silicon，Unity 6000.3.26f1，代码 `d03b3cb`。目录均相对 `Artifacts/`，时间戳为 UTC。未推送、未部署。

| 检查 | 结果 | 运行目录 |
| --- | --- | --- |
| prison | 通过，七个坑位与两个地漏 | 20261213T213528Z-078cbc-prison |
| validate | 通过 | 20261213T214303Z-e1a0d6-validate |
| EditMode 全量 | 108 通过，含 Prison 18、Palace 16 | 20261213T214325Z-005118-test-editmode |
| PlayMode Prison | 17 通过，含场景 6、玩法 11 | 20261213T214347Z-a5de96-test-playmode |
| PlayMode 全量 | 196 通过、0 失败、1 跳过（RelayHostConnectsOverWebSockets），含 Palace 45/45、Prison 17/17 | 20261213T214701Z-2b25a1-test-playmode |
| macOS | 通过，--no-deploy | 20261213T214411Z-778e52-build-macos |
| 监狱 Host + Client | 两端均观察到警戒 70、墙 5、碎石 1，随后封锁回房通过 | 20261213T214435Z-3b5dad-multiplayer |
| 默认 Host + Client | 两端通过 | 20261213T214453Z-939d97-multiplayer |
| Linux Server | 构建与平台恢复通过，未运行二进制 | 20261213T214543Z-3813da-build-server |

`python3 scripts/check.py` 通过，Python 单测 48/48。

`PrisonPreview/gameplay-{hud,dig,roll-call,crawl}.png` 为真实场景相机和 HUD 画布输出。探针通过本机 UnityTransport 连入大厅，使用脚本移动、请求和加速点名。单人胜利由 PlayMode 的出口测试验证。未做真人 2–4 人整局、跨机或 Relay 验收。外观接缝、体型平衡和难度待真人试玩。

Semantic-Diff: changed

- Changed `NatureCalls/Content/Map/Prison`，按 2026-12-14 用户「监狱玩法」任务只补实现状态，未增删或改名。全部数值待试玩。

## 2026-12-14 同步 #66 与 #67

`refactor/modules` 从 `9ddfe95` 同步 `origin/dev` 的 `da28db1`，公共 `main` 为 `e43122a`。保留 #67 的 InputReader、BodyController、InteractionController 和 Hud 注册入口。#66 的太空原型仅在直接打开场景离线练习时使用独立运行时配置，保留零重力飞行、扶手、维修、投掷和需求显示。8 个脚本通过 Unity 移至 `Assets/Maps/Space`，脚本和元数据与 #66 逐一比对一致。冲突解决本身的 Semantic-Diff 为 none，#67 整体仍为 changed。

Windows Unity 6000.3.26f1 Validate 通过。首轮专项 PlayMode 27/29，太空场景残留影响后续叠加加载的隔间与 HUD 测试。补充场景卸载后原组 29/29 通过，含虚拟键盘升降及悬停、Palace 操作和 Map3 HUD。完整 EditMode 90/90 通过。结果分别见 `Artifacts/20261214T090713Z-2b56f1-test-playmode` 与 `Artifacts/20261214T090838Z-e6c495-test-editmode`。Python 48/48 通过，仓库检查排除本机未跟踪的旧工作树后通过。未执行全量 PlayMode、跨设备联机、构建或部署。

## #66 原型记录

2026-12-12 太空本地测试原型（起点 `75a02f6`；公共 dev `75a02f6` 已 fetch）：用户要求试验空气储备、10 分钟倒计时与破洞维修；仅 `SpaceMapV2Prototype` 本地直接测试启用，不接入联机和正式结算。空气初值 100、每秒基础损耗 0.1、每处破洞额外损耗 0.5 为临时测试数值，维修停止额外漏气；时间到停止计时，不判胜负。macOS Unity 6000.3.26f1 相关 PlayMode 5/5 通过；真人画面、联机、正式结算和完整测试未执行。Semantic-Diff: changed（试验性提案，正式规则及权威术语须团队确认）。[提案](design/space-air-prototype.md)

## #67 原分支验证记录

2026-12-14，`refactor/modules`，任务基线 `9334ee3`，公共分支 `origin/dev` 为 `75a02f6`，`origin/main` 为 `e43122a`。范围为 Stage 1 与获批 M1，语义变更见 [Glossary](../GLOSSARY.md) 的 PC-1 和 PC-6。以下为同步 #66 之前的验证记录。

### 地图与运行时

- MapCatalog 按路径选取 MapRules。7 张目录地图、DressingRoom、Default 共 9 份配置均启用 Gait 和低头俯视。Palace 保持原衣物、完整如厕、供排水和专属对局。Map3 启用衣物、入座、自动擦拭并保留对抗与原管路。其他地图沿用简易如厕与原管路。
- PlayerInput 分发 Intent。玩家预制体上的 6 个同步组件分别处理物品、门和设施、如厕、用水、步态、清洁。工具箱在建立物品索引前完成初始化。Match 选择对局规则，Hud 管理显示条件。模块接入和保留的兼容代码见[架构](ARCHITECTURE.md)、[复用指南](REUSE_GUIDE.md)和[名称对照](design/module-architecture.md#名称对照)。
- Map1 双向风道、Map2 竖井与五步维修、Map3 携纸穿过接缝和入座排便有 PlayMode 回归。接缝测试使用步态位移后显式调用触发回调。没有做监狱玩法、地图改名或 Palace 美术与布局修改。基线 248 份脚本的 GUID 均保留。

### 本地验证

Unity 6000.3.26f1。以下目录均相对 `Artifacts/`，日期按 UTC 记录。

| 检查 | 结果 | 运行目录 |
| --- | --- | --- |
| validate | 通过 | 20261213T205633Z-5dd1de-validate |
| EditMode | 90 通过 | 20261213T205647Z-e1e3b7-test-editmode |
| PlayMode 全量 | 179 通过、0 失败、1 跳过，含 45 项名称含 Palace 的用例 | 20261213T210430Z-86e814-test-playmode |
| macOS 构建 | 通过，使用 --no-deploy | 20261213T210322Z-5d5387-build-macos |
| 双客户端 | Host、Client 均通过 | 20261213T210348Z-52227e-multiplayer |
| 三进程专服 | Server、Leader、Follower 均通过 | 20261213T210439Z-340c30-server |
| Linux Server | 构建及恢复玩家平台通过 | 20261213T205504Z-b39429-build-server |

`scripts/check.py --require-generated` 通过，覆盖 2,807 个文件、1,416 个资源 GUID。脚本单测 48 项全部通过。

默认跳过的 RelayHostConnectsOverWebSockets 需要启用 Unity Cloud 测试。进程探针走本机 UnityTransport。没有验证外网 Relay、跨机器连接或远端部署。
