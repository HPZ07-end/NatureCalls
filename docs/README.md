# 文档索引

语义唯一权威是根目录 [GLOSSARY](../GLOSSARY.md)；Agent 入口是 [AGENTS](../AGENTS.md)。本目录的技术文档不另建语义。

## 上手与使用

| 文档 | 内容 |
| --- | --- |
| [DEVELOPMENT](DEVELOPMENT.md) | Mac/Windows 安装、首次打开工程、IDE 与阅读代码顺序 |
| [PLAYGROUND](PLAYGROUND.md) | M1 Playground 操作、组件边界、镜头参数、本地双客户端、Relay 配置 |
| [PLAYER](PLAYER.md) | Player Prefab 结构、外观接口与跨场景契约 |
| [Palace 角色操作试玩](design/character-controls.md) | 双脚迈步、下蹲、触碰设施、挥手抛掷与实时忍耐图示 |

## 规范与流程

| 文档 | 内容 |
| --- | --- |
| [CONTRIBUTING](CONTRIBUTING.md) | 分支、提交、PR、Review、Semantic Diff、Glossary 同步 |
| [IMPLEMENTATION](IMPLEMENTATION.md) | 代码与 Unity 资源的实现约束 |
| [TESTING](TESTING.md) | 本地命令、测试覆盖范围、双客户端与平台验收 |
| [RELEASES](RELEASES.md) | 版本号、Tag 与发布步骤 |
| [Lobby 物理流程契约 v1](contracts/lobby-flow-v1.md) | `LOBBY-FLOW-CONTRACT@1.0.0`；大厅流程/状态机、交互与数据契约、文件所有权、占位与测试计划；附[机器可读快照](contracts/lobby-flow-v1.json)和[差距与实现计划](contracts/lobby-flow-v1-gap-plan.md) |

## 架构与进度

| 文档 | 内容 |
| --- | --- |
| [ARCHITECTURE](ARCHITECTURE.md) | 目录与模块职责、依赖流、网络模型 |
| [DEVELOPMENT_STATUS](DEVELOPMENT_STATUS.md) | 当前实际状态（只写现状） |
| [ROADMAP](ROADMAP.md) | 阶段路线与课程截止日 |
| [机制讨论](design/mechanics-brainstorm.md) | 一局推进方式与急迫值重做的讨论记录（非权威，结论进 GLOSSARY） |
| [对抗模式设计稿](design/versus-mode.md) | 1 名捣蛋者对保洁队的完整游戏流（待批准的 Proposed Change） |

## 设计提案

- [宫殿：敲钟喷射与清屎奖励](design/palace-bell.md)：定时敲钟，欠任务的人失控喷射，奖励全换成清理工具；2026-12-23 用户批准并已实现，待双人试玩。
- [监狱的一天](design/prison-day.md)：抢坑、时间表、三种身份、地道与便桶，以及试玩记录
- [监狱：拉稀越狱（已被取代）](design/prison.md)：原合作越狱方案；Claude 设计，Proposed Change，待试玩确认。
- [监狱越狱](PRISON.md) 说明地图生成、玩法、操作和数值配置。
- [玩法模块化提案](design/module-architecture.md)：现状问题（按地图切换的两套玩法、并存实现）、25 个模块划分、步态通用、监狱地图、Palace 改名 Gallery 并合并旧 gallery、迁移顺序；Proposed Change，待批准。
- [Gallery 地上原型](GALLERY.md)（Unity 场景、四间房、Blender 源文件、取物与选图）。
- [Map1 画内世界玩法说明](design/map1-painted-world.md)（四间公厕布局、共用维修区、物件交互、如厕与定稿，Proposed Change）。
- [维修与清理第一版设计初稿](repair-and-cleaning/README.md)：工具与对象分类、清洁与维修流程、交互方案及完成清单；Proposed Change，待批准。
- [人物参数第一版初稿](character-parameters/README.md)：统一参数与矮快型（小孩）、均衡型、高伸型三者差异参数；小孩移动最快、瞄准最稳定；Proposed Change，具体数值待批准。

## 记录与历史（只追加，不改写）

| 文档 | 内容 |
| --- | --- |
| [records/status-log.md](records/status-log.md) | 按日期的开发与回归记录 |
| [跨地图排便玩法与执行计划](records/toileting-2026-12-16.md) | 分段肠道、双栈冲水、面积胜负、UI 分工及分阶段验收（含已确认规则与待定提案） |
| [records/lobby-departure-2026-11-26.md](records/lobby-departure-2026-11-26.md) | 准备房扩容、退出修复、原马桶按钮与吸入转场 |
| [records/setup-2026-10-19.md](records/setup-2026-10-19.md) | 首次环境验收 |
| [records/governance-2026-10-19.md](records/governance-2026-10-19.md) | 治理任务记录与权限观察 |
| [records/m1-2026-10-20.md](records/m1-2026-10-20.md) | M1 验收记录 |
| [history/C3.md](history/C3.md)、[C3.pdf](history/C3.pdf) | 早期设计案转录与原件；非规范，不覆盖 Glossary |

## 放置规则

- 现状、用法和约束写进上面对应的常用文档，并在行为、命令、路径或名称变化时同次更新。
- 带日期的验收结果、逐次变更说明写入 `records/`（追加到 `status-log.md` 或新建 `records/<主题>-<日期>.md`），常用文档只链接，不堆积历史。
- 新文档先确认没有覆盖同一主题的现有文档，并在本索引登记。
