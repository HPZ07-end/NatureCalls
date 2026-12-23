# Prison 监狱的一天

在联机大厅选择「监狱」，支持 2–4 人。单人用 Unity 6000.3.26f1 打开 [Prison.unity](../Assets/Scenes/Prison.unity) 直接 Play，或在准备房选离线测试。单人开局是终身监禁，按 1、2、3 随时换成拘役、终身监禁、死刑犯；联机时身份随机分配，不能这样换。语义见 [Glossary](../GLOSSARY.md#2026-12-23-监狱的一天)，规则的理由和试玩记录见[设计](design/prison-day.md)。2026-12-23 起取代原来的越狱玩法。

## 玩一局

四个人抢两个坑，490 秒后熄灯，按个人剩余面积从少到多排名。拉在坑里、桶里不算，拉在别处算。熄灯时已经能拉却没拉的，拉在床上。

左上手记是时间表，红字写着现在该做什么，黄色标记指向要去的地方；J 收起，退格键开关标记。顶部圆钟上的铃铛是每次查人的时刻，钟下是当前这一段还剩多久，再下面是广播。右上地图显示犯人、身份和每滩屎，地道挖通后才画出来。

| 时间 | 段 | 要做什么 |
| --- | --- | --- |
| 0:00 | 起床点名 | 19.5 秒查人：终身监禁站自家黄线，拘役去岗亭前。死刑犯锁着 |
| 0:30 | 放茅 | 厕所开放 |
| 2:30 | 劳务 | 厕所只准拘役进。终身监禁空手按住 F 刮一滩干屎，自己的也行。47 秒后验收 |
| 3:20 | 放茅 | 按交差先后放人 |
| 5:20 | 劳务 | 同上 |
| 6:10 | 最后放茅 | 54 秒后查拘役和公共区域，8:10 熄灯 |

查人不在位，或在探照灯下拉，会被押回牢房关 15 秒。

| | 能做什么 | 别人的湿屎 |
| --- | --- | --- |
| 拘役 | 随时进厕所；对着拿拖把的人按 E 夺走 | 过不去 |
| 终身监禁 | 有便意且比坑上的人满时，对着坑按 E 把他挤下来（他还没开始拉） | 能踩，每次给自己加 0.3 m² 脚印 |
| 死刑犯 | 端走便桶、拉绳、挖地道 | 随便踩 |

- **坑**：C 坐下和排便，E 冲水，随时能冲。只冲走最上面一份，其余喷回地面；3 份时冲水会堵，第 4 份爆炸并堵住。堵了用洗衣房的疏通器。坐 15 秒没拉，或拉完 15 秒不走，会被哨子赶下来，10 秒内不能再坐。
- **便桶**：在死囚室里角。谁都能对着它蹲下拉，第 4 份爆炸。只有死刑犯能按 E 端起，按 F 倒掉，也只有他知道里面有几份。
- **拉绳**：在死囚室后墙窗边。死刑犯锁着时或劳务时按 E，二号坑立刻堵住；坐在上面还没拉完的人和他换身份。
- **地道**：死刑犯对着死囚室里侧那块松墙按住 E，每次 2 秒，共 10 次，进度留着。挖通后谁都能蹲着走，通到两个坑之间。下一次查人必定填掉，死刑犯在 10 秒内按 1 或 2 供出一个终身监禁，两人换身份。
- **拖把**：全监一把，在洗衣房。只能拖走廊和厕所地上别人的湿屎，拖完剩一半并当场变干。终身监禁和死刑犯拖地能减掉自己干屎的一部分，拘役不减。
- **换拘役**：每次查人时，公共区域湿屎合计最多且到 1.0 m² 的人和拘役换。没人够的话，拘役这段时间没拖过地，就和第一个交差的终身监禁换。

长按 Q 一秒退出。结算按 Enter 或点按钮回准备房。

## 地图配置与同步

[Prison.asset](../Assets/Map/Rules/Prison.asset) 启用 Gait、OverviewCamera、Full、Network、PlayerPush 和 Round = Prison。Inspector 的 Prison Settings 调整每段时长、查人时刻、面积门槛、碰撞和三种体型。NeedsRateScale 和 Walk Speed Scale 都是 1，即各地图共用的基准；宫殿自 2026-12-23 起步行是基准的 2 倍，监狱没有跟着改。监狱不使用「拉在外面更容易稀」的加成。瘦猴、老油条、大块头对应 Swift、Balanced、Tall，推力暂按 0.7 / 1 / 1.5。

| GaitDifficulty | 相邻步间隔绝对差或相对差满足其一即稳定 | 失衡增量系数 |
| --- | --- | --- |
| 0 | 125 ms 或 31.25% | 0 |
| 1 | 100 ms 或 25% | 1 |
| 2（监狱） | 75 ms 或 18.75% | 2 |

从第三次有效交替起步开始比较。超过两项容错时，相对差超过阈值的部分乘 40、难度和环境、体型倍率，每步最多 30。湿地和推车分别乘 1.5。

规则在 [PrisonDay](../Assets/Core/GameFlow/PrisonDay.cs)，不依赖 Unity，由服务器推进。场景部分是 `Prison` 的三个文件：`Prison.cs` 管牢房、门、点名和押送，`Prison.Waste.cs` 管坑、便桶、拖把和过路，`Prison.Shared.cs` 把时间、身份、地道和广播同步给客户端。客户端按时间自己推算当前是哪一段。各项操作走 Facilities 已有的请求，供人走 PrisonSync。

PrisonHud 和宫殿共用 [HudKit](../Assets/Modules/Hud/HudKit.cs) 里的手记纸、圆钟、结算卡和位置标记，位置和按键也相同。VersusHud 只保留身体面板和边缘信号。

## 重建美术

从项目根目录运行。贴图脚本使用 Pillow 和 numpy，本次使用 Pillow 13 和 numpy 2.5 系列。所有图形均由项目脚本生成，没有引入外部贴图库。用本机 Blender 5.3.0 生成，单进程、两个渲染线程。

```sh
python3 scripts/blender/prison_textures.py
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -t 2 --python-exit-code 1 \
  --python scripts/blender/prison_art.py -- "$PWD" --preview
```

- [Prison.blend](../ArtSource/Prison.blend) 保存 26 个同名集合。FBX 在移动模块到源文件展示位置前导出，保留局部原点。贴图通过相对路径引用，移动源文件时保留目录结构。
- [Models](../Assets/Art/Prison/Models) 包含墙、地面、栅门、海报、墙块及破口、上下铺、床垫、卫浴、清洁工具、岗亭设备、灯具、围网、管道与格栅。FBX 以材质名连接 [Textures](../Assets/Art/Prison/Textures) 下的十张环境图及 Unity 色值。
- 可省略 `--preview`。启用时额外渲染 `Artifacts/PrisonPreview/blender-{layout,corridor,cell}.png`。三张图用于检查模块、比例和美术气氛。Blender 图仍是旧布置（含已停用的海报、围网和排污管），现在的布局只看 Unity 生成器的预览图。

## Unity 重建与验证

保存关闭 GUI 后按顺序运行。prison 需要图形设备来渲染预览。

```sh
python3 scripts/unity.py prison
python3 scripts/unity.py validate
python3 scripts/unity.py --test-filter PrisonTests test-editmode
python3 scripts/unity.py --test-filter "PrisonGameplayTests|PrisonSceneTests" test-playmode
```

[PrisonBuilder](../Assets/Editor/PrisonBuilder.cs) 也可从菜单 NatureCalls/Build Prison 调用。它会覆盖 `Assets/Art/Prison/{Materials,Prefabs,Uniform}` 和 `Assets/Scenes/Prison.unity`，保留已有 Prison Settings，并以 5 厘米间隔检查各条路线的净空和地面。预览图写到 `Artifacts/PrisonPreview/`：`unity-{layout,corridor,cell,latrine,death,rope,laundry,post,chase}.png`；玩法测试另存 `gameplay-*.png`，可直接看界面。最近一次结果见[开发状态](DEVELOPMENT_STATUS.md)。

## 布局与挂点

单位为米，Y 向上，走廊沿 +Z 从岗亭通到厕所，净宽 1.6、长 12，室内高 2.4。所有路径从场景根开始，生成器和 [PlayMode 测试](../Assets/Tests/PlayMode/PrisonSceneTests.cs) 使用相同名称。

- `Cell_1`（+X，z 5.1）、`Cell_2`（−X，z 5.1）、`Cell_3`（+X，z 7.54）是普通牢房，`Cell_4`（+X，z 9.98）是死囚室。各有 Door、RollCallLine、Mattress 和 Bounds，门上的 PrisonGate 开关碰撞和门扇。−X 侧 z 7.54 的牢房锁着不用。`Spawn_1` 至 `Spawn_4` 与牢房同号。
- `Cell_4` 另有 DigWall（松墙，Intact 和 Broken 两态）、Rope 和 Chamber pot。
- `Latrine` 有 Squat_1（x −1.5）、Squat_2（x 0.5）、Shower、Gate（门洞 1.1 米）和 Hole（地道出口，在两坑之间）。锁门时按人判断能否通过。
- `Laundry` 有 Tools-Mop 和 Tools-DrainAuger。`GuardBooth` 有 Searchlight、Speaker 和 Post（拘役交差处）。`Lights` 有 Fluorescent_1 至 5。
- `Chase` 是地道，从死囚室东墙绕到厕所后墙，净宽 0.8、高 1.3，只能蹲着走。Bounds 有两个 BoxCollider。
- 放风场、排污主管、牢房马桶和凿墙入口已从场景移除，模型仍留在 Models 里。

## 囚服资源

[Uniform](../Assets/Art/Prison/Uniform) 下已有 Swift、Balanced、Tall 三张 512 × 512 PNG。生成器已分别产出同名 URP 材质与网格副本。原 Characters-*-CoatSlots.asset 将原图集左下色块分配给槽 1，裤子等仍在槽 0。囚服副本按原色块及体型高度重新分配衣裤三角形，保留骨骼绑定，并拆开正背面共用的顶点。正面投影占左半幅，背面占右半幅。实际接缝、编号朝向与动画形变仍须在 Unity 查看。

编号底片为 PNG 左上原点、包含边界的 x=141…188、y=178…198。建议文字写入 x=144…185、y=181…195。按 Unity 左下原点换算，安全区域的 UV 边界为 (144/512, 316/512) 到 (186/512, 331/512)。每名玩家使用独立的编号贴图或覆盖层，避免改共享资源。

Uniform 在衣物和手臂网格拆分前替换所选体型网格，保留槽 0，槽 1 使用独立编号贴图。当前每间房分配一人，床号固定为 1，换身份不换编号。切换体型或卸载时恢复原始网格、材质和属性块。准备房仍按玩家所选颜色显示。

Semantic-Diff: changed，见 [GLOSSARY](../GLOSSARY.md)。
