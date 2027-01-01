using System.Linq;
using NatureCalls.Core;
using NatureCalls.Map;
using UnityEngine;

namespace NatureCalls.Archive
{
    public sealed partial class ArchiveController
    {
        bool Choice(float x,float y,float w,string name,bool active)
        {
            var box=new Rect(x,y,w,48);
            Fill(box,active?Ink(section):Fade(Ink(section),.1f));
            Text(box,name,21,active?Accent(section):Ink(section),Center);
            return Tap(box);
        }
        void Schedule(float y)
        {
            day??=new PrisonDay(Resources.Load<MapCatalog>("MapCatalog").Resolve("Assets/Scenes/Prison.unity").PrisonSettings);
            for(int i=0;i<3;i++)if(Choice(60+i*245,y+110,230,new[]{"拘役","终身监禁","死刑"}[i],rank==i))rank=i;
            float duration=day.Timetable.Last().End;
            hour=GUI.HorizontalSlider(new Rect(62,y+220,724,24),hour,0,duration);
            var p=day.Timetable.FirstOrDefault(p=>p.End>hour);
            for(int i=0;i<6;i++)
            {
                var part=day.Timetable[i];
                float x=66+710*part.Start/duration;
                Fill(new Rect(x,y+196,2,17),Ink(2));
                Text(new Rect(x-20,y+161,60,36),part.Start.ToString("0"),17,Ink(2),Center);
                if(part.Checked) Fill(new Rect(66+710*part.Check/duration,y+239,3,16),red);
            }
            bool labor=p.Kind==Segment.Labor;
            string duty=rank==0?"岗亭或洗衣区 · 拖走他人湿便。":rank==1?"自己黄线 · 距离不超过 0.56 米。":"四号室 · 起床查人免到。";
            if(labor) duty=rank==0?"记得拖地，不然你可能得跟别人换刑级。":rank==1?"走廊或洗衣区。验收前空手 F 刮干摊，影响放行顺序。":"四号室可自愿刮干，可拉绳、挖地道。";
            else if(p.Kind==Segment.Relief && (rank!=0 || !p.Checked)) duty=rank==2?"四号室用便桶，或经地道去厕所。":"按队列争两坑，累计 15 秒不拉就会被赶走。";
            string gate=rank==2?"四号室锁着，挖通地道就能抄近路":rank==0?"可经普通门进入厕所":labor?"普通门禁止入厕":"过放行时间后可入厕";
            string check=p.Checked?$"{p.Check:0.#} 秒 {(hour>=p.Check?"已过":"将至")}":"此段无定点检查";
            string text=hour>=duration?"熄灯   /   憋到现在还没拉？能拉出来的全落在床上了。":
                $"{hour:0.0} 秒   /   {(labor?"劳务":p.Kind==Segment.Relief?"放茅":"起床")}    {p.Start}–{p.End} 秒\n\n检查    {check}\n行动    {duty}\n通行    {gate}。实际仍受禁闭与牢门限制。\n\n红线为检查。查人缺席或在地道内会被押回，禁闭 15 秒；劳务未交差影响下一轮排队。";
            Text(new Rect(64,y+273,718,375),text,23,Ink(2),TextAnchor.UpperLeft);
        }
        void Chart(float y)
        {
            var ink=Ink(3);
            Fill(new Rect(255,y+199,88,4),ink);
            Fill(new Rect(493,y+199,82,4),ink);
            Fill(new Rect(416,y+226,4,90),ink);
            for(int i=0;i<4;i++)
            {
                float x=i==0?105:i==3?575:343;
                if(Choice(x,y+(i==2?316:178),150,"ABCD"[i]+"  舱",i==cabin))cabin=i;
            }
            string info=new[]{"西 · 通 B。胶囊 (−7.4, 1.65)，注意高墙破口。","中枢 · 通 A、C、D。驾驶台配电、屏蔽舱与 AED 壁柜。","南 · 通 B。胶囊 (1.65, −6.8)，高墙可发生破口。","东 · 通 B。一座胶囊、一张床，工具在 (9.15, −2.35)，制氧站在 (14.55, −2.12)，高墙需维修。"}[cabin];
            Text(new Rect(74,y+390,700,250),info+"\n\n走到舱门面板两米内，按 E 去另一边。想停下来，找根扶手抓住。",24,ink,TextAnchor.UpperLeft);
        }
        void Simulator(float y)
        {
            string[] labels={"喷气人数","漂浮污染权重","附着原权重","附着干度 %","漏点（联机）","储尿","初始空气"};
            float[] limits={4,15,15,100,1,500,100};
            for(int i=0;i<values.Length;i++)
            {
                float at=y+97+46*i;
                Text(new Rect(62,at,235,42),labels[i],20,Ink(3));
                values[i]=Mathf.Round(GUI.HorizontalSlider(new Rect(293,at+15,384,24),values[i],0,limits[i]));
                Text(new Rect(702,at,97,42),values[i].ToString("0"),21,red);
            }
            float pollution=values[1]+values[2]*.5f*(1-values[3]*.01f);
            float Rate(float w,int leaks,int jets)=>SpacePracticeRound.AirRate(w,leaks,jets);
            float rate=Rate(pollution,(int)values[4],(int)values[0]);
            var sim=new SpaceAirSupply();sim.SetInitialAir(values[6]);sim.AddCollectedUrine(values[5]);
            bool started=sim.StartOxygenProduction();
            sim.Advance(3,pollution,(int)values[4],(int)values[0]);
            var costs=new[]{Rate(0,0,0),Rate(pollution,0,0)-Rate(0,0,0),Rate(0,(int)values[4],0)-Rate(0,0,0),Rate(0,0,(int)values[0])-Rate(0,0,0)};
            var main=new[]{"基础","污染","漏点","喷气"}[System.Array.IndexOf(costs,costs.Max())];
            string after=values[6]<=rate*3?"耗尽风险，先减耗":started?$"{sim.Air:0.00}":"不满足启动条件";
            Text(new Rect(62,y+431,733,216),$"耗气 {rate:0.00} / 秒    主要来源 · {main}\n3 秒后  {Mathf.Max(0,values[6]-rate*3):0.00}    同时启动制氧  {after}\n全部清理后 {Rate(0,(int)values[4],(int)values[0]):0.00} / 秒    修补后 {Rate(pollution,0,(int)values[0]):0.00} / 秒\n制氧通电、净化断电。联机按有无漏点。干度固定，输入权重而非件数。",22,Ink(3));
        }
        void Profile(ArchiveEntry e,float y)
        {
            int c=e.chapter;var ink=Ink(c);
            if(Choice(467,y+106,145,"离线",!official)){official=false;historyIndex=0;}
            if(Choice(624,y+106,145,"联机",official)){official=true;historyIndex=0;}
            string map=c==2?"Prison":c==3?"SpaceMapV2Prototype":null;
            var j=Data.Sum(map,official);
            if(map==null)foreach(string key in new[]{"Palace","Prison","SpaceMapV2Prototype"})j.Add(Data.Sum(key,official));
            if(c==2)Exhibit(e,y);
            float x=c==2?374:64;
            string Progress(string section)
            {
                var entries=ArchiveCatalog.All.Where(a=>a.Section==section && a.collectible);
                return $"{entries.Count(a=>Data.Get(a.id)!=null)}/{entries.Count()}";
            }
            var rankId=Data.history.FirstOrDefault(r=>r.map==map && r.online==official)?.lastRank ?? j.lastRank;
            Text(new Rect(x,y+164,795-x,254),$"本地档案   № {Data.number}\n{j.starts} 局  /  {j.seconds/60:0.0} 分钟    最佳 {j.Best}\n"+
                (c==2?$"最近 · {ArchiveCatalog.Find(rankId)?.title??"未记录"}   禁闭 {j.locks}\n劳务 {j.labor}    入座 {j.seats}    换级 {j.swaps}":
                c==3?$"本人存活 {j.survived}    个人制氧 {j.oxygen:0.00}    修复 {j.repaired}\n救援 {j.rescued}    清除污染 {j.cleaned} 片":
                $"宫殿 {Data.Sum("Palace",official).starts}    监狱 {Data.Sum("Prison",official).starts}    太空 {Data.Sum("SpaceMapV2Prototype",official).starts}\n多人第一 {j.wins}    清除名义面积 {j.removed:0.0000} m²\n全模式   办差 {Progress("侍从任务")}   物品 {Progress("物品图鉴")}   刑级 {Progress("刑级")}   设备 {Progress("设备")}"),21,ink);
            var list=Data.history.Where(r=>r.online==official && (map==null || r.map==map)).ToList();
            if(list.Count==0){Text(new Rect(60,y+475,718,95),"暂无此模式的记录",24,ink,Center);return;}
            if(Choice(64,y+463,112,"较新",false))historyIndex=Mathf.Max(0,historyIndex-1);
            if(Choice(670,y+463,112,"较早",false))historyIndex=Mathf.Min(list.Count-1,historyIndex+1);
            var a=list[historyIndex];
            Text(new Rect(185,y+459,477,60),$"{historyIndex+1} / {list.Count}    {a.date}    {(a.map=="Prison"?"监狱":a.map=="Palace"?"宫殿":"太空")}",20,ink,Center);
            for(int n=0;n<a.notes.Count;n++)
            {
                float at=y+529+n*62;
                if(at>-63 && at<Height)Text(new Rect(65,at,727,62),a.notes[n],20,ink);
            }
            detailHeight=Mathf.Max(0,550+a.notes.Count*62-Height);
        }
    }
}
