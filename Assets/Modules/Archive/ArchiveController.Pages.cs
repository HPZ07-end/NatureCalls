using System.Linq;
using System.Collections.Generic;
using NatureCalls.Core;
using NatureCalls.Map;
using UnityEngine;

namespace NatureCalls.Archive
{
    public sealed partial class ArchiveController
    {
        const TextAnchor Center=TextAnchor.MiddleCenter;
        static readonly Color ivory=new Color32(255,240,204,255);
        bool DrawSections(int i,float y)
        {
            var choices=ArchiveCatalog.Sections[i];
            float w=768f/choices.Length;
            for(int k=0;k<choices.Length;k++)
            {
                var tab=new Rect(44+k*w,y+7,w-6,54);
                var entries=ArchiveCatalog.All.Where(e=>e.chapter==i && e.Section==choices[k] && e.collectible);
                int total=entries.Count();
                string count=total==0?"":$"   {entries.Count(e=>Data.Get(e.id)!=null)}/{total}";
                Fill(tab,k==page[i]?Ink(i):Fade(Ink(i),.11f));
                Text(tab,choices[k]+count,20,k==page[i]?ivory:Ink(i),Center);
                if(Tap(tab)){SelectPage(i,k);return true;}
            }
            string tip=CurrentPage(i) switch
            {
                "侍从任务"=>"这里列了宫里所有的差事。今天轮到你做哪五件，得看侍从手记。",
                "物品图鉴"=>"捡到就算发现，用过也会记下来。画卷里练习的不算。",
                "宫殿玩法"=>"头一天当差？先看看陛下派了什么活儿。",
                "操作指南"=>"哪一步不会，点开看看。想自己试试，就点上面那幅画。",
                "监狱作息"=>"先弄清自己什么时候能上厕所。要查时间，往下翻到「作息与查人」。",
                "生存指南"=>"刚上站，先学会怎么停下来。警报响了，直接看第五条。",
                "对局记录"=>"点开履历，挑一局看看当时都发生了什么。",
                "纪念印章"=>"想知道还差哪枚？点开看看怎么拿。",
                "刑级"=>"同一扇厕所门，能不能进，得看你判了什么刑。",
                "设施"=>"四号牢房里的东西，动手前最好先看看用法。",
                "事件"=>"没弄懂刚才为什么被关起来？翻翻这里。",
                "设备"=>"看看去哪儿找、拿到手怎么用。",
                _=>"先看清是哪种警报，再决定往哪儿跑。"
            };
            Text(new Rect(40,y+62,770,47),tip,18,Ink(i),Center);
            return false;
        }
        static Texture2D MakeTab()
        {
            var texture=new Texture2D(80,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[80*64];
            var random=new System.Random(175);
            for(int y=0;y<64;y++)
            for(int x=0;x<80;x++)
            {
                float edge=Mathf.Min(y,63-y);
                float distance=Mathf.Min(x-Mathf.Max(0,7-edge),edge);
                distance+=.65f*Mathf.Sin((x+y)*.46f)+random.Next(10)*.12f;
                if(distance<1)continue;
                int n=random.Next(-13,14)-(x>70?24:0);
                pixels[y*80+x]=distance<3.7f?new Color32(64,36,25,255):
                    new Color32((byte)(236+n),(byte)(204+n),(byte)(155+n),255);
            }
            texture.SetPixels32(pixels);texture.Apply(false,true);
            return texture;
        }
        static readonly Color32[] dyes={
            new(211,96,66,255),new(111,173,144,255),new(240,155,62,255),
            new(142,157,181,255),new(92,172,205,255),new(185,111,136,255)};
        bool PaperTab(bool left,float y,string label,string glyph,Color tint,bool selected=false,bool show=false)
        {
            float width=selected?81:65;
            var r=new Rect(left?Left-width:Left+Width,y,width,60);
            bool hover=r.Contains(Event.current.mousePosition);
            var uv=left?new Rect(0,0,1,1):new Rect(1,0,-1,1);
            var original=GUI.color;
            GUI.color=Fade(Color.black,.35f);
            GUI.DrawTextureWithTexCoords(new Rect(r.x,y+4,width,60),tabPaper,uv);
            GUI.color=selected || hover?original:original*new Color(.92f,.89f,.85f);
            GUI.DrawTextureWithTexCoords(r,tabPaper,uv);
            GUI.color=original;
            Icon(new Rect(r.center.x-19,y+11,38,38),glyph,tint);
            if(selected || hover || show)
                Text(new Rect(left?r.x-248:r.xMax+10,y,238,60),label,21,ivory,
                    left?TextAnchor.MiddleRight:TextAnchor.MiddleLeft);
            return GUI.Button(r,GUIContent.none,GUIStyle.none) && dragDistance<6 && !closing && !TutorialJourney.Busy;
        }
        void Tabs(int ch)
        {
            for(int i=-1;i<5;i++)
            {
                string label=i<0?"总目录   Home":$"{i:00}   {ArchiveCatalog.Titles[i]}";
                if(PaperTab(true,190+(i+1)*77,label,i<0?"fit":glyphs[i],dyes[i+1],i==ch))
                {Chapter(i);return;}
            }
            bool Button(int y,string label)
            {
                var (glyph,color)=y switch
                {
                    190 when detail!=null=>("cancel",0),
                    257=>("turn",1),322 when detail!=null=>("swap",4),
                    388=>("fit",2),258=>("key",2),322=>("look",4),
                    581=>("stamp",0),646=>(Data.mute?"cancel":"bell",Data.mute?3:1),
                    _=>("close",0)
                };
                return PaperTab(false,y,label,glyph,dyes[color],show:y is 258 or 581 or 646 || y==322 && detail==null);
            }
            if(Button(190,detail==null?"合卷    Esc":"返回    Esc")){if(detail==null)Close();else Return();return;}
            if(detail!=null)
            {
                if(Button(257,"上一条")){Next(-1);return;}
                if(Button(322,"下一条")){Next(1);return;}
                if(preview!=null && Button(388,"重置视角"))preview.Reset();
                if(Button(458,"合卷"))Close();
            }
            else if(ch>=0)
            {
                var choices=ArchiveCatalog.Sections[ch];
                if(choices.Length>1 && Button(258,CurrentPage(ch)+"   >"))
                    SelectPage(ch,(page[ch]+1)%choices.Length);
                if(ArchiveCatalog.All.Any(e=>e.chapter==ch && e.Section==CurrentPage(ch) && e.collectible)
                    && Button(322,"状态 · "+filters[mode[ch]]+"   >"))
                {mode[ch]=(mode[ch]+1)%filters.Length;Index();Seek(First+StartRow(ch)*Pitch);}
            }
            var unread=Data.entries.FirstOrDefault(r=>!r.viewed && ArchiveCatalog.Find(r.id)!=null);
            if(unread!=null && Button(581,"未读   /   "+Data.entries.Count(r=>!r.viewed)))Inspect(unread.id);
            if(Button(646,Data.mute?"局内通知   关":"局内通知   开"))Data.mute=!Data.mute;
            Text(new Rect(260,825,1080,47),"滚轮或拖动纸面    /    ↑ ↓  逐行    /    PgUp  PgDn  翻阅    /    Home  目录    /    Esc  返回",21,ivory,Center);
            Fill(new Rect(Left,810,Width,4),Fade(Ink(ch),.3f));
            Fill(new Rect(Left,810,Width*Mathf.Clamp01(scroll/Mathf.Max(1,Max)),4),Accent(ch));
        }
        void Directory()
        {
            if(scroll<First)
            {
                Text(new Rect(0,24-scroll,Width,64),"厕纸上的文明史",46,Ink(-1),Center);
                Text(new Rect(0,83-scroll,Width,33),"THE  ANNALS  OF  NATURE  CALLS",21,red,Center);
                Fill(new Rect(142,99-scroll,80,1),red);
                Fill(new Rect(628,99-scroll,80,1),red);
                Text(new Rect(0,117-scroll,Width,79),"你会扮演侍从、犯人或船员。便意来了，赶快找厕所！\n结算时，自己留在厕具外的粪便面积越小，排名越高。",22,Ink(-1),Center);
                for(int i=0;i<5;i++)
                {
                    float y=202+i*92-scroll;
                    Fill(new Rect(70,y,710,1),Fade(Ink(i),.32f));
                    Icon(new Rect(80,y+21,48,48),glyphs[i],Ink(i));
                    Text(new Rect(146,y,275,88),$"{i:00}   {ArchiveCatalog.Titles[i]}",26,Ink(i));
                    Text(new Rect(380,y,302,88),captions[i],18,Ink(i));
                    Text(new Rect(678,y,110,88),i==0?"从这开始":i==4?"看记录":"看玩法",19,red,Center);
                    if(Data.entries.Any(r=>!r.viewed && ArchiveCatalog.Find(r.id)?.chapter==i))Fill(new Rect(766,y+6,9,16),red);
                    if(Tap(new Rect(58,y,736,88)))Chapter(i);
                }
            }
            int start=Mathf.Max(0,Mathf.FloorToInt((scroll-First)/Pitch)-4);
            for(int n=start;n<rows.Count;n++)
            {
                float y=First+n*Pitch-scroll;
                if(y>Height)break;
                var e=rows[n];
                int i=e?.chapter ?? System.Array.IndexOf(chapters,n);
                var ink=Ink(i);
                if(e==null)
                {
                    Fill(new Rect(25,y+4,800,104),ink);
                    Text(new Rect(55,y,305,110),$"{i:00}    {ArchiveCatalog.Titles[i]}",31,ivory);
                    Text(new Rect(340,y,460,110),goals[i],19,ivory,TextAnchor.MiddleRight);
                    continue;
                }
                if(e.id=="")
                {
                    if(i<4 && n==chapters[i]+1)DrawLesson(i,y);
                    else if(i<4 && n==StartRow(i)-1)
                        Text(new Rect(52,y+2,746,108),openings[i],21,ink);
                    else if(n==StartRow(i)){if(DrawSections(i,y))return;}
                    else if(n==StartRow(i)+1)Text(new Rect(80,y,700,110),"本栏没有匹配记录。请切换右侧状态。",21,ink);
                    continue;
                }
                var r=Data.Get(e.id);
                bool hidden=e.collectible && r==null;
                var picture=Picture(e.id);
                var icon=new Rect(55,y+13,86,86);
                if(picture)GUI.DrawTexture(icon,picture,ScaleMode.ScaleToFit,true,0,hidden?new Color(.12f,.14f,.13f,.55f):Color.white,0,0);
                else Icon(new Rect(69,y+25,60,60),glyphs[i],Fade(ink,hidden?.3f:.82f));
                Text(new Rect(161,y+5,570,55),$"{i:00} / {Number(e):000}    {e.title}",25,ink);
                Text(new Rect(161,y+53,561,52),e.hint==""?e.PreviewText:e.group+"   ·   "+e.hint,18,Fade(ink,.83f));
                string state=e.State(r);
                Text(new Rect(696,y,112,110),state,20,r!=null?red:ink,Center);
                if(r!=null && !r.viewed)Fill(new Rect(796,y,10,28),red);
                if(Tap(new Rect(28,y+3,790,106))){Inspect(e.id);return;}
            }
        }
        int Number(ArchiveEntry e)=>ArchiveCatalog.All.TakeWhile(x=>x!=e).Count(x=>x.chapter==e.chapter && x.Section==e.Section)+1;
        int historyIndex,rank,cabin=1;
        float hour=19.5f;
        bool official;
        readonly float[] values={1,2,1,0,0,40,72};
        PrisonDay day;
        void Detail(ArchiveEntry e)
        {
            int i=e.chapter;
            var ink=Ink(i);
            float y=-scroll;
            float t=Mathf.Clamp01((Time.unscaledTime-openedAt)/.32f);
            Text(new Rect(52,y+15,560,66),$"{i:00} / {Number(e):000}   {e.title}",31,ink);
            Text(new Rect(596,y+22,200,45),e.group==""?e.Section:e.group,19,ink,TextAnchor.MiddleRight);
            Fill(new Rect(54,y+83,742*t,4),i==2?red:Accent(i));
            if(e.id=="schedule"){Schedule(y);return;}
            if(e.id=="sim"){Simulator(y);return;}
            if(e.id=="chart"){Chart(y);return;}
            if(e.id=="career" || e.id=="crew" || e.id=="inmate"){Profile(e,y);return;}
            var r=Data.Get(e.id);
            bool mesh=HasMesh(e.id) || preview!=null;
            float x=mesh?385:62,w=mesh?410:726;
            if(mesh) Exhibit(e,y);
            float pos=y+114;
            void Block(string label,string message,Color c)
            {
                if(string.IsNullOrEmpty(message))return;
                if(label!=""){Text(new Rect(x,pos,w,30),label,18,red);pos+=34;}
                lettering.fontSize=23;
                var height=lettering.CalcHeight(new GUIContent(message),w)+12;
                Text(new Rect(x,pos,w,height),message,23,c,TextAnchor.UpperLeft);
                pos+=height+15;
            }
            string source=e.Section switch
            {
                "侍从任务"=>"去哪儿办","物品图鉴" or "设备" or "设施"=>"去哪儿找",
                "纪念印章"=>"怎么拿到这枚印章",_=>"什么时候会遇上"
            };
            Block(source,e.hint,ink);
            if(e.group!="纪念印章")Block(e.Section switch {
                "侍从任务"=>"照这个顺序做","物品图鉴" or "设备" or "设施"=>"怎么用",_=>""
            },e.body,ink);
            if(r?.Level==2 && mesh)
            {
                var stamp=new Rect(74,y+114+(1-t)*20,94,34);
                Fill(stamp,Fade(red,t));
                Text(stamp,e.State(r),19,ivory,Center);
            }
            if(e.story!="")Block("纸边的批注",r==null?"找到它再来看看。":e.story,ink);
            if(e.collectible)Block("你的记录",r==null?e.State(r):e.group is "纪念印章" or "事件" or "灾害"?e.State(r):e.group=="侍从任务"?"做完过 "+r.uses+" 次":e.group=="刑级"?$"获得 {r.pickups} 次 · 特殊行动 {r.uses} 次":$"拿到过 {r.pickups} 次，用过 {r.uses} 次",ink);
            if(i==0 || e.group=="设备")
            {
                float at=mesh?y+460:Mathf.Max(pos,y+305);
                Demo(e,new Rect(55,at,mesh?300:740,130));
                pos=Mathf.Max(pos,at+181);
            }
            detailHeight=Mathf.Max(0,pos-y+20-Height);
        }
        void Exhibit(ArchiveEntry e,float y)
        {
            var box=new Rect(50,y+110,300,300);
            var ink=Ink(e.chapter);
            Fill(box,Fade(ink,.08f));
            if(e.chapter==2)
                for(int j=0;j<12;j++) Fill(new Rect(58,y+126+23*j,j%3==0?50:22,2),Fade(ink,.4f));
            var picture=preview!=null?preview.Image:Picture(e.id);
            bool locked=e.collectible && Data.Get(e.id)==null;
            if(picture)GUI.DrawTexture(box,picture,ScaleMode.ScaleToFit,true,0,locked?new Color(.12f,.12f,.12f,.6f):Fade(Color.white,Mathf.Clamp01((Time.unscaledTime-openedAt)/.27f)),0,0);
            if(e.chapter==2)
            {
                Fill(new Rect(92,y+368,216,34),Ink(2));
                Text(new Rect(92,y+368,216,34),"N C   /   "+Data.number,18,ivory,Center);
            }
            if(e.chapter==3)Fill(new Rect(50,y+110+Mathf.Repeat(Time.unscaledTime*70,298),300,2),Fade(Accent(3),.76f));
            Text(new Rect(50,y+411,300,42),preview==null?"发现后可旋转查看":"拖动旋转 · 滚轮缩放 · 双击复位",17,ink,Center);
        }
        void Demo(ArchiveEntry e,Rect box)
        {
            string[] steps=(e.id switch {
                "SpaceVacuum"=>"对准它|按住 F|吸走",
                "SpaceBrush"=>"趁没干|按住 F|刷净",
                "plate" or "hammer"=>"F 装板|Tab|F 维修",
                "SpaceAED"=>"E 救援|连电极|确认",
                "spacePanel"=>"E 掀盖|选绿灯|选橙灯",
                "spaceFilter"=>"转出电力|接通净化|污染减耗",
                "oxygen"=>"B 舱送电|E 查看|E 确认",
                "shelter"=>"进入 B|关门|屏蔽",
                "capsule"=>"进胶囊|C 排便|V 排尿",
                "rail"=>"E 抓|Space|松开",
                "door"=>"对面板|E|穿舱",
                "seat"=>"C 落座|C 排|F 擦",
                "hands"=>"E 拿|Tab 切|F 用",
                "body"=>"到出口|便意 40|C 排",
                "clean"=>"认色|查干湿|选工具",
                "score"=>"确认颜色|清残留|比面积",
                _=>"J 展开|数字选|跟导航"}).Split('|');
            float u=Mathf.Repeat(Time.unscaledTime*.87f,3);
            float phase=u/3;
            var pen=Ink(e.chapter);
            float mx=box.center.x, top=box.y+135;
            // Three instruction frames share a moving schematic on the same sheet.
            if (e.id is "SpaceVacuum" or "SpaceBrush")
            {
                bool brush=e.id=="SpaceBrush";
                if(brush) Fill(new Rect(mx-115,top+30,230,3),pen);
                for(int n=0;n<5;n++)
                {
                    float k=Mathf.Clamp01(phase*2-n*.16f);
                    if(k>=1)continue;
                    float sx=mx-97+n*32;
                    float sy=brush?top+18:top+Mathf.Sin(n+phase*5)*12;
                    Fill(new Rect(brush?sx:Mathf.Lerp(sx,mx+64,k),sy,11,10),Fade(red,1-k));
                }
                Icon(new Rect(brush?mx-120+phase*192:mx+57,top-20,48,48),brush?"sweep":"grab",pen);
            }
            else if(e.id is "plate" or "hammer")
            {
                Fill(new Rect(mx-95,top,190,21),Fade(pen,.22f));
                Fill(new Rect(mx-27,top,54,21),red);
                Fill(new Rect(mx-38-Mathf.Max(0,1-phase*3)*90,top-5,76,32),pen);
                if(u>=1)Icon(new Rect(mx-15,top-11+5*Mathf.Sin(20*u),30,30),u>2.6f?"check":"use",Accent(3));
            }
            else if(e.id is "shelter" or "capsule" or "door")
            {
                float gap=Mathf.Clamp01(2-u)*53;
                Icon(new Rect(mx-19-Mathf.Max(0,1-u)*105,top-11,38,38),e.id=="capsule"?"drop":"hand",red);
                Fill(new Rect(mx-gap-58,top-12,58,44),Fade(pen,.82f));
                Fill(new Rect(mx+gap,top-12,58,44),Fade(pen,.82f));
            }
            else if(e.id=="SpaceAED")
            {
                for(int n=0;n<2;n++)
                {
                    float at=mx+(n==0?-50:50);
                    Fill(new Rect(at-13,top-5,26,26),Fade(pen,.2f));
                    float q=Mathf.Clamp01(u-n);
                    Fill(new Rect(at-10+(1-q)*(n==0?-52:52),top-2,20,20),q==1?pen:red);
                }
                if(u>=2)Icon(new Rect(mx-18,top-8,36,36),"check",red);
            }
            else
            {
                float width=box.width*.65f;
                Fill(new Rect(mx-width*.5f,top,width,14),Fade(pen,.17f));
                Fill(new Rect(mx-width*.5f,top,width*(e.id=="score" || e.id=="clean"?1-phase:phase),14),e.id=="body" && phase>.8f?red:pen);
                if(e.id=="body")Fill(new Rect(mx,top-8,3,30),red);
            }
            for(int j=0;j<3;j++)
            {
                float w=box.width/3;
                var ink=Ink(e.chapter);
                var c=(int)u==j?red:Fade(ink,.56f);
                Icon(new Rect(box.x+w*(j+.5f)-22,box.y+12,44,44),j==0?"look":j==1?"hand":"check",c);
                Text(new Rect(box.x+w*j,box.y+56,w,45),steps[j],18,c,Center);
            }
            Fill(new Rect(box.x,box.y+104,box.width*u/3,3),red);
        }
    }
}
