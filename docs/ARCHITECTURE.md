# 技术架构

重做地图、玩法与 UI 前的现有实现和接口清单见 [Demo 实现复用指南](REUSE_GUIDE.md)。该指南记录 2026-11-23 工作区基线、角色/设施公开入口、离线与联机调用顺序、场景和 UI 接线条件及后续迁移建议，不代表已执行重构。

2026-11-16 地图接入：`MapLayoutPrototype` 复用 `Map.Playground` 现有场景契约，接入同一 `MapCatalog → Match → LobbyRoom` 流程；`Avatar` 仍绑定拥有者的本地 CameraController，设施仍经 `PlayerSync 子类 → Facilities`。保留 Player、Map、Playground 等既有名称，没有新增或移除运行时模块名称。`Editor/MapLayoutIntegration` 只负责通过 Unity API 接线已有场景，不是新的地图框架。

领域含义只在 [Glossary](../GLOSSARY.md) 定义。当前为 Stage 1 + 人类授权的 M1 Playground；不要求概念树和目录同构。

| 目录 | 技术职责 / 当前内容 |
| --- | --- |
| `Assets/Core` | `NatureCalls.Core.asmdef`，无 Unity 引用；纯 C# 规则：`OutfitSelection`（换装预览/确认）、`LobbyRules`（2–4 人、非领队全员准备）、`MapSelection`（含随机地图）、`RoundClock`（全局对局计时）、`NeedsRules`（需求、准度阈值与清洁数值）、`Accuracy`（按时间累计准度）、`MovementRules`（移动效果合并）、`RepairRules`（五步维修）、`RuntimeMode`（是否专用服务器）、`StoolRules`（粪便种类 StoolKind 的抽取概率、管路堵塞量、气味与脏度权重）。未完成 Stage 2 |
| `Assets/Player` | Movement：CharacterController、朝向、跳跃与对位坐下与站起位置恢复；Posture：姿态状态与通知；PlayerAppearance：身份颜色与外观（按 `OutfitCatalog` 编号）；PlayerOutfitController：DressingRoom 换装流程；OutfitCatalog：可选外观资源；LocalProfile：本地已确认外观（PlayerPrefs）；PlayerNeeds：急迫值与恶心值（由离线 Playground 或服务器驱动） |
| `Assets/Input` | PlayerInput：本地键鼠操作请求，只为 Owner 启用；C 负责全部如厕，E 按准星目标分派，F 处理手持物品或自身。`ToiletingView` 在 PlayerInput.Awake 挂上本地如厕表现：`ToiletGaze`（马桶上限时低头，约 3 秒额度，写 Movement.Pitch 并驱动 CameraController.Gaze，显示落点，漂移 ×0.6）、`ToiletingFx`（大便挤出下落、水花、溅屁股的画面；小便正对小便池、抛物线尿流、按入射角反弹，正面反弹溅到自己经 `PlayerSync 子类.ReportSplash` 由服务器调用 `BodyEvents.Splash`）、`ComfortSparkle`（舒爽增益期间的金色闪光）、`SplashOverlay`（短暂的全屏溅水与字幕） |
| `Assets/Camera` | CameraController：本地 Cinemachine 目标、优先级、Blend 与渲染；`Gaze`/`GazePoint` 让马桶上的俯视镜头低头看向落点 |
| `Assets/Facility` | Toilet、Urinal、Sink 与 Pipe（水管堵塞、累积、倒灌）；StallDoor、Item、PaperRoll、PaperVendingMachine、Toolbox、Mess、PlanarMirror 保持原职责。粪便种类：`StoolOutput`（服务器/离线抽取种类，落地或进马桶）、`HardStool`（硬便 Item：可踢、E 拾取扣镇定值、R 丢掷、落进马桶加堵塞；每个地图场景由 `StoolPool` 生成 6 个存放态硬便，经 SharedItems 同步）、`MessLook`（污物正式模型、气味与拉稀/失禁的湿滑，由 `Mess.Configure` 调用）、`MessArt`（Resources 中的模型与 URP 材质目录）、`MessFx`/`Wisps`（面向镜头的气味、闪光与水花精灵；工程未启用 Particle System 模块）。Pipe 与马桶倒灌等设施状态经通用共享状态表（Network/Facilities）由服务器同步；污物通过 Facility 中的 `IMessSink` 产生，由 Map 实现。 |
| `Assets/Network` | Session：持久 MPS/Relay 与直连连接、人数、出生槽位、Lobby 模式；LobbyRoom：房间成员/准备/外观/阶段、地图加载后的出生、联机对局全局计时与全体判负；Avatar：所有权、控制与镜头绑定、姿态同步；AvatarAppearance：身份颜色与外观编号；NeedsSync：需求、未擦拭与手脏状态同步；PlayerSync 子类：玩家设施请求与服务器校验；Facilities：服务器拥有的地图设施共享状态；Probe：显式启动的 Development 验证程序；StoolSync：硬便的发布、踢飞请求与权威判断（`ItemSync.RequestKick` → 服务器 `KickItemRpc`，飞行沿用丢掷的 Flying/Landed 流程） |
| `Assets/Map` | Playground：地图资源引用、出生点、离线练习；MapCatalog：可选地图；Match：本局模式（离线/联机）、场景切换与离线对局计时；WetZone：地图配置的 BoxCollider 湿地移动效果；SewerAccess：Map2 井口与短梯；VentPassage：Map1 风道；Map2Repair：Map2 A 支路五步维修原型（计划由 Facility Pipe/WaterValve 替代）；DressingMirror / LobbyDoor：DressingRoom 中镜子与门的 E 键入口 |
| `Assets/UI` | MatchExit：地图左上角「退出」按钮（`MatchHud.prefab`）及局内按住 Q 退出，联机时先离开房间再回到准备房；MatchClock：同一 HUD 顶部的本局剩余时间；NeedsView：左上角本地玩家的急迫值/恶心值条；`UI/Lobby`：LobbyView（纯引用）、LobbyController（行为）、BackgroundBlur（URP 景深虚化） |
| `Assets/Scenes` | 构建顺序：DressingRoom（启动场景）、Playground（地图）、Smoke；Sandbox 原样保留 |
| `Assets/Prefabs` | `Characters/Player`（网络玩家基础 Prefab）与 Variant `DressingRoomPlayer`（带换装组件）；`Network/Network`（Lobby 的持久 NetworkManager + Session）、`Network/LobbyRoom`、`Network/Facilities`；`Levels/WCStall` 与早期 `Levels/Stall6x8`；`Toilet` 由 Playground 重建工具生成 |
| `Assets/Materials`、`Assets/Settings` | 原型材质、URP 管线与 Renderer |
| `Assets/Editor` | 配置、生成、验证、构建；`LobbyFlowBuilder` 生成 Lobby 流程资源与 DressingRoom 接线；`ToiletAnchorSetup` 与 `SpawnPointSetup` 在 Playground 场景中实测放置马桶 Anchor 与出生点；Editor-only 程序集 |
| `Assets/Tests` | EditMode 资产/配置、Lobby 资源接线与 Core 规则；PlayMode 实际运动、门、卷纸、镜头、换装、Lobby 离线/建房/地图加载与连接生命周期 |
| `scripts` | Mac/Windows Python 标准库命令、语义检查及双 Player 验证 |

运行时组件共用一个 `NatureCalls.Runtime` 总程序集（引用 `NatureCalls.Core`），使 Editor/测试能引用它；没有按 Player、Facility 等拆分程序集。运行时不依赖 Editor/测试，Core 不依赖 Unity。

模块依赖方向（2026-11-25 起）：Core ← Player ← Facility ← Map ← Network ← Input / UI，Camera 只读 Player。下层不引用上层：Facility 与 Map 不引用 Network，联机请求经 Facility 中声明的 `IFacilityRequests`（由 `PlayerSync 子类` 实现）发出；`Playground` 的联机污物入口 `MessAuthority` 由 `Facilities` 在生成时设置；是否专用服务器读 Core `RuntimeMode`。例外：`Playground` 是场景组装入口，生成离线玩家时启用 `PlayerInput` 并绑定 `CameraController`；`PlanarMirror` 读取摄像机以渲染镜面。

依赖流：Input → Movement/Posture/Facility/Map 交互对象；Camera 读取 Movement/Posture；Avatar 只为 Owner 启用控制与本地 Camera，AvatarAppearance / NeedsSync / PlayerSync 子类 分别把外观、需求与设施的共享状态映射到场景；Session 管理连接和出生，UI 调用 Session、LobbyRoom 与 Match。Posture 不引用 Camera 或网络。未来正式如厕系统可调用 Posture/Movement 的现有能力。

如厕由 `PlayerInput.TryToilet`（C）驱动 Aligning → Holding 或直接 Urinating，Owner 本地模拟落点漂移与 `Accuracy` 时间积分；`Movement` 保留玩家选择的位置。结束先经 `PlayerSync 子类` 请求服务器校验与结算，再站起，避免先释放占用丢失校验依据。无设施时保持原地大便。E 优先级与表现层接口见 [PLAYGROUND](PLAYGROUND.md)。`PlayerNeeds` 维护未擦拭状态与来源隔间，服务器或离线更新负责离开判定和积水附近恶心值。

## 分层（MVC）

代码按职责分为三层；目录仍按模块（Player、Facility、Network…）组织，层次由依赖方向保证：控制层调用数据层并驱动表现层，数据层不引用表现层和网络。

| 层 | 职责 | 主要类型 |
| --- | --- | --- |
| 数据层（Model） | 规则与状态，不关心显示和输入 | Core 纯 C# 规则 `NeedsRules`、`Accuracy`、`RoundClock`、`LobbyRules`、`MapSelection`、`OutfitSelection`；配置 `OutfitCatalog`、`MapCatalog`（ScriptableObject）；状态 `PlayerNeeds`、`Posture`、`StallDoor.State`、`Toilet.Occupant`、`LocalProfile`；联网共享状态 `LobbyRoom` 成员/阶段/计时、`Facilities`/`NeedsSync`/`AvatarAppearance` 的 NetworkVariable/NetworkList |
| 表现层（View） | 只负责显示，不做判定 | `ToiletingHud`（如厕/清洁提示、进度、准度、目标圈与落点、未擦拭警告、手持物品）、`LobbyView`（纯引用）、`NeedsView`、`MatchClock`、`PlayerAppearance`、`CameraController`、`PlanarMirror`、`BackgroundBlur`、`MatchHud`/`LobbyCanvas` Prefab |
| 控制层（Controller） | 接收输入或网络事件，调用规则，更新状态 | `PlayerInput`、`LobbyController`、`MatchExit`、`Session`、`Match`、`Playground`、`Avatar`，以及 `PlayerSync 子类`/`NeedsSync` 中由服务器执行的请求校验（RPC） |

`Movement` 同时持有位置状态和 CharacterController 运动，属于控制层与数据层的交界；设施组件（`StallDoor`、`Toilet`、`PaperRoll`）把各自的规则判定（数据）与场景表现（门扇旋转、显隐）放在同一个 MonoBehaviour 中，规则函数可单独调用。

## 设计模式

| 模式 | 位置 | 作用 |
| --- | --- | --- |
| 单例 | `Session.Instance`（重复实例自毁）、`LobbyRoom.Current`，NGO `NetworkManager.Singleton` | 跨场景只保留一个连接与一个房间 |
| 观察者 | `Posture.Changed` 事件（Movement、CameraController、PlayerSync 子类、PlayerInput 订阅）；`NetworkVariable.OnValueChanged` / `NetworkList.OnListChanged` | 姿态与共享状态变化时各方自行响应，互不引用 |
| 状态 | `PlayerInput.Stage`（对位/保持/小便/清洁）、`PostureState`（站立/如厕）、`StallDoorState`（开/关/锁，`StallDoor.Interact` 按状态转移）、`LobbyPhase`（等待/选图/对局）、`ItemSnapshot.Mode`（地图上/携带/飞行/落地/工具箱内） | 以显式状态与转移规则驱动行为；目前用枚举加转移函数实现，没有为每个状态单独建类 |
| 对象池 | `Playground` 的 Mess（`UnityEngine.Pool.ObjectPool`）；`StoolPool` 的存放态硬便 | 污物被清除时回收、再次出现时复用，不重复创建；硬便冲进马桶后回到存放态 |
| 数据驱动配置 | `OutfitCatalog`、`MapCatalog`（ScriptableObject） | 外观与地图由资源配置，美术可替换而不改代码 |

## 游戏流程

```text
启动 → DressingRoom（镜子换装；本地玩家用 DressingRoomPlayer）
        └─ 左侧门 E → Lobby 界面（虚化背景）
             ├─ 单人离线测试 ─────────────────────────┐
             ├─ 创建房间 ─┐                            ├→ 地图选择（房主；含随机地图）→ 加载地图场景 → 对局
             └─ 加入房间 ─┴→ 房间（2–4 人，准备/开始）─┘
对局左上角「退出」或按住 Q → 返回准备房（联机时先离开 Session）
全局计时结束 → 返回准备房（联机时所有人留在原房间，可再开一局）
```

- 离线：`Match.Begin(Offline)` 直接加载地图，地图的 Playground 生成本地玩家并穿上 `LocalProfile` 外观，不创建网络对象。
- 联机：LobbyController 在需要时实例化 `Network.prefab`（NGO 自动 DontDestroyOnLoad），`Session.LobbyMode` 使连接审批只分配槽位、不生成玩家；Host 启动后生成 `LobbyRoom`（同样跨场景保留）。未关联 Unity Cloud 时，创建房间走局域网直连，房间号显示房主局域网地址；加入时输入 IP 走直连，否则走 Relay Join Code。
- 房主选择地图后，LobbyRoom 用 RPC 让所有端各自加载地图场景；每端加载完成后回报，Host 在**全员加载完成后**统一 `SpawnAsPlayerObject`，并在生成前写入 `Avatar.OutfitIndex`，避免玩家对象被生成进旧场景。
- 全局计时：联机时 Host 在全员生成后写入 `LobbyRoom.RoundEndTime`（服务器时间），各端据此显示剩余时间；到点后 Host 把阶段改回 Waiting、清除准备、Despawn 所有角色，再用 RPC 让所有端回到 DressingRoom，大厅界面重新打开在原房间上。离线时 `Match` 在本地计时并在到点后返回。时长取自 `MapCatalog` 每张地图的 `RoundSeconds`（默认 180 秒）。房主同时驱动每个玩家的 `PlayerNeeds`，任一玩家急迫值或恶心值达到阈值即按同一流程结束本局并带上失败原因；大厅在房间状态上方显示上一局结果。
- 地图场景自带的 Network 对象（用于直接打开地图开发测试）在已有持久 Session 时于 Awake 中自毁，保证只有一个 NetworkManager。

## 网络模型

网络原型采用 Owner-authoritative NetworkTransform，位置与身体 Y 轴朝向同步；Posture 为 Owner-write NetworkVariable；出生颜色与外观编号为 Server-write。LobbyRoom 的成员、准备与阶段由 Host 权威，客户端经 RPC 请求。镜头、鼠标及 Blend 不同步。StallDoor、Item、Toilet、Urinal、Toolbox 与清洁请求通过玩家 PlayerSync 子类 到服务器，复用设施原有距离、门锁与容量验证；服务器拥有的 Facilities 用 NetworkList 发布门状态、物品携带者、剩余次数与丢掷位姿，马桶/小便池占用与三类污物。Facilities 在玩家生成前按地图层级路径固定设施索引。拾取与丢掷的许可仍由 Host 判定，但**飞行中的卷纸临时归丢掷者所有**：丢掷者本机立即开始刚体模拟（不等往返），约每 0.1 秒把位姿经 RPC 报给 Host，Host 校验后写入 `SharedItems`（`Mode = Flying`、`Simulator = 丢掷者 id + 1`）；其他端（包括 Host 在内，只要不是丢掷者）用运动学刚体平滑跟随并沿抛物线外推。卷纸静止 0.3 秒后丢掷者报告落地，状态变为 `Landed` 并交还 Host；丢掷者中途离开时 Host 把卷纸留在最后报告的位置。Tidiness 与胜利规则尚未实现。

M1 仍关闭 NGO Scene Management：地图切换由各端本地加载并以 RPC 协调，地图中没有场景内 NetworkObject；以后需要场景内网络对象时再评估启用。没有 Host 迁移；对局中与房主断开的客户端回到准备房并看到原因。

### 网络拓扑与专用服务器方案（2026-11-07）

当前支持 **房主模式（listen server）+ Relay**；2026-11-07 用户已授权增加同代码的 UDP 专用服务器路径。规则类状态（计时、急迫值/恶心值、判负、门与马桶占用）继续由房主判定；玩家正在操作的物理物体可以临时归操作者所有（见 PLAYGROUND「卷纸」）。

备选拓扑：专用服务器（云上无画面服务器，玩家对等，成本与运维较高）、分布式权威（NGO 2.x，每个对象由拥有者计算并由 Unity 服务协调，自带会话所有者迁移，但现有「请求发给房主」的写法要重写）、纯拥有者权威（只适合各管各的状态）、确定性同步（Unity 物理不满足确定性，不考虑）。

团队成员的自有服务器可作为专用服务器原型与构建机：

| 项 | 现状 / 计划 | 对游戏服务器的意义 |
| --- | --- | --- |
| CPU | 2 × Xeon E5-2673 v4，40 核 80 线程 | 每个 2–4 人房间约占一个核心以内，可同时承载几十个房间（估算，未实测） |
| 内存 | 64 GB ECC DDR4 | 每个房间约 0.3–1 GB（估算） |
| GPU | 计划 RTX 3090 / 3090 Ti | 无画面服务器版本不需要；可与 GPU 任务并存，用 systemd / Docker 限定游戏服务器的核心与内存 |
| 存储 | 2 × 500 GB SATA SSD RAID 1，NVMe 待定 | 服务器程序约几百 MB，加日志，足够 |
| 系统与管理 | Ubuntu Server 22.04 LTS，机房 IPMI + SSH | 可直接运行 Linux Dedicated Server 构建 |

课程提供的服务器（C3 组，2026-11-07 检查）：腾讯云 CVM，Ubuntu 26.04，2 核 Xeon Platinum 8255C、3.6 GB 内存、88 GB 硬盘、无 GPU，公网 IP 49.233.132.244（机器内是内网地址，经腾讯云映射）。入站端口由腾讯云安全组控制，课程开放 **UDP 8000–8100** 给游戏使用（实测当时 UDP 全部可达，TCP 只有 22、8000、8080 可达）。估计可同时承载 1–3 个房间。登录账号与密码不写入仓库，组员各自用 SSH 密钥登录。

实施前提与工作量：

1. **网络**：需要公网 IP 或机房端口映射，开放一段 UDP 端口（每个房间一个）。没有公网入口时，服务器同样可以作为 Relay 客户端，延迟多一跳。只开放游戏端口与 SSH，SSH 仅密钥登录，IPMI 不暴露在公网，游戏进程以普通用户运行。
2. **构建**：Hub 为 6000.3.26f1 安装 Linux Dedicated Server Build Support，增加服务器构建命令；客户端与服务器必须来自同一提交。
3. **无房主结构**：门、卷纸、马桶占用与黑色小球已迁到服务器拥有的地图 `Facilities` 对象；玩家自己的 `PlayerSync 子类` 继续接收请求并执行服务器校验；计时、需求与判负已由服务器端逻辑计算，可沿用。这一步对房主迁移和分布式权威同样有用。
4. **语义**：领队规则已获 2026-11-07 人类批准并记录于 Glossary；`LobbyRoom` 按成员进入顺序确定 `LeaderId`，服务器不占成员名额。房主模式下领队仍为房主。
5. **房间分配**：先常驻固定几个房间（IP:端口），之后再考虑按需启动进程的分配程序。

## 命名

标准名称采用 Player、Posture、Facility、Input、Network、Map；Camera 是技术模块，不强行加入语义树。不另建 Networking/Environment 或 Toileting 状态的同义层。旧 Smoke/Sandbox 保留。

2026-11-02 移除：ChangingRoom 场景与 `ChangingRoomPlatform` / `ChangingRoomHud` / `ThirdPersonCamera`（由 DressingRoom 镜子换装替代）；独立 `LobbyUI` 场景与 `LobbyUIController` / `LobbyMockData` / `LobbySceneNavigator`（由 DressingRoom 内的 Lobby 界面与 LobbyRoom 替代）；IMGUI `Panel` 菜单（由 `MatchExit` 左上角退出按钮替代，连接入口统一在大厅）；已完成的一次性迁移/生成脚本（ChangingRoom、LobbyUI 与 DressingRoom UI/门/练习相关 Builder、`PlayerContractMigration`）。`ChangingRoomPlayer.prefab` 更名为 `DressingRoomPlayer.prefab`（GUID 保留）。组件细节、镜头参数与官方 API 依据见 [PLAYGROUND](PLAYGROUND.md)，Player 接口见 [PLAYER](PLAYER.md)。

阅读 C 键流程：从 `Assets/Modules/Input/PlayerInput.cs` 的 Update 进入 `TryToilet`，经本地或服务器授权后更新阶段和 Posture，Changed 通知让 Movement 更新身体/碰撞体，CameraController 更新两台 Cinemachine 镜头的优先级；NGO Avatar 在联机时发布拥有者的姿态状态。镜头距离、目标高度、俯角和横向偏移在场景 Local camera 的 Inspector 调整，默认正后方居中。IDE 打开与跳转步骤见 [开发指南](DEVELOPMENT.md)。

2026-11-07 技术名称：新增 `Facilities` 作为每张地图的服务器状态对象，保留 `PlayerSync 子类` 作为玩家请求入口；移除 `FindHost` 与房主玩家存储依赖，`IsHostPlayer` / `FromHost` / `ReadyGuests` 改为 `IsLeader` / `FromLeader` / `ReadyMembers`。回合结束先清理玩家，再销毁 Facilities；每局重新生成。

纯服务器入口：Core `RuntimeMode.Dedicated` 识别 `UNITY_SERVER` 或 `-server`，`Session.StartServer` 使用 UDP，默认 8000，`-port` 覆盖；房间为空时仍保持监听并重置为 Waiting。服务器加载 DressingRoom 时仅创建持久 Session，跳过 UI、离线玩家、摄像机和镜面运行时贴图，限制 30 FPS。`LobbyController` 接受 IP:端口，Relay Join Code 路径保持不变。Linux 构建和 systemd 运维命令见 DEVELOPMENT；实际验证与部署状态见 DEVELOPMENT_STATUS。

2026-11-13 技术名称：沿用 `NeedsRules` 集中参数；新增 `Accuracy` 表示时间积分；`Item` 抽取唯一携带职责，`PaperRoll` 与 `Mop` 复用。移除仅适用于卷纸的快照名（由 `ItemSnapshot`/`SharedItems` 替代）和单一黑球列表（由 `MessSnapshot`/`SharedMesses` 替代），移除固定 `SeatPose` 吸附接口。未增加兼容层。`Facilities` 继续是唯一服务器共享设施对象；客户端表现从列表恢复，污物用相同对象池。离线与服务器调用同一结算入口，入口拒绝非服务器联网调用。


### 当前交互与共享状态接口

`InteractionContext` 携带玩家、客户端、联机状态和 Busy 状态。`IInteractable` 暴露 `Target`、`AimPoint`、`Distance`、提示和执行方法；`InteractionRegistry` 只收集设施自身注册的对象。E 的选择顺序是物理射线命中、约 15° 窄锥内按 AimPoint 最近、再按 Priority；非第一人称镜头使用距离加 Priority。Busy 时不允许穿越或操作 Map2 站点。

移动分三层：接管层（穿越、坐厕等完全接管移动），姿态约束层（风道强制爬行），持续修正层（湿地惯性及未来环境效果）。共享设施状态：`Facilities.SharedFacilityState`（`NetworkList<FacilityStateEntry { Id, State, Owner }>`）承载所有实现 `ISharedState` 的组件，包括门、马桶、小便池、售纸机金币、Map2 维修进度与井盖。编号按 FacilityPath 层级顺序在各端一致推导，Network 层不含任何具体设施的名称或编号。`SharedItems` 保留为专用列表，因为它需要同步位姿、速度、使用次数和飞行模拟者；`SharedMesses` 保留为专用列表，因为污物是动态数量的追加/移除状态。其余设施状态统一走 generic list。Core 规则包含 `MovementRules`、`RepairRules` 和售纸容量规则。

房间调度统一称为 broker：`scripts/room_broker.py` 持久化房间号与动态端口映射。客户端用 TCP 8100 查询三位房间号，再通过 UDP 8001–8099 连接动态服务器；UDP 8000 保留常驻旧房间。局域网 Host 通过 UDP 47777 每秒发送 JSON 信标，Lobby 以 4 秒过期，连接仍走游戏端口。

### 模块的共享状态与请求

1. 场景组件实现 `ISharedState`，以固定的 `SharedEntryCount` 声明槽位，用 `ReadShared`、`ApplyShared` 写出和恢复快照，用 `ReleaseOwner` 释放断线占用。需要持续模拟的组件实现 `ISharedStateAuthority.SetAuthority`。服务器推进，本机离线使用同一套规则，客户端只应用快照。
2. 所有端在 `Facilities` 收集组件前完成接线，以相同层级路径和组件顺序构造索引。动态污物和带位姿、模拟者的物品分别保留 `SharedMesses` 与 `SharedItems`。
3. 在玩家 Prefab 上按职责挂继承 `PlayerSync` 的 NetworkBehaviour。ItemSync 负责物品，DoorSync 负责设施、工具箱和穿越，ToiletingSync 负责占用、结算和擦拭，WaterSync 负责用水，GaitSync 负责步态，CleaningSync 负责清洁。交互目标只依赖 `IFacilityRequests`，DoorSync 把通用拾取请求转给 ItemSync。
4. Owner 只发送请求。服务器使用 RPC 权限或发送者校验身份，重查索引、距离、姿态、工具、冷却和占用，按服务器时间结算，再由 Facilities 发布。不得用客户端 UI 选择结果代替校验。变更组件顺序后客户端与服务端须一起重建。运行 `python3 scripts/unity.py sync` 补齐玩家组件并清理本地换装 Variant。
