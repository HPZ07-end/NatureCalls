# Palace 紧凑布局验收记录

Windows，Unity 6000.3.26f1。原场景基线 2cc0693，复测使用 feat/palace-compact 工作树。PlayMode 按 Palace 筛选，137 项通过，0 项失败或跳过。结果文件在本机 Artifacts/20261222T173258Z-c8b625-test-playmode/results.xml。

## 场景

- 12 室、2 廊，双弧梯、23 个开口。地图范围从 58 × 50 米变为 40 × 33 米。西廊连接皇家套房与服务区，东廊保留检修入口。入口、核心卫浴和楼梯标高不变。小地图覆盖 Z = −5 至 28 米，污迹纹理采用相同偏移。
- 使用原有 68 种预制体引用，重排 1472 个预制体实例。书房的书桌、书柜进入皇家套房，钢琴进入会客厅，王座移到宴会厅。后勤桌架、现有花盆及蕨叶组合成补给区。未新增外部美术资产。8 个新生成的检修切口网格均由场景引用。
- 原场景和新场景分别有 3081、1472 个序列化预制体实例，223、102 个灯光组件和 33、14 个反射探针。以上仅为资源规模对照，未测帧率。
- Unity 检查地面、天花、穹顶、开口、双梯、移动路径、实际地板碰撞及可用材质。两层分别按角色胶囊在 0.25 米网格检查连通性和物件附近的可站立区域。东廊因检修口使用切分碰撞体，随机出生覆盖其余 13 个完整地面。原有单马桶、独立冲水控制及检修口保持绑定，未增加第二、第三套设施。
- 改动前后任务目录文件相同，38 个固定对象、6 个搬放对象和 69 件工具的标识及归属一致，固定对象的 129 条规则、147 个字段及自动变化配置一致。物品平衡表只变更铜镇纸的柜子位置。

## 逐项任务

✓ 代表对应 PalaceTask_*_CompletesAndPassesFiveChecks 通过。脚本将角色定位到操作区，使用实际交互、任务字段和 HUD，验证完成、未完成、错误操作、重置与重复触发。完整路线由独立连通性测试覆盖。目标及每项判定详见[改动前清单](palace-compact-baseline.md)。

任务编号 | 任务 | 关联工具及数量 | 五项检查
---|---|---|---
BA-01 | 清洁马桶| detergent x1, toilet_brush x1 | ✓
BA-03 | 更换厕纸| paper_roll x1 | ✓
BA-04 | 清理地面积水| mop x1 | ✓
BA-05 | 修理水龙头| seal_ring x1, wrench x1 | ✓
BA-06 | 补充洗手液| soap_refill x1 | ✓
BA-07 | 清洁镜子| cloth x1, spray_bottle x1 | ✓
BA-08 | 清理垃圾桶| bag_full x1, new_bag x1 | ✓
BA-09 | 清洁并准备浴缸| bathtub_brush x1, detergent x1 | ✓
KI-01 | 清洗餐具| dish_soap x1, sponge x1 | ✓
KI-02 | 清理灶台| cloth x1, detergent x1, pot x1 | ✓
KI-03 | 补充食材| ingredient_flour x1, ingredient_sugar x1 | ✓
KI-05 | 熄灭炉火| — | ✓
KI-06 | 清理厨房地面| broom x1, cloth x1, mop x1 | ✓
KI-07 | 准备茶水| kettle x1, tea_leaves x1 | ✓
DI-01 | 布置餐桌| cutlery x2, glass x2, napkin x2, plate x2 | ✓
DI-02 | 擦拭餐桌| cloth x1, crockery x1 | ✓
DI-03 | 摆正座椅| — | ✓
DI-04 | 补充餐具| cup x2, cutlery x2, plate x2 | ✓
DI-05 | 清理餐盘| dirty_cutlery x4, dirty_plate x4 | ✓
DI-06 | 更换桌布| new_tablecloth x1, tableware_set x1 | ✓
DI-07 | 补充饮品| bottle x1 | ✓
BE-01 | 整理床铺| — | ✓
BE-02 | 整理衣柜| folded_clothes x2, hanging_clothes x2 | ✓
BE-03 | 擦拭梳妆镜| cloth x1, spray_bottle x1 | ✓
BE-04 | 整理窗帘| tieback x1 | ✓
BE-05 | 补充壁炉燃料| fire_tongs x1 | ✓
BE-06 | 整理卧室地毯| — | ✓
HA-01 | 清洁墙上画像| cloth x1 | ✓
HA-02 | 整理大厅地毯| — | ✓
HA-03 | 修理吊灯| new_bulb x2 | ✓
HA-04 | 清洁大厅地板| broom x1, cloth x1, detergent x1, mop x1 | ✓
HA-05 | 关闭窗户| — | ✓
HA-06 | 整理大厅装饰品| — | ✓
HA-07 | 更换鲜花| fresh_bouquet x1, water_can x1 | ✓

## 任务道具

✓ 代表数量和归属与基准相符、初始位置在可接近范围内、关联任务均通过。操作使用实际供应对象，包括脚本按用途复用的原场景物件。共用工具由当前任务共享，表中数量包含候选副本。没有把每个副本都作为独立的消耗品测试。

道具 | 标识 | 数量 | 关联任务 | 核对
---|---|---:|---|---
满垃圾袋 | bag_full | 1 | BA-08 | ✓
清洁刷 | bathtub_brush | 1 | BA-09 | ✓
饮品瓶 | bottle | 1 | DI-07 | ✓
扫帚 | broom | 2 | HA-04, KI-06 | ✓
抹布 | cloth | 7 | BA-07, BE-03, DI-02, HA-01, HA-04, KI-02, KI-06 | ✓
桌面餐具 | crockery | 1 | DI-02 | ✓
杯子 | cup | 2 | DI-04 | ✓
刀叉 | cutlery | 4 | DI-01, DI-04 | ✓
清洁剂 | detergent | 4 | BA-01, BA-09, HA-04, KI-02 | ✓
用过的餐具 | dirty_cutlery | 4 | DI-05 | ✓
用过的餐盘 | dirty_plate | 4 | DI-05 | ✓
洗洁精 | dish_soap | 1 | KI-01 | ✓
火钳 | fire_tongs | 1 | BE-05 | ✓
待叠衣物 | folded_clothes | 2 | BE-02 | ✓
新鲜花束 | fresh_bouquet | 1 | HA-07 | ✓
酒杯 | glass | 2 | DI-01 | ✓
待挂衣物 | hanging_clothes | 2 | BE-02 | ✓
面粉 | ingredient_flour | 1 | KI-03 | ✓
糖 | ingredient_sugar | 1 | KI-03 | ✓
水壶 | kettle | 1 | KI-07 | ✓
拖把 | mop | 3 | BA-04, HA-04, KI-06 | ✓
餐巾 | napkin | 2 | DI-01 | ✓
新垃圾袋卷 | new_bag | 1 | BA-08 | ✓
新灯泡 | new_bulb | 2 | HA-03 | ✓
新桌布 | new_tablecloth | 1 | DI-06 | ✓
新厕纸卷 | paper_roll | 1 | BA-03 | ✓
餐盘 | plate | 4 | DI-01, DI-04 | ✓
锅具 | pot | 1 | KI-02 | ✓
新密封圈 | seal_ring | 1 | BA-05 | ✓
洗手液补充罐 | soap_refill | 1 | BA-06 | ✓
海绵 | sponge | 1 | KI-01 | ✓
清洁剂 | spray_bottle | 2 | BA-07, BE-03 | ✓
桌面餐具 | tableware_set | 1 | DI-06 | ✓
茶叶 | tea_leaves | 1 | KI-07 | ✓
窗帘绑带 | tieback | 1 | BE-04 | ✓
马桶刷 | toilet_brush | 1 | BA-01 | ✓
浇水壶 | water_can | 1 | HA-07 | ✓
扳手 | wrench | 1 | BA-05 | ✓

## 其他道具与对局

| 道具 | 已验证内容 |
|---|---|
| 鎏金咖啡壶、银灰安神露 | 柜内位置与锁定、移速改变、抵消和过期 |
| 琥珀泻剂、青瓷缓释露 | 柜内位置、排便计时、倍率和到期 |
| 黄铜万能钥匙 | 房门和柜门锁定、解锁及次数 |
| 铜镇纸 | 皇家套房柜内位置、配置投掷速度及砸晕恢复 |
| 扳手、疏通器、螺丝刀 | 不同柜内、开柜及取用、维修交互 |
| 家具和陈设 | 可搬物件拾放、坐躺、柜门、窗帘、灯具、水龙头、身高取物和脚凳 |
| 便器与用品 | 对准、入座、冲水、局部堵塞、供水及清洁、持纸操作 |

离线和 Host 选图、Host 通过服务器请求操作设施与道具、任务重抽和结算返回均在 PlayMode 通过。对局测试推进时钟至期限。未做全程人工第一人称走查、每个道具的逐帧音画比对、长时间性能测量、跨机器和 Relay 验证。切场时日志仍有短暂缺少 AudioListener 的提示。

## 最终补测及 Windows 双人对局

完整套件通过后，将联机角色外观改为在生成前用 NetworkVariable.Reset 初始化。补测时普通开柜用例曾失败一次。原用例按枚举顺序取柜，可能选中上锁柜。现固定使用浴室柜与柜顶花瓶，验证初始关闭且未上锁、开柜请求、服务器状态和物品拾放。餐厅及会客厅柜的钥匙要求保留。大厅、镜子、选图、维修和交互补测 8/8 通过，见 Artifacts/20261222T175143Z-481909-test-playmode/results.xml。两个测试集有重叠。

使用 Builds/Windows/20261222T175311Z-b0b4f0/NatureCalls.exe 启动两个独立进程，通过本机 UnityTransport 联机。探针让双方均准备就绪。Host 获得 HA-02、KI-06、BE-01、DI-03、DI-01，Client 获得 KI-03、HA-06、BE-03、DI-05、KI-07。两端均通过玩家归属、任务列表稳定、双向命中事件同步与恢复、双人结算、返回大厅和场景清理检查。主机生成前写入网络变量的警告从 8 条降至 0 条。结果见 Artifacts/20261222T175438Z-b382a9-multiplayer/summary.json。

双端探针直接报告命中事件并加速对局时钟。未在双端逐一完成 34 项任务、逐件投掷道具或连续打两局。任务完成、道具实际效果和新局重置由独立 PlayMode 测试覆盖。
