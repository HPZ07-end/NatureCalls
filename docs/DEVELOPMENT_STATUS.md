# 当前开发状态

2026-12-14，`feat/prison-gameplay`，美术基线 `3af3ff3`，公共分支 `origin/dev` 为 `75a02f6`，`origin/main` 为 `e43122a`。范围为 Stage 1 与获批 M1，语义变更见 [Glossary](../GLOSSARY.md) 的 PC-1、PC-6 和 Prison。尚未推送、合并或部署。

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

## 模块重构基线验证（9ddfe95）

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
