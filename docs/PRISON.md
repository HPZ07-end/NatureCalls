# Prison 美术与场景

以 [Glossary](../GLOSSARY.md) 和 [监狱设计](design/prison.md) 为依据。分支基线为 `9334ee3`，开始时同步的 dev 为 `75a02f6`，main 为 `e43122a`。本轮完成 Blender 源文件、FBX、贴图、Unity 生成器与测试源码。Unity 导入、编译、场景生成和测试尚待执行。没有登记到选图或构建列表，没有新增玩法代码。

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

## 待 Unity 执行

确认机器上其他 Unity 任务已结束，保存关闭 GUI。按顺序分别运行，先查看每条命令的结果再继续。生成需要图形设备，prison action 保留图形模式以渲染预览。

```sh
python3 scripts/unity.py prison
python3 scripts/unity.py validate
python3 scripts/unity.py test-playmode --test-filter PrisonSceneTests
python3 scripts/unity.py test-editmode
```

[PrisonBuilder](../Assets/Editor/PrisonBuilder.cs) 也可从菜单 NatureCalls/Build Prison 调用。目标输出为 `Assets/Art/Prison/{Materials,Prefabs,Uniform}`、`Assets/Scenes/Prison.unity` 和 Unity 自动创建的 meta。生成器会覆盖这些专用资源中的同名文件。检查 `Artifacts/<时间戳>-<action>/summary.json`、`editor.log` 及测试的 `results.xml`。生成 action 沿用脚本的完成回执格式，不能替代单独的 validate。

检查 `Artifacts/PrisonPreview/{layout,corridor,cell,latrine,yard,chase,sewer}.png` 中的明暗、漏光、穿插和朝向。再打开 Prison 场景直接 Play，确认现有 Playground、Player 和本地相机能从第一间牢房开始自由走查。生成后检查版本控制状态，提交生成结果和新增 meta。不要提交 Artifacts、Library 或用户配置。

## 布局与挂点

单位为米，Y 向上，走廊沿 +Z 从岗亭到便坑间。走廊净宽 1.6、长 12，室内高 2.4，实体墙厚 0.24，门楣下缘高 2.28。左右两排牢房各两间，净尺寸 3 × 2.2。含岗亭、放风场及回绕夹层的主体外包约 13 × 19，25 米直管从西侧另行伸出。为保持夹层连续，北段从便坑间后方绕行。岗亭玻璃封闭，灯光、滴水和用于闪烁的灯管均为静态表现。

所有路径从场景根开始。生成代码和 [PlayMode 测试](../Assets/Tests/PlayMode/PrisonSceneTests.cs) 使用相同名称。

- `Spawn_1` 至 `Spawn_4` 按近端右、近端左、远端右、远端左排列。`Cell_<n>` 下有 Toilet、Sink、Door、Poster、DigWall、RollCallLine、Mattress 和 Bounds。下铺 Mattress 留作藏勺子的挂点。Door 的原点在铰链，默认朝牢房内部打开。两侧关闭朝向均为世界 Y 轴 90°。
- Corridor/Drain、Latrine 下的 Squat_1 至 Squat_3、Shower、Drain，GuardBooth 下的 Searchlight 与 Speaker，Laundry 下的 MopCart、Bucket、ToothbrushRack，Lights 下的 Fluorescent_1 至 Fluorescent_5。Searchlight 整组绕 Y 轴旋转。
- Cell、Yard、Chase、Sewer 的 Bounds 均为触发器。Chase/Bounds 同一节点有三个 BoxCollider，分别覆盖 U 形通路三段。Sewer/Exit 在末端格栅前。Sewer/Waste 为独立半透明水面。
- DigWall 与 Sewer/BreakWall 各有 Intact 和 Broken，默认仅启用 Intact。手动检查洞口时另隐藏 Poster。检查器临时切换破口，检查后还原。夹层净宽 0.8、高 1.3。主管内径 0.9，碰撞由 16 个连续切面组成，复用 VentPassage 触发爬姿。

生成检查以 5 厘米间隔扫描角色半径、头部净空和地面支撑。PlayMode 测试分为挂点、公共区域走查和低矮通道。每次只在出生点重置角色。普通行走和爬行调用 Movement.Move。当前非 Palace 场景的 Squatting 会锁住移动，因此夹层测试调用 Posture.Set 后用玩家原有 CharacterController.Move 扫过实际路径。这只能验证蹲姿碰撞，不能证明键盘可蹲行。未接入凿墙、砸管、灯光控制或其他交互。

## 囚服资源与后续替换

[Uniform](../Assets/Art/Prison/Uniform) 下已有 Swift、Balanced、Tall 三张 512 × 512 PNG。生成器将分别产出同名 URP 材质与网格副本。原 Characters-*-CoatSlots.asset 将原图集左下色块分配给槽 1，裤子等仍在槽 0。囚服副本按原色块及体型高度重新分配衣裤三角形，保留骨骼绑定，并拆开正背面共用的顶点。正面投影占左半幅，背面占右半幅。实际接缝、编号朝向与动画形变仍须在 Unity 查看。

编号底片为 PNG 左上原点、包含边界的 x=141…188、y=178…198。建议文字写入 x=144…185、y=181…195。按 Unity 左下原点换算，安全区域的 UV 边界为 (144/512, 316/512) 到 (186/512, 331/512)。每名玩家使用独立的编号贴图或覆盖层，避免改共享资源。

后续由玩法任务在 PlayerAppearance 选好体型后取得 OutfitRenderer 对应的 SkinnedMeshRenderer，保存原 sharedMesh、sharedMaterials 和槽 1 属性块。用同体型 Uniform 网格替换 sharedMesh，保留槽 0 的原 Paint 材质，槽 1 改用同体型囚服材质。OutfitCatalog 只提供名称与颜色，ApplyOutfit 通过属性块改槽 1 的 _BaseColor 和 _Color。监狱外观需避免后续换色覆盖，清除该槽染色或设为白色，并同步处理第一人称手臂副本。换体型后重新绑定，离开时恢复原始网格、材质及属性块。本轮未修改或接线这些运行时资源。

Semantic-Diff: none
