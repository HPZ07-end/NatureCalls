# Prison 美术与场景

以 [Glossary](../GLOSSARY.md) 和 [监狱设计](design/prison.md) 为依据。已合入模块化分支 `9ddfe95`。使用 Unity 6000.3.26f1 打开 [Prison.unity](../Assets/Scenes/Prison.unity) 即可 Play。当前供离线走查，未登记到 MapCatalog 和构建列表。W / S 选择方向，A / D 交替迈步，左 Ctrl 下蹲，鼠标低头进入俯视。

## 地图配置

[Prison.asset](../Assets/Map/Rules/Prison.asset) 由生成器创建。启用 Gait、OverviewCamera、Clothing、Full 如厕和 Network 供排水，NeedsRateScale 为 3。Round 为 None，关闭身份、便意高峰和随机事件。GaitDifficulty 是无上限的浮点倍率，既有地图均为 1。监狱暂取 2，使不均衡步态的失衡累积倍率高于现有全部地图，仍受单次上限约束。

[Prison](../Assets/Maps/Prison/Prison.cs) 与 Playground 同挂在场景根节点。在大厅目录尚未登记时，Playground.Awake 先解析到 Default，Prison.Awake 再绑定专属 MapRules 并补装网络，早于玩家出生。后续目录直接引用同一个资产时跳过重复安装。配置只选择能力，当前马桶等仍是美术挂点，未实现越狱对局。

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

单位为米，Y 向上，走廊沿 +Z 从岗亭到便坑间。走廊净宽 1.6、长 12，室内高 2.4，实体墙厚 0.24，门楣下缘高 2.28。左右两排牢房各两间，净尺寸 3 × 2.2。含岗亭、放风场及回绕夹层的主体外包约 13 × 19，25 米直管从西侧另行伸出。为保持夹层连续，北段从便坑间后方绕行。岗亭玻璃封闭，灯光、滴水和用于闪烁的灯管均为静态表现。

所有路径从场景根开始。生成代码和 [PlayMode 测试](../Assets/Tests/PlayMode/PrisonSceneTests.cs) 使用相同名称。

- `Spawn_1` 至 `Spawn_4` 按近端右、近端左、远端右、远端左排列。`Cell_<n>` 下有 Toilet、Sink、Door、Poster、DigWall、RollCallLine、Mattress 和 Bounds。下铺 Mattress 留作藏勺子的挂点。Door 的原点在铰链，默认朝牢房内部打开。两侧关闭朝向均为世界 Y 轴 90°。
- Corridor/Drain、Latrine 下的 Squat_1 至 Squat_3、Shower、Drain，GuardBooth 下的 Searchlight 与 Speaker，Laundry 下的 MopCart、Bucket、ToothbrushRack，Lights 下的 Fluorescent_1 至 Fluorescent_5。Searchlight 整组绕 Y 轴旋转。
- Cell、Yard、Chase、Sewer 的 Bounds 均为触发器。Chase/Bounds 同一节点有三个 BoxCollider，分别覆盖 U 形通路三段。Sewer/Exit 在末端格栅前。Sewer/Waste 为独立半透明水面。
- DigWall 与 Sewer/BreakWall 各有 Intact 和 Broken，默认仅启用 Intact。手动检查洞口时另隐藏 Poster。检查器临时切换破口，检查后还原。夹层净宽 0.8、高 1.3。主管内径 0.9，碰撞由 16 个连续切面组成，复用 VentPassage 触发爬姿。

生成检查以 5 厘米间隔扫描胶囊净空和地面支撑。PlayMode 测试核对规则、挂点、初态和各出生点至公共区域的路线。三种体型分别从四个牢房出发，模拟切换破口，通过 GaitDriver 输入交替脚步，使用 Movement.SetCrouching 下蹲。进入夹层后松开 Ctrl，低顶应阻止起身。到达主管入口时，Movement.RefreshVentPosture 允许行走下蹲直接转入爬姿，保护如厕蹲姿。测试验证完整管壁能挡住玩家，破口可通至出口。此过程未直接推动 CharacterController 或强设爬姿。未接入凿墙、砸管、灯光控制或其他交互。

## 囚服资源与后续替换

[Uniform](../Assets/Art/Prison/Uniform) 下已有 Swift、Balanced、Tall 三张 512 × 512 PNG。生成器已分别产出同名 URP 材质与网格副本。原 Characters-*-CoatSlots.asset 将原图集左下色块分配给槽 1，裤子等仍在槽 0。囚服副本按原色块及体型高度重新分配衣裤三角形，保留骨骼绑定，并拆开正背面共用的顶点。正面投影占左半幅，背面占右半幅。实际接缝、编号朝向与动画形变仍须在 Unity 查看。

编号底片为 PNG 左上原点、包含边界的 x=141…188、y=178…198。建议文字写入 x=144…185、y=181…195。按 Unity 左下原点换算，安全区域的 UV 边界为 (144/512, 316/512) 到 (186/512, 331/512)。每名玩家使用独立的编号贴图或覆盖层，避免改共享资源。

后续由玩法任务在 PlayerAppearance 选好体型后取得 OutfitRenderer 对应的 SkinnedMeshRenderer，保存原 sharedMesh、sharedMaterials 和槽 1 属性块。用同体型 Uniform 网格替换 sharedMesh，保留槽 0 的原 Paint 材质，槽 1 改用同体型囚服材质。OutfitCatalog 只提供名称与颜色，ApplyOutfit 通过属性块改槽 1 的 _BaseColor 和 _Color。监狱外观需避免后续换色覆盖，清除该槽染色或设为白色，并同步处理第一人称手臂副本。换体型后重新绑定，离开时恢复原始网格、材质及属性块。本轮未修改或接线这些运行时资源。

Semantic-Diff: none
