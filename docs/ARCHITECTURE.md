# 技术架构

领域定义见 [Glossary](../GLOSSARY.md)，地图接入见[复用指南](REUSE_GUIDE.md)。本次在 Stage 1 与获批 M1 范围内整理已有实现。保留运行时程序集、命名空间和脚本 GUID。

## 目录与职责

| 目录 | 职责 |
| --- | --- |
| Assets/Core | 无 Unity 引用的 Body、GameFlow、Lobby、Needs、Plumbing、Repair、Session、Toileting 规则 |
| Assets/Map 与 Assets/Resources/MapCatalog.asset | MapCatalog 按场景路径解析 MapRules。各配置在 Assets/Map/Rules，下同 |
| Assets/Modules/Body、Clothing、Input | 移动、步态、姿态、双手、外观和输入。Body/Camera 控制镜头 |
| Assets/Modules/Needs、Toileting、Mess | 生理状态、入座与结算、污物和清洁 |
| Assets/Modules/Facility、Interaction、Repair、Plumbing | 设施与物品、目标与动作、维修、供排水 |
| Assets/Modules/GameFlow、Incident、Watch | 对局、身份、事件、观察者时间表 |
| Assets/Modules/Session、Lobby、Sync | 连接与大厅网络、准备房界面、共享状态及角色同步 |
| Assets/Modules/Audio、Hud、Diagnostics | 音效、界面注册、开发构建探针和截图 |
| Assets/Maps | Map2、Map3、Palace、Prison、Gallery、DressingRoom 专属绑定和规则 |

## 联机语音

`GameAudio` 持有跨场景的 `VoiceChat`。客户端复用 `Session.Authenticate`，通过 Unity Authentication 登录 Vivox。服务端 `LobbyRoom` 使用 RPC 发送者的 NGO 客户端编号检查成员资格，绑定其上报的 Vivox ID，按成员分发随机频道名。已注册成员离开时更换频道名并重建映射。此检查没有独立验证该账号归属，也没有部署自建的 Vivox 令牌签发服务。频道名应视为临时信息。

语音仅通过 Vivox 传输。客户端按大厅和结算状态串行退入普通或空间频道，发声和听声位置均取 `Movement.ViewOrigin`。听者朝向取绑定本地角色的活动镜头，镜头不可用时取 `ViewRotation`。每名说话者的声波使用 Vivox `AudioEnergy` 的最近五个平滑值，登录请求每秒最多十次参与者状态更新，不保存音频。专服只处理成员和频道分配。批处理测试默认不连接语音，显式的 live 探针保持麦克风和输出静音。新名称为 `VoiceChat`，没有移除旧名称。

空间频道中，`VoiceAcoustics` 使用 [Vivox Participant Tap](https://docs.unity.com/en-us/vivox-unity/developer-guide/audio-taps/use-audio-taps) 提取每名远端玩家的单声道音轨，同时从 Vivox 混音中去掉该音轨。Unity 的 AudioSource 单独处理方向、对数距离衰减和末米淡出，忽略音效总线音量，服从语音音量与全局静音。播放器以相机为原点加上两个角色视点的差向量，关闭多普勒。无法建立音轨时保留原生 Vivox 空间声，降级期间该成员没有遮挡和头盔滤音。普通频道沿用 Vivox 混音。

每名队友每 0.1 秒做三次非分配射线查询，根据门组件状态及地图生成器的墙板、隔断、舱体碰撞体名称判定遮挡。每条射线只取最大遮挡，中心和两侧权重为 0.6、0.2、0.2。遮挡变化用 0.18 秒平滑。满遮挡时增益乘 0.32，低通降到 950 Hz。太空对局另用 260 Hz 高通和 3900 Hz 低通模拟头盔通信。没有引入新的网络消息或服务器音频处理。

## 运行流程

1. Playground.Awake 绑定场景。未登记路径使用 Default，准备房由目录单独引用。测试可临时替换 MapRules.Current 并在结束时还原。FixtureSetup 在共享索引生成前安装缺失的通用能力，优先使用地图已布置的网络。
2. PlayerInput 只在本地拥有者启用。InputReader 读取设备产生 Intent，BodyController 处理身体移动，InteractionController、WaterController、ToiletingController 处理动作。CameraController 在简易如厕时保留近景瞄准。Gait 的步幅与平衡使用同一组左右脚事件。
3. Match 选择 IRoundRules。VersusRules 负责揭晓、干净值与到时胜负。PalaceRules 驱动场景中的 PalaceRound，后者保存磨损、崩坏和结果。PalaceTaskManager 在各端按本局开始信号分配五项本地任务。PrisonRules 推进场景中的 Prison，时间表、身份和换人由 Core 的 PrisonDay 决定，熄灯时结束；PrisonSync 传递供人请求。Round 设为 None 时不启动计时。LobbyRoom 负责联网出生、服务器时钟、发布结果和回房。Hud.Register 接受动态创建的元素和已绑定到 Prefab 的显示条件，场景退出时清理绑定。
4. PlumbingNetwork 是管段计算入口。PipeNode 将网络接到场景，旧 Pipe 用单段适配旧地图的整数堵塞与倒灌。RepairPoint 接受计时维修或有序工位，Map2Repair 只接提示与动画。兼容边界和删除阶段见[名称对照](design/module-architecture.md#名称对照)。

## 模块的共享状态与请求

1. 场景组件实现 `ISharedState`，以固定的 `SharedEntryCount` 声明槽位，用 `ReadShared`、`ApplyShared` 写出和恢复快照，用 `ReleaseOwner` 释放断线占用。需要持续模拟的组件实现 `ISharedStateAuthority.SetAuthority`。服务器推进，本机离线使用同一套规则，客户端只应用快照。
2. 所有端在 `Facilities` 收集组件前完成接线，以相同层级路径和组件顺序构造索引。动态污物和带位姿、模拟者的物品分别保留 `SharedMesses` 与 `SharedItems`。
3. 在玩家 Prefab 上按职责挂继承 `PlayerSync` 的 NetworkBehaviour。ItemSync 负责物品，DoorSync 负责设施、工具箱和穿越，ToiletingSync 负责占用、结算和擦拭，WaterSync 负责用水，GaitSync 负责步态，CleaningSync 负责清洁。交互目标只依赖 `IFacilityRequests`，DoorSync 把通用拾取请求转给 ItemSync。
4. Owner 只发送请求。服务器使用 RPC 权限或发送者校验身份，重查索引、距离、姿态、工具、冷却和占用，按服务器时间结算，再由 Facilities 发布。不得用客户端 UI 选择结果代替校验。变更组件顺序后客户端与服务端须一起重建。运行 `python3 scripts/unity.py sync` 补齐玩家组件并清理本地换装 Variant。


工具箱的 Store 会把工具移出 Prefab 层级。Facilities 在各端统一调用 Toolbox.Initialize 后才按路径分配 ID，避免 Start 先后次序导致同一物品指向不同槽位。修改场景接线后必须重跑双客户端与专服探针。
