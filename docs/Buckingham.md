# Buckingham Palace

## 进入与走查

在换装准备房选择 Buckingham Palace，再按原流程冲水确认。原场景路径、目录项索引、规则资源与场景 GUID 保留。选图名已更新，内部仍用 Palace。没有合并 Gallery。

入口层地面为 0 m，两条楼梯各 12 级，每级高 0.15 m，进深 0.30 m，通向 1.80 m 的上层。东西两翼从侧廊进入。沿北侧横廊从西到东依次到达正式餐厅、舞厅和御座厅，继续向北到达音乐室、冬季花园和小礼拜堂。两翼南端是储藏、餐具、洗衣和员工空间。基础坐标网格为 1 m，墙厚 0.24 m，地图范围 X 为 −29 至 29 m，Z 为 0 至 50 m。

参考图用于组织轴线与分区。为保留原有检修夹层、单入口和设施联动，卫生间、浴室和厨房继续使用原来的位置和管路。33 个区域计入走廊，不等于 33 个独立房间。钢琴、温室盆栽、华盖等用于陈设。没有增加演奏、种植或新的任务目标。

## 2026-12-15 弧顶和黏土表面

舞厅高度参考 [白金汉宫国宴场地尺寸](https://egyankosh.ac.in/bitstream/123456789/110473/1/Unit-4.pdf#page=24)。现有平面、楼梯标高、吊灯维修点和人物尺度保持不变。除舞厅高度外，各处尺寸按游戏中的跨度与视角设计，参考照片用于构图、形体和配色。

| 区域 | 地面到顶心的设计高度 |
| --- | --- |
| 舞厅 | 13.5 m |
| 正式餐厅、御座厅 | 9.6 m |
| 入口大厅、中央会客厅 | 9.0 m |
| 音乐室、小礼拜堂 | 8.6 m |
| 寝宫、冬季花园 | 7.4 m |
| 图书室、餐厅 | 7.0 m |
| 客房、次卧 | 6.6 m |
| 走廊、卫浴、后勤 | 5.4 m |

舞厅、音乐室、小礼拜堂和中央会客厅使用 FanDome，其他区域用 CovedVault 从墙面弧形过渡至顶心。Ceiling 为顶部封板，Vault 下的拱面网格承担曲面碰撞。PalaceTests 从地面分别向顶心和边缘发射射线，检查 33 个区域的实际高差。观展人眼睛相对起拱处定位。灯具延长吊杆，维修点沿用原始安装高度。

Blender 的 palace_vault.py 生成两种拱顶、人物和风景浮雕、王冠门饰、窗幔及吊灯垂饰。PalaceClay.cs 生成可平铺的软陶底色、微表面法线、木地板、石材和花毯图案。墙面分区用酒红、象牙色、蓝灰与灰绿。截图位于 Artifacts/PalacePreview，建议先看 ballroom、state-dining、royal-suite 和 dome。

本轮视觉调整的 Semantic-Diff 为 none。下方 changed 声明覆盖该分支此前已获批准的双弧梯和取物规则。

## 取物走查

角色美术尺度取自 character_studies.py 的 Balanced 2.00 m。现有 Player 站立碰撞高度 2.05 m，眼高 1.65 m。触及上限来自 CharacterProfile。桌面约 0.89 m、座面约 0.59 m。走上双梯后回身看南墙，伸手触及珐琅拉手，按现有短点选择流程取杯。物品离开原位后可转交。

| 上层局部高度 | 世界 X | 取用方法 |
|---|---|---|
| 2.15 m | −6 | 高人专属 |
| 0.31 m | −0.64 | 矮人下蹲 |
| 0.46 m | 0.91 | 均衡型等下蹲 |
| 2.09 m | 6 | 高人直接取，均衡型搬来东侧 0.18 m 脚凳并站上去 |

搬动正式餐桌会使桌上小件失去支撑。单人由本机计算下落，联网时由服务器计算桌面物件的下落并通过原 ItemSnapshot 发布。手持小件使用原投掷路径。大型家具和脚凳按可达空地放置。门柜按铰链运动，固定装置仅移动活动部件。冲水按钮响应共享冲水次数，花瓶在手中做衰减摆动。

## 资源与复现

- 原模块源文件为 ArtSource/Palace.blend。新增模块源文件为 ArtSource/Buckingham.blend。Unity 场景负责最终组装。
- 本地工具使用 MCP Python SDK 2.x 的 stdio 传输，只暴露 export_palace。将环境变量 BLENDER 指向 Blender 4.5 可执行文件，运行 `uv run --with "mcp>=2,<3" python scripts/blender/palace_mcp.py`。新模块以米制作，Blender Z 向上，导出 FBX Y 向上。复用项目材质和贴图。
- 使用工程指定 Unity 版本，保存并关闭同一工程 GUI 后运行 `python scripts/unity.py palace`。仅在已有场景改动已妥善保存时重建。Unity API 将重建场景、预制体和检修网格。预览图在 Artifacts/PalacePreview 下，生成时位于检修切割之前。
- PalaceLighting 只在当前地图启用单独的 URP 配置，离开后恢复。静态家具附加柔和接触阴影，可移动物品由投影灯照明。
- 运行 `python scripts/unity.py test-playmode --test-filter Palace` 检查动作、碰撞、可达性、管路、选图和 Host 相关回归。单进程 Host 测试不能替代双设备验证。

## Semantic Diff

```text
Semantic-Diff: changed

Added:
- none

Changed:
- NatureCalls/Content/Map/Palace

Removed:
- none

Reason:
- 选图显示 Buckingham Palace。原三梯替换为双弧梯，增加按体型与姿态区分的取物空间及动作、重力反馈。

Human Approval:
- Codex 会话 01a274fb-217e-76e2-a126-9a47e0db09c1，2026-12-14 用户要求完整 Buckingham Palace、三体型取物与道具动作，并选择“按图改为双弧梯，替换原三梯规则”。
```

任务 HEAD 与 origin/dev 均为 93a1aefcf308a789e0ac7a1a152461b285761764，origin/main 为 e43122a22c61623e57930c34932912bbcdca4a9a。开始时已同步 dev，上次确认后无 Glossary 文本变化。
