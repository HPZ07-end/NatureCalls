"""Build the local review from the two sets of Unity captures. No network access."""
import csv
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / "Artifacts/PalaceReview"
SOURCES = {
    "tour": ["王室全景导览", "https://www.royal.uk/virtual-tours-buckingham-palace"],
    "state": ["皇家收藏信托 · 国事厅", "https://www.rct.uk/visit/buckingham-palace/highlights-of-buckingham-palace"],
    "east": ["皇家收藏信托 · 东翼", "https://www.rct.uk/about/press-office/press-releases/east-wing-of-buckingham-palace-to-open-for-public-tours-for-the-0"],
    "music": ["1843 年音乐室水彩画", "https://www.rct.uk/collection/919897/the-saloon-buckingham-palace"],
    "guest": ["白金汉宫历史客房水彩画", "https://www.rct.uk/collection/919926/the-bedroom-prepared-for-napoleon-iii-at-buckingham-palace"],
    "collection": ["皇家收藏信托 · 宫内陈设", "https://www.rct.uk/buckingham-palace"],
    "copper": ["温莎城堡御膳房铜器 · 类比", "https://www.rct.uk/about/press-office/press-releases/breakfast-like-a-king-plus-new-mini-gins-and-other-gift-worthy"],
}
# Localized name / source / comparison / original problem / change / remaining distinction.
NOTES = """入口大厅|tour|大阶梯 · 实景|原来的扶手只有细直杆，近处能看到大块空白的梯侧。|在双弧梯原有扶手下加入镂空卷草和车制金环，给踏步补接触阴影。|保留游戏里的两条通路，实景上方还有连续拱廊。
中央会客厅|tour|白色会客厅 · 实景及来图 3、4|深红座椅和浅墙之间反差很大，窗帘与壁炉缺少呼应。|改用蜜金色软包和象牙色槽柱，在壁板上方加垂花，地毯改为带边框的大团花。|保留原有座位和检修位置，未照搬实景的整面高镜。
西画廊|collection|绘画长廊 · 同类空间|纵深很强，近处墙面空，走廊尽头缺少视觉落点。|沿墙穿插金框风景浮雕和侧像，端墙放珐琅钟。|窄廊保留完整通行宽度，画面题材为原创。
东画廊|east|东翼主走廊 · 同类空间|细金线难以提示门间的墙面节奏。|增加浮雕与花环，以暖金和西廊的灰绿区分两翼。|检修立管附近保持留白。
图书室|collection|国事厅书桌 · 陈设类比|书柜和桌面像空置展示台，原地毯的重复印花很抢眼。|增加摊开的书、笔和墨水，书桌下改用蓝灰色绒毯。|书架仍以成组书脊表示藏书。
餐厅|state|国事餐陈 · 来图 1|整张桌子只有花瓶和烛台，墙上画框相互遮挡。|保留花艺中轴，按餐椅排入瓷盘、折巾、高脚杯和金色餐具，移除重叠的画框。|保留小型餐厅的八人桌，长边设六套餐具。
寝宫|guest|历史寝室 · 来图 2|床头一根横梁，织物像薄板，床和地毯几乎同色。|补帷幔冠、绳结和垂穗，脚端增加蓝色绗缝被，床侧灯光收暗。|床具沿用玩家躺卧与起身的尺寸。
衣帽间|guest|历史寝室 · 陈设类比|高柜之间留白，壁灯和瓷器缺少层次。|端墙加入座钟、行李与挂巾，柜门保留木纹和局部压痕。|宫内镜面只反射，换色留在开场换装间。
浴室|collection|瓷器色彩 · 设计类比|浴缸与两面素墙之间缺少过渡。|围裙墙改为蓝花釉砖，配奶白压条、挂巾和蓝灰脚垫。|没有这间私人浴室的公开实景依据。
卫生间|collection|瓷器色彩 · 设计类比|水箱贴近平墙，冲水按钮读起来像色块。|用瓷砖分缝和杯形按钮的局部位移突出接触面，轻重按压的回弹有区别。|保留原管线和检修口，冲水效果仍按原蓄力规则。
配膳间|copper|御膳房 · 功能类比|两排相同罐架之间缺少连接，边角明暗接近。|加入护墙板、搁板和手绘感的瓷盘，区分上层展示和低处存储。|罐架沿用可移动的整体结构。
厨房|copper|御膳房 · 功能类比|操作桌空置，炉台与储物架难以区分。|增加四只不同高度的带盖铜锅、瓷盘托架和深浅护墙。|现代水槽和维修设施按玩法保留。
北后勤廊|east|东翼主走廊 · 轴线类比|远端和近处几乎同亮，一条长墙只见门框。|长椅对应小幅浮雕，两端设置壁钟，腰线贯穿门间。|宽度和各出口沿用平面图。
正式餐厅|state|国宴陈设 · 来图 1|餐桌比例够长，桌上却只见零散茶杯，吊灯数量偏少。|给双桌布置十二套餐具、对称烛台和沿桌吊灯，保留茶杯与花瓶的重力。|宴席规模按游戏空间缩小，没有复刻真实宾客席次。
舞厅|state|舞厅 · 公开国事厅|高穹顶下只有单盏灯和中央印花，四周尺度显空。|增加分层悬灯、带柱头的通高槽柱、垂花和整幅大地毯。|中央留作玩家通行，未加大型管风琴。
御座厅|tour|御座厅 · 实景|单座和矮华盖显得零散，缺少成对布置及红色帷幔。|成对座椅上方增设拱架、深红垂幔和两侧悬灯，柱脚与座椅都有接触阴影。|为保留通往礼拜堂的门，御座仍偏离房间中轴，未抬高地面。
音乐室|music|音乐室 · 历史图及来图 5|琴后只有格窗，缺少深色柱与浅色墙面的对比。|加入深蓝槽柱、金色涡卷柱头、壁钟和冷暖分层窗光。|窗墙保留原来的直线平面，顶面沿用扇形拱肋。
冬季花园|collection|花园一侧 · 设计类比|两排盆栽轮廓几乎相同，天窗与墙壁亮度接近。|错落加入弯垂的蕨叶、蓝釉花盆和浅色花，保留中央天窗。|这是参考平面图中的温室，非现存宫内房间复原。
小礼拜堂|music|音乐室柱式 · 设计类比|长凳和空桌缺乏视觉中心。|用深色双柱框住端窗，桌上补摊开的书册，窗光落在中轴。|按参考图保留小型空间，非历史礼拜堂复建。
洗涤间|copper|御膳房 · 功能类比|炉边和桌面像空置样板。|增加带盖铜器、挂盘和耐脏的灰绿下墙。|保持炉台维修点前的可行走空间。
餐具室|collection|宫廷瓷器 · 陈设类比|原有茶杯太小，空墙削弱了房间用途。|杯具上方增加两层错落的描边瓷盘和卷纹搁板。|上墙的盘架是固定陈设。
储物室|copper|后勤存储 · 功能类比|孤立的木架与地板之间缺少近景细节。|补皮箱、黄铜搭扣、短搁板和分色木饰面。|货架与箱体让开两侧门洞。
职员休息室|guest|历史卧室 · 简化类比|床铺和后勤区其他家具一样方正。|保留朴素床头，增加苔绿色绗缝被、靠枕、挂巾和小风景画。|有意减少金饰和帷幔以区分起居等级。
洗衣房|collection|宫内织物 · 功能类比|折叠织物远看像方块。|加入有滚边的成组挂巾、木挂钩和低护墙。|工作桌上的旧叠布仍为简化轮廓。
杂物间|copper|后勤存储 · 功能类比|罐架和木桶之间没有收纳层次。|在低处补皮箱，在墙上补布巾，保留通道。|小柜仍按整体搬运。
一号客房|guest|历史客房 · 设计类比|原有蓝绿床房与其他客房难区分。|以雾蓝墙面、湖蓝床尾、壁钟和风景画建立色彩关系。|保留短床架，避免所有房间都使用仪式华盖。
二号客房|guest|历史客房 · 设计类比|重复配色使西翼客房缺少辨识度。|改用苔绿墙面、绿色床被和小幅头像浮雕。|家具位置仍遵循西翼共用方案。
三号客房|guest|历史客房 · 设计类比|上半墙空，床与窗框的层次过于接近。|加入淡紫灰护壁、蓝色冠幔、绗缝软被和行李。|窗户仍在床头一侧。
四号客房|guest|历史客房 · 设计类比|原色与西翼重复，转入东翼时不易察觉。|改用蔷薇墙面、红色软被和金边小像。|保留低矮床架，让高冠幔集中在主卧。
次卧室|guest|历史客房 · 来图 2|原房间只有浅黄墙面和单一深红床板。|蜜色护壁配奶白绗缝被，加入绿色冠幔和壁钟。|与寝宫共用结构，靠织物和灯色区分。
王室套房|guest|历史寝室 · 来图 2|原华盖像横梁，两幅框画叠在一起。|冠幔与原有帘翼叠搭，采用绛红床尾，修正画框位置。|床的尺寸和交互高度保留游戏标准。
西后勤廊|east|东翼走廊 · 轴线类比|长墙上几乎没有近处可识别的标志。|灰绿护壁上布置瓷盘架、壁钟和小画，门边保留清晰轮廓。|检修和通行优先，装饰密度低于画廊。
东后勤廊|east|东翼走廊 · 轴线类比|平墙和相同门框让纵深显得单调。|通过连续腰线、分段木板和间隔陈设提示距离。|与西廊用相同的木色和釉色维持一致。"""


def build():
    def read(tag):
        with (ROOT / tag / "review.csv").open(encoding="utf-8-sig") as f:
            return list(csv.DictReader(f))
    before, after = read("before"), read("after")
    notes = [line.split("|") for line in NOTES.splitlines()]
    if not len(before) == len(after) == len(notes):
        raise ValueError("An incomplete room pass cannot be published")
    rows = []
    for index, (old, new, note) in enumerate(zip(before, after, notes)):
        if old["room"] != new["room"] or int(new["index"]) != index or int(old["index"]) != index:
            raise ValueError(f"Unmatched camera at {index}")
        for tag in ("before", "after"):
            if not (ROOT / tag / f"{index:02}.jpg").is_file():
                raise ValueError(f"Missing {tag} image at {index}")
        rows.append([*note, new["room"], new["changedOver8"], new["rotatingOutliersPerMillion"]])
    template = Path(__file__).with_name("palace_review.html").read_text(encoding="utf-8")
    html = template.replace("/*ROOMS*/", json.dumps(rows, ensure_ascii=False))
    html = html.replace("/*SOURCES*/", json.dumps(SOURCES, ensure_ascii=False))
    (ROOT / "index.html").write_text(html, encoding="utf-8")
    print(f"Matched {len(rows)} rooms and {2*len(rows)} screenshots")


if __name__ == "__main__":
    build()
