# NatureCalls Agent 入口

- [GLOSSARY.md](GLOSSARY.md) 是最高且唯一的项目语义权威。Human-visible information ⊆ Agent-visible information；人类定义并批准语义，Agent 维护实现、测试、技术文档和进度。
- 开始任务先识别涉及的概念路径及子树，读取相关人类文档。不得擅自增加、删除、重命名或改变语义；未知机制先提交 Proposed Change 讨论，不写入权威树。发现冲突立即报告并请求人类决定。
- 一个职责一个标准名称；先搜索既有词汇，不建立同义体系。兼容代码标 `legacy`/`compat` 并记录替代项及删除阶段。架构报告说明采用与移除的名称。
- 强制遵循 [CONTRIBUTING](docs/CONTRIBUTING.md)（分支、PR、Review、Semantic Diff、同步）、[IMPLEMENTATION](docs/IMPLEMENTATION.md)、[TESTING](docs/TESTING.md)。开始任务和集成前 fetch 公共分支、记录 Commit、检查自上次同步以来的 Glossary 变化；无可靠记录则重读全文。
- 每次任务产出 Semantic Diff；每个进入 `dev`/`main` 的 PR 即使无语义变化也声明 `none`，并检查代码是否实际引入新领域语义。语义审批不等于普通 Review，合并记录须可追溯。不得自行伪造 Review 或绕过保护。
- 当前为 Stage 1 + 已获明确授权的 M1 联机 Playground，见 [ROADMAP](docs/ROADMAP.md)。M1 允许 URP、Input System、NGO、MPS/Relay、Cinemachine 3 和 Multiplayer Play Mode；不主动做 Stage 2/3 或完整 Gameplay；准确更新 [DEVELOPMENT_STATUS](docs/DEVELOPMENT_STATUS.md)。
- 每次修改都必须核对游戏内收藏页《厕纸上的文明史》（见 [ANNALS](docs/ANNALS.md)）。凡涉及玩家身份、目标、玩法、按键、数值、任务、物品、设施、事件、成就或其他玩家可见内容的增删改，必须在同一任务中同步更新受影响的教学、问答、图鉴和履历，并核对与游戏实际表现一致。仅更新文档不算完成。
- 收藏页只按原格式增删或修订内容。保留现有章节顺序、栏目划分、条目模板、卷纸布局、全局手写字体 `HandwritingFont.Shared`、各章口吻和交互方式。任务与物品分栏，沿用玩家视角的问答和编号步骤。不得自行改版；原格式无法容纳时先提交 Proposed Change，请人类决定。交付时说明同步了哪些栏目，或说明本次修改为何不影响收藏页。
- Unity 以 `ProjectSettings/ProjectVersion.txt` 为准；保留资源、场景、GUID 与 `.meta`，通过 Unity API 修改序列化资源。Core 禁止 UnityEngine/UnityEditor；MonoBehaviour 连接场景、输入和表现。
- GUI 与 batchmode 不得并行打开同一工程；先保存关闭 GUI，不强行结束 Editor。`Temp/UnityLockfile` 只在没有 Unity 进程、也没有进程打开该文件时视为异常退出的残留，由 `scripts/unity.py` 记录后清理（用户 2026-11-25 批准）；有进程持有时一律停下，不手动删锁。登录、许可和管理员授权由用户完成。
- 命令只是尝试，依观察到的文件、日志或 UI 验证结果再执行依赖操作。报告区分未执行、失败、通过；脚本单测不能冒充 Unity 测试。不提交缓存、产物、密钥、许可和个人路径；不强推、不丢弃改动或未经授权改写历史。
- 课程报告及提交材料：应弈劼，学号 2024012833。
