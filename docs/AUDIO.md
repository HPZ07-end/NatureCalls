# 乐池调音与原创音频清单

按 F4 打开或收起调音面板。面板打开期间，方向键和 WASD 控制调音，不移动角色或导航后台菜单。上下键或 W/S 选择项目，左右键或 A/D 每次调节 5% 音量，或切换静音、麦克风模式。默认配乐 65%、音效 80%。设置保存在本机 PlayerPrefs 的 NatureCalls.Audio.Music、Effects、Muted 三项中。调音不暂停对局，不抢鼠标。换装房右上角常驻入口提示。

## 配乐

乐队把比赛当作一场规格过高的皇家典礼。两个短促的 D 跳到 A，碰一下降 B 再退回 A，像一个忍住喷嚏的人。主曲用八小节主题、中段问答和高音回奏。所有音色由 [score.py](../scripts/score.py) 离线合成，运行时直接播放 WAV。下表中的名字均对应 [Orchestra](../Assets/Resources/Audio/Orchestra) 中的同名文件。

| 文件 | 秒 | 触发与配器 |
| --- | ---: | --- |
| Menu | 57.6 | 初入换装房，摇摆簧管和弹拨低音 |
| Room | 64 | 进入大厅、聚焦水面或进入联机房间，稀疏钟琴与软键盘 |
| Palace | 48 | 宫殿开赛，断奏拨弦、装饰音和错拍和弦 |
| Prison | 48 | 监狱开赛，低铜管和小军鼓，与原点名铃分开 |
| Space | 48 | 太空开赛，调频键盘与十六分音符琶音，保留舱内环境声 |
| Sprint | 8 | 三张地图开赛时与主轨同拍静音起播。剩余 55 秒起渐强，7 秒时满强度。疼痛、失控和监狱点名时也会抬高鼓声 |
| Gold | 16 | 联机本人面积与首行相同，含并列第一。单人结束也用这首铜管礼乐 |
| Silver | 24 | 联机本人面积高于第一，慢速簧管配滑落的铜管叹气 |

太空沿用本地图的结算信号。联机等到服务器 Results 出现自己的行再选曲，避免根据局部表现或上一局残留数据猜测名次。单人礼乐仅表示完赛。未增加评分、连击奖励或玩法判定。

## 33 个音效

| 文件 | 播放依据 |
| --- | --- |
| Hover、Click、Back、Confirm | 输入模块射线进入可交互的 uGUI 按钮、普通点击、返回或取消、确认类按钮。取消准备也用 Back |
| Ripple、Flush | 点击大厅马桶水面或水中的文字按钮时是落水声，水中按钮不再播放 Click、Back、Confirm。按下实体冲水按钮时是 Flush。地图设施的 FlushCount 变化也播放 Flush |
| Join、Leave、Ready | 本机进入房间、成员增加或减少、准备或集合准备标志增加 |
| Start、Tick | 地图门解锁、联机出发、比赛开始。最后十秒每秒一次，最后三秒提高五度 |
| Step、Tumble | 步态脚落地，失衡时脚步降调。跌倒、击倒或眩晕时滑音接闷响 |
| Charge、Alarm | 开始憋便或排出，前者较低。进入疼痛、失控或呕吐时双音警示 |
| Bullseye、Miss | 本地排出物的第一块落入或偏离马桶，太空沿用胶囊处理结果。本地权威失禁也触发 Miss |
| Splash、Wipe、Scrub | 反溅、身体被溅、洗净双手、打开水龙头。纸量需求下降或手弄脏时纸声。进入清扫动作时刷声 |
| Cabinet、Door、Switch、Jam | 柜门、普通门或隔间门状态变化，灯或水龙头开关，马桶开始倒灌 |
| Pickup、Release、Throw、Feedback | 共享物品持有人变化，按收纳、飞行、放下区分。原有交互反馈入口播放短促低音 |
| Task、Dose | 本地宫殿任务奖励、维修完成和个人逃出时的琶音。移动或排出倍率变为非默认值时播放上浮气泡，减益降调 |
| Chip、Rubble | 自己的牢墙或公共出口施工进度增加、口袋碎石减少。拿到勺子或碎石时复用 Pickup |
| Royal | 每次成功发声的冲水有 1/24 概率附带皇家号角，冷却 90 秒。独立随机源不消耗玩法随机数 |

连续入碗逐次升半音，最多升五次，偏离后重置。Miss 把音乐压至原来的 9% 约半秒，让铜管单独出丑。上述变化只影响本地听感。

## 实现与替换

- [GameAudio.cs](../Assets/Modules/Audio/GameAudio.cs) 跨场景保留两个交叉淡化播放器、一个同步鼓轨和十个短音效声部。普通音效最多占八个，同一音效最多两个。音高抖动约 ±3.7%，关键音固定。空间音效线性衰减到 14 米。原有 SpaceAudio 与 PrisonView 保留自身的声源和事件，通过 AudioListener 音量统一响应音效设置。音乐绕过该增益，由独立音量控制。专用服务器不启动乐池。
- [GameAudio.Events.cs](../Assets/Modules/Audio/GameAudio.Events.cs) 读取相机目标、房间成员、各地图时钟和排名。[InteractionAudio.cs](../Assets/Modules/Audio/InteractionAudio.cs) 仅在启用该能力的地图对比共享状态，要监听新的设施状态时在 Start 里加一行 Watch。太空是否结束统一读取 Hud.SpaceEnded。远端不重复执行本机动作音。未新增 RPC，未做跨机器的采样级同步。客户端歌曲从本端收到开赛状态时起播，倒计时跟随现有时钟。
- [GameAudio.Panel.cs](../Assets/Modules/Audio/GameAudio.Panel.cs) 复用 HudTheme 和手写字体。其他接线在 Gait、LobbyFlushButton、WaterRipple、SpacePracticeNeeds、RepairPoint、PalaceTaskManager。未改场景或预制件。
- 八条音乐轨由 Git LFS 管理。使用有授权的同名 WAV 覆盖资源，保留 .meta。音乐须从第一拍开始，结尾衔接第一拍。三张比赛曲保持 120 BPM、4/4、24 小节，鼓轨 4 小节。建议单声道 PCM16、24 kHz，峰值低于 0.8，音乐均方根约 0.11，短音效约 0.14。[导入器](../Assets/Editor/OrchestraImporter.cs) 使用预加载、保留采样率和 PCM。整套 WAV 约 15 MiB，启动时一次载入。当前目标为 Unity 桌面客户端，未实现浏览器解锁流程。
- 安装 NumPy 和 SciPy 后在仓库根目录执行 `python scripts/score.py` 会重新生成并覆盖整套同名 WAV。修改 parts、lines、bridge 或 cues 调整编曲与音色。Sound 是唯一的音效枚举，名称即文件名。新增短音效时扩展 Sound，并在表现层调用 GameAudio.Play。冷却与增益在 GameAudio.Shape，声部数量也在 GameAudio.cs，紧张阈值在 GameAudio.Events.cs。新音频全部原创，无第三方采样、音色库或新增授权依赖。已有太空音频未修改，未在项目文档中找到 StationHum.mp3 的来源及授权说明。
