# Palace 2cc0693 | 34 tasks / 69 supplies / 38 tool types

改动前从 Palace.unity、PalaceTaskCatalog 和 Balance 提取。按编号核对触发对象、完成条件和供应数量。原操作顺序见[逐项操作](palace-task-coverage.md#逐项操作)，只对照下表仍生效的编号。每项检查正常完成、未完成、错误操作、重置及重复触发。共享工具的记录数包含不同任务的候选对象，不等于同时可见的数量。下方原配置中的 Library 对应迁移前的书房。

ID | Task | Objects | Completion | Supplies
---|---|---|---|---
BA-01 | 清洁马桶 | ba01_toilet | 清洁度达标 / 所有指定污渍已清理 / 冲水成功 / 马桶处于可使用状态 | detergent x1, toilet_brush x1
BA-03 | 更换厕纸 | ba03_holder | 新厕纸卷已安装 / 厕纸卷处于正确槽位 / 厕纸余量充足 / 厕纸架状态正常 | paper_roll x1
BA-04 | 清理地面积水 | ba04_bucket, ba04_floor | 所有指定积水区域已处理 / 湿度达到安全标准 / 指定清洁区域全部完成 / 拖把已在水桶浸湿 | mop x1
BA-05 | 修理水龙头 | ba05_valve, ba05_faucet | 密封圈安装正确 / 管道连接已固定 / 供水已恢复 / 漏水停止 / 水流测试通过 | seal_ring x1, wrench x1
BA-06 | 补充洗手液 | ba06_bottle | 洗手液达到指定容量 / 瓶体安装正确 / 按压泵出液测试通过 / 无明显溢出 | soap_refill x1
BA-07 | 清洁镜子 | ba07_mirror | 镜面清洁度达标 / 所有镜面区域清洁达标 | cloth x1, spray_bottle x1
BA-08 | 清理垃圾桶 | ba08_bin, ba08_disposal | 原有垃圾已移除 / 新垃圾袋安装完成 / 垃圾桶已关闭 / 旧垃圾袋已送至收集点 | bag_full x1, new_bag x1
BA-09 | 清洁并准备浴缸 | ba09_tub | 浴缸洁净 / 指定清洁区域全部完成 / 水位达到目标区间 / 水位未超过目标区间 / 水龙头已关闭 | bathtub_brush x1, detergent x1
KI-01 | 清洗餐具 | ki01_sink, ki01_dishes | 所有指定餐具洁净 / 每件餐具进入沥水位置 / 无指定餐具遗留在水槽 | dish_soap x1, sponge x1
KI-02 | 清理灶台 | ki02_stove | 灶台已关闭 / 灶台清洁区域达标 / 所有指定清洁区域完成 / 锅具已归位 | cloth x1, detergent x1, pot x1
KI-03 | 补充食材 | ki03_cabinet | 指定食材数量达标 / 食材类别与储物格匹配 / 储物柜已关闭 | ingredient_flour x1, ingredient_sugar x1
KI-05 | 熄灭炉火 | ki05_stove | 所有指定灶眼关闭 / 第二灶眼关闭 / 火焰已熄灭 / 已确认熄灭 |
KI-06 | 清理厨房地面 | ki06_floor | 残渣已清除 / 地面污渍达标 / 没有积水 / 清洁区域全部完成 | broom x1, cloth x1, mop x1
KI-07 | 准备茶水 | ki07_tea | 水温达到要求 / 茶壶中有茶叶 / 茶壶中有热水 / 指定数量茶杯已摆放 / 茶壶已摆放到托盘 / 托盘位于指定位置 / 加热设备关闭 | kettle x1, tea_leaves x1
DI-01 | 布置餐桌 | di01_table | 每个指定座位均有餐盘 / 刀叉摆放正确 / 酒杯处于指定位置 / 餐巾已放置 / 餐具位置和方向已调整 | cutlery x2, glass x2, napkin x2, plate x2
DI-02 | 擦拭餐桌 | di02_table | 桌面清洁度达标 / 指定清洁区域全部覆盖 / 桌面物品已移走 / 抹布已放回指定位置 | cloth x1, crockery x1
DI-03 | 摆正座椅 | di03_chair_a, di03_chair_b | 椅子A位置偏差在阈值内 / 椅子A朝向正确 / 椅子B位置偏差在阈值内 / 椅子B朝向正确 |
DI-04 | 补充餐具 | di04_cabinet, di04_table | 盘子数量达标 / 杯子数量达标 / 刀叉数量达标 / 餐具类别与位置正确 | cup x2, cutlery x2, plate x2
DI-05 | 清理餐盘 | di05_cart | 指定餐盘全部离开餐桌进入回收区 / 所有指定餐具进入回收区域 | dirty_cutlery x4, dirty_plate x4
DI-06 | 更换桌布 | di06_table | 旧桌布已移除 / 新桌布已安装 / 覆盖范围符合要求 / 平整度达到标准 / 位置与旋转对齐 | new_tablecloth x1, tableware_set x1
DI-07 | 补充饮品 | di07_cabinet, di07_table | 指定饮品已取出并放置 / 酒杯液体容量达到要求 / 饮品容器已放回指定位置 / 容器摆放正确 / 洒落量低于容许阈值 | bottle x1
BE-01 | 整理床铺 | be01_bed | 床单覆盖平整 / 被子铺设整齐 / 枕头数量符合要求 / 枕头排列正确 / 床铺平整度达到标准 |
BE-02 | 整理衣柜 | be02_wardrobe | 悬挂衣物全部归位 / 折叠衣物全部归位 / 抽屉已关闭 / 衣柜已关闭 | folded_clothes x2, hanging_clothes x2
BE-03 | 擦拭梳妆镜 | be03_mirror | 镜面清洁度达标 / 指定污渍全部清除 | cloth x1, spray_bottle x1
BE-04 | 整理窗帘 | be04_curtain | 左侧窗帘位置符合目标 / 右侧窗帘位置符合目标 / 窗帘未脱离轨道 / 绑带已固定 | tieback x1
BE-05 | 补充壁炉燃料 | be05_fireplace | 木柴数量达到要求 / 木柴位置已调整 / 火焰达到目标强度 / 壁炉防护门已关闭 | fire_tongs x1
BE-06 | 整理卧室地毯 | be06_carpet | 地毯位置偏差在阈值内 / 地毯旋转角度偏差在阈值内 / 地毯平整度达标 |
HA-01 | 清洁墙上画像 | ha01_painting | 画像表面洁净 / 画框恢复整洁 / 画像边缘洁净 / 画像位置未异常偏移 / 画像仍在正确悬挂位置 | cloth x1
HA-02 | 整理大厅地毯 | ha02_carpet | 地毯位置偏差小于阈值 / 地毯旋转角度偏差小于阈值 / 地毯表面平整 |
HA-03 | 修理吊灯 | ha03_chandelier, ha03_switch | 指定灯泡均已安装 / 损坏灯泡已全部拆除 / 吊灯供电已恢复 / 所有目标灯光正常点亮 | new_bulb x2
HA-04 | 清洁大厅地板 | ha04_floor | 所有指定地板区域清洁度达标 / 指定清洁区域全部完成 / 地面无积水 | broom x1, cloth x1, detergent x1, mop x1
HA-05 | 关闭窗户 | ha05_window | 窗户完全关闭 / 窗户已锁定 / 已检查锁紧状态 |
HA-06 | 整理大厅装饰品 | ha06_vase, ha06_candle | 花瓶位置偏差小于阈值 / 花瓶旋转角度偏差小于阈值 / 烛台位置偏差小于阈值 / 烛台旋转角度偏差小于阈值 |
HA-07 | 更换鲜花 | ha07_vase, ha07_waste | 枯萎花束已取出 / 枯萎花束已放入废弃物收集点 / 新鲜花束已安装 / 花瓶水量充足 / 花束位置和方向已调整 | fresh_bouquet x1, water_can x1

Tool | Name | Count | Tasks
---|---|---|---
bag_full | 满垃圾袋 | 1 | BA-08
bathtub_brush | 清洁刷 | 1 | BA-09
bottle | 饮品瓶 | 1 | DI-07
broom | 扫帚 | 2 | HA-04, KI-06
cloth | 抹布 | 7 | BA-07, BE-03, DI-02, HA-01, HA-04, KI-02, KI-06
crockery | 桌面餐具 | 1 | DI-02
cup | 杯子 | 2 | DI-04, DI-04
cutlery | 刀叉 | 4 | DI-01, DI-01, DI-04, DI-04
detergent | 清洁剂 | 4 | BA-01, BA-09, HA-04, KI-02
dirty_cutlery | 用过的餐具 | 4 | DI-05, DI-05, DI-05, DI-05
dirty_plate | 用过的餐盘 | 4 | DI-05, DI-05, DI-05, DI-05
dish_soap | 洗洁精 | 1 | KI-01
fire_tongs | 火钳 | 1 | BE-05
folded_clothes | 待叠衣物 | 2 | BE-02, BE-02
fresh_bouquet | 新鲜花束 | 1 | HA-07
glass | 酒杯 | 2 | DI-01, DI-01
hanging_clothes | 待挂衣物 | 2 | BE-02, BE-02
ingredient_flour | 面粉 | 1 | KI-03
ingredient_sugar | 糖 | 1 | KI-03
kettle | 水壶 | 1 | KI-07
mop | 拖把 | 3 | BA-04, HA-04, KI-06
napkin | 餐巾 | 2 | DI-01, DI-01
new_bag | 新垃圾袋卷 | 1 | BA-08
new_bulb | 新灯泡 | 2 | HA-03, HA-03
new_tablecloth | 新桌布 | 1 | DI-06
paper_roll | 新厕纸卷 | 1 | BA-03
plate | 餐盘 | 4 | DI-01, DI-01, DI-04, DI-04
pot | 锅具 | 1 | KI-02
seal_ring | 新密封圈 | 1 | BA-05
soap_refill | 洗手液补充罐 | 1 | BA-06
sponge | 海绵 | 1 | KI-01
spray_bottle | 清洁剂 | 2 | BA-07, BE-03
tableware_set | 桌面餐具 | 1 | DI-06
tea_leaves | 茶叶 | 1 | KI-07
tieback | 窗帘绑带 | 1 | BE-04
toilet_brush | 马桶刷 | 1 | BA-01
water_can | 浇水壶 | 1 | HA-07
wrench | 扳手 | 1 | BA-05

## PalaceItems / Balance

```json
{
  "minScale": 0.65, "maxScale": 1.4,
  "impactSpeed": 2.6, "maxImpactSpeed": 8.0,
  "minStun": 1.35, "maxStun": 3.0, "grace": 0.35,
  "strokes": 4, "strokeInterval": 0.65,
  "throwSpeed": 5.0, "lift": 1.5,
  "rewards": ["Key", "Coffee", "Laxative", "Weight", "Relief"],
  "items": [
    {"model":"Coffee", "label":"鎏金咖啡壶", "room":"Dining room", "locked":true, "move":0.2, "seconds":12, "mass":0.45, "size":0.26},
    {"model":"Calm", "label":"银灰安神露", "room":"Bedchamber", "move":-0.15, "seconds":8, "mass":0.22, "size":0.21},
    {"model":"Laxative", "label":"琥珀泻剂", "room":"Central salon", "locked":true, "release":0.3, "seconds":10, "mass":0.2, "size":0.2},
    {"model":"Relief", "label":"青瓷缓释露", "room":"Bathroom", "release":-0.25, "seconds":12, "mass":0.24, "size":0.22, "x":0.38},
    {"model":"Key", "label":"黄铜万能钥匙", "room":"Entrance hall", "mass":0.12, "size":0.23},
    {"model":"Weight", "label":"铜镇纸", "room":"Library", "mass":0.65, "size":0.17, "x":0.34}
  ]
}
```

Cabinet tools: Wrench / DrainAuger / Screwdriver. Shelf: Tall / Swift / Stool / Crouch. StepStool, Bucket, paper, movable furniture, seats, doors, containers, curtains, switches, taps, bath and flush.
