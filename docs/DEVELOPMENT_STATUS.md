# 当前开发状态

2026-12-14，`refactor/modules`，任务基线 `9334ee3`，公共分支 `origin/dev` 为 `75a02f6`，`origin/main` 为 `e43122a`。范围为 Stage 1 与获批 M1，语义变更见 [Glossary](../GLOSSARY.md) 的 PC-1 和 PC-6。尚未推送、合并或部署。

## 地图与运行时

- MapCatalog 按路径选取 MapRules。7 张目录地图、DressingRoom、Default 共 9 份配置均启用 Gait 和低头俯视。Palace 保持原衣物、完整如厕、供排水和专属对局。Map3 启用衣物、入座、自动擦拭并保留对抗与原管路。其他地图沿用简易如厕与原管路。
- PlayerInput 分发 Intent。玩家预制体上的 6 个同步组件分别处理物品、门和设施、如厕、用水、步态、清洁。工具箱在建立物品索引前完成初始化。Match 选择对局规则，Hud 管理显示条件。模块接入和保留的兼容代码见[架构](ARCHITECTURE.md)、[复用指南](REUSE_GUIDE.md)和[名称对照](design/module-architecture.md#名称对照)。
- Map1 双向风道、Map2 竖井与五步维修、Map3 携纸穿过接缝和入座排便有 PlayMode 回归。接缝测试使用步态位移后显式调用触发回调。没有做监狱玩法、地图改名或 Palace 美术与布局修改。基线 248 份脚本的 GUID 均保留。

## 本地验证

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
