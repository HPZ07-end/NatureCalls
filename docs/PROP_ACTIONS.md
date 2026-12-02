# Palace 道具动作与人物状态

语义仅以 [GLOSSARY](../GLOSSARY.md) 为准。本轮范围为当前 Palace 场景中的可交互道具；用户明确选择浴缸可坐入、大型桌架可搬放，不增加洗澡、睡眠或属性收益。已有纯装饰及仅可损坏对象保留其分类。

## 使用方式

E 操作准星所指且可触及的道具：椅子、扶手椅、沙发、长凳和浴缸坐入；床躺下；柜子开关双门；窗帘开合；水龙头开关；墙边金色开关控制对应灯具；壁炉开关；小物件与桌架搬起。坐躺期间 E 起身，恢复进入前的位置和朝向；若站位被挡则暂不释放占用，避免站入家具内部。手中物件用 F 放置，沿用既有 R 丢掷/摆放分派，一次只持一件。

马桶接入现有 C/V 如厕过程、占用与起身释放，保留原来的自由摆位规则。WC 水箱拉手 E 冲水，实际清空碗内内容并播放旋流。水龙头开启且无故障时，洗手台可继续使用原洗手/水桶接水动作。PalaceRound 接入后各维修点初始正常，首次随机故障时先按维修规则修好，再开启正常水流（见 PALACE_RUNTIME.md）。

现有模型的操作覆盖：Chair、Armchair、Sofa、Bench、Bed、Bath 使用家具姿态；Cabinet、Wardrobe 使用双柜门；CoffeeTable、DiningTable、Desk、Worktable、Bookcase、StorageRack、Flowers、Barrel、Crate、Candelabrum 使用单件搬放；Window 的布面使用 Curtain/ScreenSlide；Sconce、Chandelier、Fireplace 使用开关；Mirror 真实反射；Sink、Toilet、Cistern 使用水设施与如厕交互。原 Palace Door 保持开关。缺失的图鉴物品没有凭空补模；建筑地板、墙板、门框等不变成拾取物。

## 状态与实现

`PostureState` 保留 Standing=0、Squatting=1、Crawling=2，新增 Seated=3 和 Lying=4。`FurnitureSeat` 负责距离校验和服务器独占，通过现有设施状态表共享占用；`FurniturePose` 负责角色位置、骨骼坐躺、约 0.4 秒过渡、镜头眼位和退出还原。坐躺不启动 PlayerInput 如厕阶段，不累计如厕结算；移动、跳跃、C/V 开始如厕和普通场景操作受到姿态约束。持物和观察保留。动作同步沿用已有 Posture 和 NetworkTransform，没有在 Avatar 加入新设施职责。

角色现有三个 Animator 使用 Generic 骨骼，新增 `PlayerAppearance.FindBone` 统一处理骨骼查询。Humanoid 可用标准骨骼索引；compat 路径按现有 Pelvis、Thigh、Calf、UpperArm、Forearm、Hand 等名称取骨骼。未来仅在三款资源均完成 Humanoid 迁移并通过同等测试后，才可移除 Generic 名称兼容。坐姿实际弯曲大腿和膝盖，躺姿实际旋转身体并定位骨盆，不以缩放胶囊冒充姿势。支持 Swift、Balanced、Tall。

`Item` 的物理实体仍归地图保存，携带时隐藏，避免玩家销毁顺带销毁物品。`HeldItemVisual` 单独复制同一 Mesh/材质绑定右手，并调整手臂持物姿势，不复制碰撞、脚本或刚体。大型展示模型按不超过约 0.65 m 的最大尺寸缩放，放回场景仍使用原尺寸；不改变物品容量和摆放碰撞。第一人称隐藏的本地模型层被镜面相机包含，因此镜中可见人物和手上物品。切换体型后重新绑定当前手骨，放置/丢掷/销毁时清理展示模型。

`HingedContainer` 负责开合状态。原 Blender 家具按材质合并了门和柜体，Editor 通过 Unity Mesh API 将门面三角形拆成左右独立网格并建立铰链，原柜体保留主体部分。未改原 FBX 或 Blender 源文件。`FixtureSwitch` 复用通用共享设施状态，控制正常水流、光源和火焰网格；维修故障保持优先，不因开灯/开水绕过损坏状态。

`InteractionRegistry` 对同一命中点选择更具体的子目标，解决手持水桶时水龙头子控件被洗手台父目标抢走的问题。同等层级再按既有优先级。`Facilities.PerformShared` 从服务器的实际坐躺状态推导 busy，客户端不能靠请求标记绕过状态限制。

采用 FurnitureSeat、FurniturePose、HingedContainer、FixtureSwitch、HeldItemVisual、PalacePropSetup；复用 Item、PlaceableItem、Curtain、ScreenSlide、PlanarMirror、Toilet、Sink、InteractionRegistry、FacilitySync、Facilities。没有移除或重命名既有运行时职责，原地图保留原接线和默认行为。

## 生成与验证

Unity 6000.3.26f1 / Windows x86_64。先保存并关闭同工程 GUI，运行 `py -3 scripts/unity.py palace-props` 增量更新既有场景；完整 `palace` 生成入口也调用同一动作接线。所有场景、网格和引用均由 Unity API 保存，保留已有场景/资源 GUID；派生网格位于 `Assets/Art/Palace/InteractionMeshes`。不要手工拼 YAML。后续若单独重建维修布局，需再运行 palace-props 接上新生成水龙头的开关引用。

任务起点 `516b4be90b3d95f51c1f598351871c26ac0e9c69`，任务开始公共 `origin/dev` 为 `f841078b583527f33728e015b9bb89b3c9590e4a`，分支 `feat/palace-prop-actions`。保留已有未跟踪 work 目录。

动作专项覆盖每一件 PlaceableItem 的拾取和可用空地摆放、单件限制、柜门实际网格与角度、窗帘与灯具、打开水龙头后水桶接水、C 如厕和 E 冲水、坐躺状态约束与恢复、三体型骨骼和镜中持物。HostUsesPalacePropsThroughServerRequests 经过真实 FacilitySync RPC，检查家具占用、共享姿态、起身、柜门共享及拾取后的可见手持模型。保留维修、Palace 门/楼梯/路线、旧门/卷纸/管路及 Gallery 水桶回归。

截图位于 `Artifacts/PalaceActions/`：三体型的 Armchair、Bed、Bath 动作，mirror-held-flower 反射贴图和 mirror-first-person 玩家画面。已实际打开检查均衡型坐姿、躺姿、浴缸坐姿、高伸型躺姿与镜中花束。截图相机机位仅用于测试，不保存进场景。

中间失败及修复：Unity 原生组件的 fake-null 不能用普通空合并运算符判断，改为显式 Unity null 判定；骨骼资源为 Generic，改用统一查询；低层大厅柜子的测试站位按实际层高修正；新补给移至侧边避开原路线；漏水线以外允许正常水流线效果；镜前测试站位移出柜体、浴缸机位移入房间。综合一轮 14/15 时，旧 Host 断言误将新对抗模式套用旧匀速急迫值公式；改为验证双需求最大值和合法范围，未改生产游戏数值。

完整功能回归曾于 `Artifacts/20261202T180620Z-71bdf7-test-playmode/` 达到 15/15，ProjectTests EditMode 6/6（`Artifacts/20261202T180717Z-51b0ff-test-editmode/`）；最后核对保留自由如厕摆位后再次验证，最终生成/Validate 为 `Artifacts/20261202T180822Z-510b4e-palace-props/`，PlayMode 15/15 为 `Artifacts/20261202T180843Z-b52821-test-playmode/`，ProjectTests EditMode 6/6 为 `Artifacts/20261202T180937Z-3a335b-test-editmode/`，均已核对非空 XML、通过项和退出码 0。Python 48/48 通过；仓库检查仅既有 `work/pr50-merge/` 被当成缺失文件，未改该目录或检查器。

单进程 Host 不代替真实第二客户端或专用服务器进程。未执行新构建、部署、双设备 LAN/Relay 或真人键鼠手感验收。

## Semantic Diff

Semantic-Diff: changed

Added:
- NatureCalls/Gameplay/Player/Posture/Seated
- NatureCalls/Gameplay/Player/Posture/Lying
- NatureCalls/Gameplay/Facility/Item

Changed:
- NatureCalls/Content/Map/Palace
- NatureCalls/Gameplay/Facility/Sink
- NatureCalls/Infrastructure/Input

Removed:
- none

Reason:
- 按用户要求接通 Palace 现有可交互道具、独立坐躺姿态和镜中持物，并落实单件手持与动作后的控制/占用恢复。

Human Approval:
- 2026-12-03 本会话用户要求所有场景道具交互，列出如厕、坐椅、躺床、柜门、水龙头、冲水、单件拾取和镜中持物；随后明确选择浴缸可坐入、大型桌架可搬放且无洗澡/睡眠/属性收益。