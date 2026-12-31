# 厕纸上的文明史 · The Annals of Nature Calls

## 进入方式

在 DressingRoom 隔间朝马桶左后方的卷纸靠近，出现白描边和「E 查看玩法与图鉴」后按 E。进入前无需联网。用滚轮、拖动、上下、PageUp / PageDown 浏览，左签跳章，右签切分类或状态。Home 回目录，Esc 先退详情，再收卷。鼠标在模型上时左拖旋转，滚轮缩放，双击或用右签复位。通知可以从右下角关掉。历史页可切换离线和联机，较新与较早切换对局。

## 卷纸内容树

旧版首页只列篇名、题词和全章收录数。宫殿章把侍从任务和用品列在一起，章节合计也把两者算在一起。本次将教学、查阅和历局记录分开。

```text
厕纸上的文明史
├─ 共同目标　及时如厕，减少自己留在厕具外的粪便面积，越少排名越高
├─ 00 新手入门　离线练习 → 操作指南
├─ 01 宫殿侍从　赶在钟响前办差，拿赏物清污
│  ├─ 宫殿玩法　国王的钟、宫殿设施
│  ├─ 侍从任务　查步骤与历局完成情况，本局五项看侍从手记
│  └─ 物品图鉴　查来源、用途和个人发现、使用记录
├─ 02 监狱犯人　按刑级报到，利用放茅时间，熄灯前排空
│  └─ 监狱作息、刑级、设施、事件
├─ 03 空间站船员　用胶囊如厕，制氧保命，清除污染
│  └─ 生存指南、设备、灾害
└─ 04 个人履历　对局记录、纪念印章
```

00 至 03 的实景画卷下方各有一段开场白。点「查阅本章」直达玩法问答，切换栏目可查具体任务、用品或事件。卷纸正文与标题共用 HandwritingFont.Shared（霞鹜文楷精简版）。任务步骤取自 AnnalsSetup 导出的原顺序，房间名复用 PalaceTaskManager.RoomLabel。栏目分数按已记录种类计，重复完成同一项只增加详情次数。详情翻页限当前栏目。红签表示未读。实景练习单独记进度。

## Semantic Diff

- 基于 feat/prison-day 的 2ec1d9eff02663bd49071852f2d7641faf1a9898，含 origin/dev 19ff4cdf5de2375153fa1baa83fa2ee32747180e。开始时 origin/main 74c533f59d2b31db711a622080d734bb1836cce5。从同步点 b8c7a1b 到 dev 的 GLOSSARY.md 无变化。
- 新增 Lobby / UI 局外个人收藏、发现与使用层级、独立已读标记、历史和纪念印章。人类需求为本次实现依据。无对局数值、排名、刑级权限或结算流程变化。没有写入 Glossary、代签语义审批或执行合并。
- Proposed Change 供语义审批时复核：地面清除面积按成功移除的名义面积计，太空按移除的粪便份额计，均不含尿，不按地面投影并集折算。监狱入座按实际 Sit 成功计，含正常入座；挤人另记日志。制氧记成功批次的实际空气增量。低空气日志阈值 20，太空清道夫需一局 5 片。服刑评价按禁闭至少 3、2、1 次分别为建议延长刑期、屡教不改、重点观察，未禁闭且实际劳务至少 2 次为模范犯人，其余为表现良好。不会反向改变游戏。
- 个人发现、身份次数与成就在本机共享，履历累计与单局记录按模式分开。相同电脑和系统用户共用一本档案。多人第一要求结算至少两行，按比自己面积小的人数加一计算并列；零残留成就只看正式联机。站内结局用 SpaceResult，个人名次来自 Standings。没有赛前历史回填。

## 数据和扩展

运行时目录在 Assets/Modules/Archive。静态目录 ArchiveCatalog.All 共 155 项，126 项可收录。手册 6 项，宫殿 93 项（11 件特殊物品、7 件常用工具、35 种额外任务工具、35 项任务以及五条玩法问答），监狱 16 项（刑级 3、事件或设施 6、公开资料 7），太空 26 项（设备 12、灾害 4、公开资料 10），个人 14 项（履历及 13 枚印章）。38 种任务工具中的卷纸、拖把、扳手合并至常用工具。不同场景实例不重复建档。

|扩展点|实现和验证方式|
|---|---|
|特殊物品|在 Resources/PalaceItems/Balance.json 及原模型中配置，稳定 model 对应条目 ID。ArchiveCatalog.Build 补效果和独立趣闻，按真正成功入口调用 ArchiveTracker.Report。药效倍率、持续时间、奖励顺序、使用次数从配置取得。|
|任务与工具|编辑 PalaceTaskCatalog 和 Palace 场景后运行 python scripts/unity.py annals。Editor/AnnalsSetup 通过预览场景读取站点、规则、重复次数、等待、容差及工具，生成 Resources/Annals.txt 与 AnnalsModels.asset。不要手改生成文件。编号用 TaskId、tool.ToolId；已有合并规则见 ArchiveCatalog.Tool。|
|刑级与经历|Prison.Begin、Practise、Swapped 和 Check 记录结果。身份 ID 对应 Rank；增加身份须先获玩法语义批准，之后同步目录、作息视图和履历翻译。仅使用 PrisonDay，时间表从 MapCatalog 的 PrisonSettings 构造。|
|航行设备|在 ArchiveCatalog 的 Device 配置说明，在 AnnalsSetup 绑定展示网格或复用 SpaceCleaningModel。地图由 B 向 A、C、D 三个真实出口展开，展示拓扑及位置提示，不作精确导航。模拟器每次用独立 SpaceAirSupply 和 AirRate 演算 3 秒，按联机单漏点和固定污染权重。|
|成就|在 medals 末尾追加，不插入或重排旧序号。在 Record 或 Finish 加条件，复用 Medal 去重。跨局条件查 Data.Sum，禁止依赖已裁剪的日志。|
|后续教学|用 ArchiveCatalog.Find(id) 取 title、body、hint，查阅不调用 Grant。可把已验证的成功回执用于教学推进。局内手册只复用资料和排版，不挂载准备房镜头控制，也不要把客户端预览当作成功。|

## 运行路径

- ToiletLobby.Start 对 LobbySpawnPoint 的四个槽位执行 Install。ToiletRollInteraction.Mount 以真实马桶为基点，x 偏移 −0.79 m、高度 1.08 m、z 偏移 0.72 m。墙面 z=23，卷轴距墙 0.108 m。使用触发盒，仅注册 InteractableComponent，不注册普通 Item 或 NetworkObject。仅直指卷纸时，LobbyCompartmentPanel 让出该射线。移动隔间时同步检查墙距、视角与水面优先级。
- ArchiveController 保存相机变换、FOV、Brain、光标和控制状态。开合秒数见 OpenSeconds、CloseSeconds。Paper 分文件负责移动、虚拟行和纹理，Pages 负责目录、详情、印章与按键图示，Interactive 负责作息、舱图、演算和履历。Header 可视半径 50 设计单位，物理半径见 ToiletRollInteraction.Radius，旋转以位移除半径计算。参数 First、Pitch、Height 控制首页、每格高度和阅读窗。模型只复制 Mesh、材质和烘焙的角色外观。图标使用 ItemIcons.Print，详情共用一个 600² 预览目标。关闭释放纹理、预览灯光和相机。
- ArchiveTracker 在三张实际对局场景随 Playground 建立。Item.Pickup、PalaceItem.Use、Turtle、任务 Apply、清洁完成、维修完成、Prison 系列、Toilet.Sit、SpaceWaste.SuctionPiece、SpaceWallRepair、NeedsSync 救援、SpaceAirSupply 实际产出等提供结果。喷射、危险、生命、屏蔽与结算检查状态边沿。局内提示排队，结算读取本局清单。
- 共享动作通过 ItemSync 的仅服务端发送、仅 Owner 接收 RPC 加递增序列。任务仍按现有的本地分配与执行，联机完成在服务器接受奖励序号后对应回本地 TaskId。未新增客户端授奖请求或服务端账号数据。本地扶手、舱门和任务工具以它们自己的成功操作为准。公共灾害是经历，不能据此领取别人的清洁或救援功劳。联机需要同步更新客户端和服务器。
- 存档为 Application.persistentDataPath/annals.json，v1。entries 稀疏保存 id、pickups、uses、viewed，history 保留 30 局、每局最多 120 条事件，超出后合入 totals。保存本地编号、mute、anchor、position，不触碰 PlayerPrefs。对局约每 10 秒、结算、退出、切场时保存。先写同目录 .tmp，再替换并备份 .bak。加载按主文件、临时文件、备份尝试。新增条目无需重写旧存档；若改变旧 ID 或字段含义，应先扩展 Load 的版本分支并保留旧 ID 映射，补回滚测试。带 version=0 和 entries 的旧数据会补齐 history 和 totals 后迁移到 v1，缺少编号会生成本地编号。遇到更高版本会打开空白只读档案，禁止覆盖原文件。图形化和批处理自动化运行写到测试目录，ArchivePlayTests 另用内存隔离。

## 验收记录

Unity 6000.3.26f1，目标 Win64。以下目录位于项目根目录的 Artifacts 下，测试以 results.xml 为准。

|检查|目录|结果|
|---|---|---|
|python scripts/unity.py annals|20261228T081459Z-f0065c-annals|生成成功|
|python scripts/unity.py test-editmode|20261228T082816Z-279670-test-editmode|146/146 通过，含存档恢复、迁移与版本保护|
|扩展 PlayMode|20261228T081640Z-d28bfa-test-playmode|76/79 通过，隔间瞄准、眩晕位移、污物压力未过|
|隔离复测|20261228T082326Z-994cc9-test-playmode|14/15 通过，隔间测试改到帧末瞄准，保留独立真实输入测试。眩晕位移通过。AFloorOfTrailsStaysPlayable 从 11.9 ms 到 32.9 ms，增量 20.95 ms，超过原门槛 12 ms。缺少改动前对照，原因未定|
|图形化 PlayMode|20261228T082548Z-dae99e-test-playmode|13/13 通过。PowerShell 设置 $env:UNITY_GAME_VIEW='1' 后运行 python scripts/unity.py test-playmode --test-filter ArchivePlayTests。先关闭同工程的 Editor|
|脚本与项目检查|python -m unittest discover -s scripts/tests 和 python scripts/check.py --require-generated|脚本测试 51/51，生成资源检查通过|

已查看图形化目录中 25 张 PNG。01–05 为隔间、提示、目录、卷动和皇家目录，06 为三个模型，07 为手册、履历、舱图、登记表、任务、作息、模拟器与工具，08–10 为成就、局内通知及结算。size 系列核对目录在 1280×720、1600×900、1920×1080、2560×1440、1920×1200、2520×1080 的布局。其他页面未逐一遍历六种尺寸。模型截图在隔离测试档案中预置发现状态，不能据此认定正式服务器已验证每个解锁条件。

本地 NGO 房主测试覆盖开始和离房，未实测多机断网、正式服务器、独立构建或长时间内存曲线。设备动画为操作示意，舱室图按连接关系呈现。实景教学已通过[卷纸画卷](TUTORIAL.md)接入，局内 Esc 手册尚未接入。监狱入座统计含无争夺的入座，判断主动挤人请查单局日志。游戏原有压力测试未放宽。