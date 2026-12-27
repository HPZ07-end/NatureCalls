# Prison 监狱越狱

在联机大厅选择「监狱」，支持 2–4 人。单人用 Unity 6000.3.26f1 打开 [Prison.unity](../Assets/Scenes/Prison.unity) 直接 Play。语义见 [Glossary](../GLOSSARY.md)，暂定数值见[设计](design/prison.md)。本轮不涉及 offline edition。

## 玩一局

左上看分段警戒和点名，右上看时间和囚号，右下看越狱进度。右侧肠道鼓包表示已有粪便，弧光跟随蠕动。出口警示越快，便意越强。便意达标后若显示「先脱裤」，同时按住鼠标左右键向下拖。看到「C 可排便」可主动排出底部相连的一段。中央偏上的「剧烈腹痛」提示已满。便意旁的色点对应自己的粪便，倒灌沿用原主颜色。

- 长按 Q 一秒退出回准备房，提前松开取消。左键操作左手，右键操作右手。按住拖动伸手，短点抓放，推车时先按 E 放车再用手。
- WASD 前后左右移动，Ctrl 下蹲，低头进入俯视。每人按出生槽分配同号牢房。全员逃出、8 分钟到时或警戒达到 100 均会结束对局，按个人剩余面积排名。逃出后停在出口观察，结算按 Enter 回准备房。
- 面向床垫 E 取勺，平视海报 E 揭开或贴回，按住 F 凿。基准 1.2 秒一下，墙 40 下，每 5 下生成一份碎石。蹲过破口，沿夹层到主管，自动转爬姿。主管 30 下，打开时溅出屎水。爬到尽头格栅逃出。
- 每 70 秒响铃，广播倒数 10 秒结束时站在自己黄线上。缺席（含逃出者）每人 +20，牢房每份污物或石头 +5，揭开的海报每张 +25，倒灌马桶每个 +10。走廊、便坑间等公共区每份 +3。放风场、夹层和主管不计。警戒不会自行下降。
- 低头对石头按 E 装裤腿，迈步掉一份，放风场内消失。摔倒全部撒出。对马桶按 E 冲一份，堵塞 +30，便量基准 +25。也可移动把石头或粪便踢到地漏。地漏堵满停止收取。
- 面向污物按住 F 用牙刷清洁，洗衣间 E 推车后按住 F 拖地。新鲜普通粪便用牙刷约 6 秒、拖把车约 2 秒，稀便更快。越干越慢，干透后无法刷、拖或踢入地漏。可以清理他人粪便，面积从原主名下扣除。拖把车双手占用，8 次后再拖会抹脏。面向蹲坑或地漏按 E 倒水，别处按 E 放车。
- 使用完整如厕。靠近并看向坑位，C 入座，鼠标双键下拉脱裤，坐稳、脱裤完成且达到便意阈值后再按 C 排便，无需瞄准落点。离开坑位后脱裤按 C 可就地排出。排完仍坐着时，如果双手空着且本座卷纸可拿，右手没有指向其他目标时短点右键取纸。松开再按住持纸手对应的鼠标键，直到提示已擦净。用空着的左手短点空白起身，站稳后按住双键上拖提裤。排便中不能起身，提示起身位置受阻时先让开出口。

## 地图配置与同步

[Prison.asset](../Assets/Map/Rules/Prison.asset) 启用 Gait、OverviewCamera、Clothing、Full、Network、PlayerPush 和 Round = Prison。关闭身份、高峰和随机事件。Inspector 的 Prison Settings 中 Walk Speed Scale 默认 1.2，普通步行基准从 1.9 提到 2.28 米/秒，保留体型和身体状态修正，不改变管道爬行。同处可调整时限、警戒、清洁、碰撞和三种体型。NeedsRateScale = 3 加快肠道生成和蠕动驱动。拉稀概率按原概率乘 1.4，软硬便按比例缩减。瘦猴、老油条、大块头对应 Swift、Balanced、Tall，推力暂按 0.7 / 1 / 1.5。

| GaitDifficulty | 相邻步间隔绝对差或相对差满足其一即稳定 | 失衡增量系数 |
| --- | --- | --- |
| 0 | 125 ms 或 31.25% | 0 |
| 1 | 100 ms 或 25% | 1 |
| 2（监狱） | 75 ms 或 18.75% | 2 |

从第三次有效交替起步开始比较。超过两项容错时，相对差超过阈值的部分乘 40、难度和环境、体型倍率，每步最多 30。湿地和推车分别乘 1.5。

Match 通过 PrisonRules 驱动 Prison。服务器通过玩家 PrisonSync 校验 E 和持续 F 请求。Facilities 发布 ISharedState，碎石随 SharedMesses，马桶和地漏接入 PlumbingNetwork。ProgressPoint 复用计次与破口切换。PrisonHud 从只读 PrisonModel 取数据，负责警戒、点名、时间、越狱进度和结算卡；监狱里 VersusHud 只保留身体面板和边缘信号（布局见 [设计文档 HUD 节](design/prison.md#hud)）。生成器同步目录、构建列表、坑位与玩家预制体，保留已有 Prison Settings。

## 重建美术

从项目根目录运行。贴图脚本使用 Pillow 和 numpy，本次使用 Pillow 13 和 numpy 2.5 系列。所有图形均由项目脚本生成，没有引入外部贴图库。用本机 Blender 5.3.0 生成，单进程、两个渲染线程。

```sh
python3 scripts/blender/prison_textures.py
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -t 2 --python-exit-code 1 \
  --python scripts/blender/prison_art.py -- "$PWD" --preview
```

- [Prison.blend](../ArtSource/Prison.blend) 保存 26 个同名集合。FBX 在移动模块到源文件展示位置前导出，保留局部原点。贴图通过相对路径引用，移动源文件时保留目录结构。
- [Models](../Assets/Art/Prison/Models) 包含墙、地面、栅门、海报、墙块及破口、上下铺、床垫、卫浴、清洁工具、岗亭设备、灯具、围网、管道与格栅。FBX 以材质名连接 [Textures](../Assets/Art/Prison/Textures) 下的十张环境图及 Unity 色值。
- 可省略 `--preview`。启用时额外渲染 `Artifacts/PrisonPreview/blender-{layout,corridor,cell}.png`。俯视图裁切远端排污管。三张图用于检查模块、比例和美术气氛。Blender 用简化布置，放风场入口、岗亭及夹层等细节以 Unity 生成器为准。

## Unity 重建与验证

2026-12-14 在 macOS 完成场景生成与净空扫描、validate、PrisonSceneTests 6/6 及全量 EditMode 90/90。另跑 Map1 风道与 Palace 下蹲回归 2/2。已查看七张 Unity 预览。已核对场景引用全部 26 个 Prefab，18 份材质包括三套囚服。PlayMode 使用自动化步态输入，未进行实体键盘或联机试玩。

确认机器上其他 Unity 任务已结束，保存关闭 GUI。按顺序分别运行，先查看每条命令的结果再继续。生成需要图形设备，prison action 保留图形模式以渲染预览。

```sh
python3 scripts/unity.py prison
python3 scripts/unity.py validate
python3 scripts/unity.py test-playmode --test-filter PrisonSceneTests
python3 scripts/unity.py test-editmode
```

[PrisonBuilder](../Assets/Editor/PrisonBuilder.cs) 也可从菜单 NatureCalls/Build Prison 调用。输出包括 `Assets/Art/Prison/{Materials,Prefabs,Uniform}`、`Assets/Scenes/Prison.unity` 和 Unity 自动创建的 meta。生成器会覆盖这些专用资源中的同名文件。检查 `Artifacts/<时间戳>-<action>/summary.json`、`editor.log` 及测试的 `results.xml`。生成 action 沿用脚本的完成回执格式，不能替代单独的 validate。

检查 `Artifacts/PrisonPreview/unity-{layout,corridor,cell,latrine,yard,chase,sewer}.png` 中的明暗、漏光、穿插和朝向。再打开 Prison 场景直接 Play，确认现有 Playground、Player 和本地相机能从第一间牢房开始自由走查。生成后检查版本控制状态，提交生成结果和新增 meta。不要提交 Artifacts、Library 或用户配置。

## 布局与挂点

单位为米，Y 向上，走廊沿 +Z 从岗亭到便坑间。走廊净宽 1.6、长 12，室内高 2.4，实体墙厚 0.24，门楣下缘高 2.28。左右两排牢房各两间，净尺寸 3 × 2.2。含岗亭、放风场及回绕夹层的主体外包约 13 × 19，25 米直管从西侧另行伸出。为保持夹层连续，北段从便坑间后方绕行。岗亭玻璃封闭，日光灯亮度保持稳定，点名时探照灯仍会扫动。

所有路径从场景根开始。生成代码和 [PlayMode 测试](../Assets/Tests/PlayMode/PrisonSceneTests.cs) 使用相同名称。

- `Spawn_1` 至 `Spawn_4` 按近端右、近端左、远端右、远端左排列。`Cell_<n>` 下有 Toilet、Sink、Door、Poster、DigWall、RollCallLine、Mattress 和 Bounds。下铺 Mattress 留作藏勺子的挂点。Door 的原点在铰链，默认朝牢房内部打开。两侧关闭朝向均为世界 Y 轴 90°。
- Corridor/Drain、Latrine 下的 Squat_1 至 Squat_3、Shower、Drain，GuardBooth 下的 Searchlight 与 Speaker，Laundry 下的 MopCart、Bucket、ToothbrushRack，Lights 下的 Fluorescent_1 至 Fluorescent_5。Searchlight 整组绕 Y 轴旋转。
- Cell、Yard、Chase、Sewer 的 Bounds 均为触发器。Chase/Bounds 同一节点有三个 BoxCollider，分别覆盖 U 形通路三段。Sewer/Exit 在末端格栅前。Sewer/Waste 为独立半透明水面。
- DigWall 与 Sewer/BreakWall 各有 Intact 和 Broken，默认仅启用 Intact。手动检查洞口时另隐藏 Poster。检查器临时切换破口，检查后还原。夹层净宽 0.8、高 1.3。主管内径 0.9，碰撞由 16 个连续切面组成，复用 VentPassage 触发爬姿。

生成检查以 5 厘米间隔扫描胶囊净空和地面支撑。PlayMode 测试核对规则、挂点、初态和各出生点至公共区域的路线。三种体型分别从四个牢房出发，模拟切换破口，通过 GaitDriver 输入交替脚步，使用 Movement.SetCrouching 下蹲。进入夹层后松开 Ctrl，低顶应阻止起身。到达主管入口时，Movement.RefreshVentPosture 允许行走下蹲直接转入爬姿，保护如厕蹲姿。测试验证完整管壁能挡住玩家，破口可通至出口。此过程未直接推动 CharacterController 或强设爬姿。实际交互另见 PrisonGameplayTests。

## 囚服资源

[Uniform](../Assets/Art/Prison/Uniform) 下已有 Swift、Balanced、Tall 三张 512 × 512 PNG。生成器已分别产出同名 URP 材质与网格副本。原 Characters-*-CoatSlots.asset 将原图集左下色块分配给槽 1，裤子等仍在槽 0。囚服副本按原色块及体型高度重新分配衣裤三角形，保留骨骼绑定，并拆开正背面共用的顶点。正面投影占左半幅，背面占右半幅。实际接缝、编号朝向与动画形变仍须在 Unity 查看。

编号底片为 PNG 左上原点、包含边界的 x=141…188、y=178…198。建议文字写入 x=144…185、y=181…195。按 Unity 左下原点换算，安全区域的 UV 边界为 (144/512, 316/512) 到 (186/512, 331/512)。每名玩家使用独立的编号贴图或覆盖层，避免改共享资源。

Uniform 在衣物和手臂网格拆分前替换所选体型网格，保留槽 0，槽 1 使用独立编号贴图。当前每间房分配一人，床号固定为 1。切换体型或卸载时恢复原始网格、材质和属性块。准备房仍按玩家所选颜色显示。

Semantic-Diff: none
