后续 2026-12-03 已继续接入 Palace 道具动作、如厕冲水和镜面持物；最新范围见 [道具动作](PROP_ACTIONS.md)。以下保留维修第一轮的历史范围与验证。

# 通用维修点实现与接入

领域语义、宫殿十一区域完整 I/D/S 分类仅以 [GLOSSARY](../GLOSSARY.md) 为准。本文件说明第一轮已实现范围，不把类别标记等同于全部物件已可操作。

## 已实现的流程

`Facility/RepairPoint` 是独立维修状态和计时来源。它实现既有 `IInteractable`、`IInteractableProvider`、`ISharedFacilityState`、`ISharedFacilityAuthority`，复用 `InteractionRegistry → PlayerInput.TryInteract → FacilitySync.RequestInteract → Facilities.PerformShared`，没有新增 Interactable/InteractionController 同义体系。`RepairState`、工具类型和方式枚举与 `RepairConfig` 放在同一配置源文件中。

`RepairConfig` 是共享 ScriptableObject：动作字幕、工具、时长、方式、距离。安装/清理/替换用于配置与扩展，不另建三套状态机。重复运行生成命令保留已有配置的 Inspector 调整。每点具有 Normal/Broken/Repairing、0–1 进度、维修者和成功次数；成功回到 Normal，触发服务器/离线 `Completed` 与 `Repaired`，不引入永久 Repaired 状态。

按 E 一次开始；无工具或工具错误拒绝，并显示所需工具。维修过程中服务器持续校验距离、工具、如厕/呕吐和存活对象；失效回到 Broken 并清零进度。另一个请求不能夺取正在维修的点；断开连接由 `ReleaseOwner` 取消。客户端不能调用 Advance/Break/Interrupt 修改权威状态。观众系统以后在服务器调用 `Interrupt()`；没有新增观众 AI、出现规则、随机故障调度或任务目标。

`RepairManager` 只投影本场景各点已同步的成功计数与剩余故障，不另建任务框架。外部任务系统应订阅 Completed，不按持续 Normal 帧数重复计数。场景卸载即清空本局投影。

## Palace 第一轮资产

`Assets/Prefabs/Repair/Faucet.prefab` 包含独立水龙头模型、Collider/交互位置、维修点、漏水线效果和短时绿色完成效果。当前工程没有启用粒子模块，沿用已有 LineRenderer 表现水流；正常/故障/完成对象均可在 Inspector 替换。水龙头故障时绑定 Sink.IsBroken，维修后恢复既有洗手/水桶接水入口。厕所内一处水龙头初始故障，其余点初始正常，避免整张地图初始损坏导致既有干净值系统立即结束对局。

WC 的 Toilet 下有 FlushHandlePoint、DrainPipePoint、WaterTankPoint，分别引用 5 秒扳手、8 秒疏通器、5 秒扳手配置。独立状态互不覆盖；还有故障点时马桶的整体 IsBroken 保持为 true。这里复制的是维修点和可用性绑定；Palace 马桶的完整如厕/冲水美术接线和正式管路拓扑不属于本轮完成项，原 Map2 分步关阀维修保持原实现。

各吊灯绑定已有 Light：故障关闭光源，修好恢复，配置为螺丝刀 6 秒。壁炉绑定新增占位火光：故障熄灭，维修恢复。壁炉的扳手/5 秒为可编辑的技术占位，正式维修动作和火焰美术待细化。高处维修点仍遵守距离限制，未增加远程维修或新的登高工具。

WC 南侧附近放置可拾取的扳手、疏通器、螺丝刀，复用原 Item 单件手持、E 拾取与 R 丢掷；螺丝刀是暂用立方体模型。`RepairProgressUI` 展示当前维修者的进度、工具提示及全队成功/剩余计数，视线转开仍保留本人的维修条。

现有美术模块增加 `PropClassification` 标签。I 与 D 为两个独立布尔值，均为 false 时为 S；仅 D 的维修入口不代表正常态也可操作。完整图鉴已经记录到 Glossary，未出现的雕像、迎宾桌、首饰盒等没有凭空补模。大量 I 对象的具体动作（沙发、床、挂画等）仍需定义；本轮不把它们统一变成可搬起的 Item。大量 D 对象的故障表现和配置也未逐件制作。

## 兼容与扩展

采用 RepairPoint、RepairConfig、RepairManager、RepairProgressUI、PropClassification；保留 InteractionRegistry、FacilitySync、Facilities 等标准名称。旧 Breakable/RepairTools 为 legacy 路径，继续服务已有地图；本轮没有擅自迁移 Map2、Gallery 的已验收流程。后续在逐对象验证后用 RepairPoint 替代旧即时修复入口，再删除旧实现，不存在本轮已完成移除的名称。

同一场景对象下添加多个 RepairPoint，给每点独立 Collider 与配置；水设施绑定 AffectedSink/AffectedToilet，灯和其他表现绑定 FunctionTargets，复杂恢复动作通过 Repaired UnityEvent 接线。故障不需要复制整个对象或为每个状态创建 Prefab。通过 Break() 的外部故障触发需要在服务器执行。

网络每点三个共享条目：状态+维修者、量化进度、成功次数。服务器每 0.1 秒调用已有 PublishShared，只发布变化值。此修改不增加玩家拥有的权威状态；迟到端通过相同设施表获得当前状态。

## 生成与验证

先保存并关闭同工程 Unity GUI，再运行 `py -3 scripts/unity.py palace-repairs`，通过 Unity API 增量更新原 Palace 场景，保留原对象、场景与已有配置/Prefab GUID。完整 `palace` 生成入口也调用相同接线。不要手改 YAML。

任务起点 `e11e7d3901177d0c343019ab0ffc51f66a7eee64`，起始公共 `origin/dev` 为 `27ff40dfd8b5591e3b56886e74264cf883e64497`；提交时公共分支已通过 PR #60 集成原 Gallery/Palace 美术，最终核对并确认 `f841078b583527f33728e015b9bb89b3c9590e4a`，其 Glossary 与本任务继承的美术基线一致，无新增语义冲突，分支 `feat/palace-repair-points`。Windows x86_64，Unity 6000.3.26f1。

场景生成与 Validate 通过：`Artifacts/20261202T171811Z-818e25-palace-repairs/`。PlayMode 首轮 4/6：全场初始故障导致 Host 立刻结束、楼顶射线命中维修触发器；修正后第二轮 5/6，剩余失败为旧测试把漏水 LineRenderer 也当路线标记。改为只禁止维修效果以外的线后，最终专项 7/7 通过：`Artifacts/20261202T171950Z-a401ab-test-playmode/`。

覆盖水龙头真实 TryInteract 入口、无工具拒绝、进度、独占、外部打断、重试、工具丢失、离开、断线释放、恢复供水标志和只计一次完成；马桶独立点与客户端只读快照；Palace 门两侧、三梯和两条路线；LAN Host 真实拾取/维修 RPC、服务器计时、共享完成计数及原选图回归。ProjectTests EditMode 6/6：`Artifacts/20261202T172127Z-b13f5c-test-editmode/`。均检查 XML 与进程退出码。

扩展回归最终 10/10 通过：`Artifacts/20261202T172502Z-a94bf4-test-playmode/`，增加旧门/卷纸、管路累计共享和 Gallery 阀门/水桶。前一轮扩展 8/10，原 Palace 单场景测试未清理导致后续旧地图的叠加加载误选设施；为 PalaceTests 和 RepairPointTests 增加 UnityTearDown 后全部通过。Python 48/48；仓库检查仅报告任务前已有 `work/pr50-merge/` 嵌套目录被当作缺失文件，未改该目录或检查器。`git diff --check` 通过。

不以单进程 Host 代替真实第二客户端/专用服务器进程验收。本轮未执行构建、部署、真实键鼠、双设备联机、观众 AI 或全部图鉴道具交互。

## 本轮 Semantic Diff

Semantic-Diff: changed

Added:
- NatureCalls/Gameplay/Facility/RepairPoint

Changed:
- NatureCalls/Content/Map/Palace

Removed:
- none

Reason:
- 按用户提供的宫殿图鉴分类及维修点状态机，以水龙头先跑通配置、工具、独立点、进度、效果与服务器独占，再接入马桶、吊灯和壁炉。

Human Approval:
- 2026-12-03 本会话用户提供完整 I/D/S 分类，并明确要求一个对象加多个独立 RepairPoint、三态状态机、ScriptableObject 配置、水龙头先行和服务器统一管理。