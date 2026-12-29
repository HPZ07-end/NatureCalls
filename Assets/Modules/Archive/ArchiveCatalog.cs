using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.Archive
{
    public sealed class ArchiveEntry
    {
        public string id, title, group, body, story, hint;
        public int chapter;
        public bool collectible;
        public string PreviewText
        {
            get
            {
                int end=body.IndexOfAny(new[]{'。','？','！','\n'});
                if(end>=0 && end<26)return body.Substring(0,end+1);
                return body.Length>26?body.Substring(0,26)+"…":body;
            }
        }

        public string Section => chapter switch
        {
            0 => "操作指南",
            1 when group=="侍从任务" => "侍从任务",
            1 => collectible ? "物品图鉴" : "宫殿玩法",
            2 => collectible ? group : "监狱作息",
            3 => collectible ? group : "生存指南",
            _ => collectible ? "纪念印章" : "对局记录"
        };
        public string State(Record r) => Section switch
        {
            "侍从任务" => r==null?"未完成":"已完成",
            "纪念印章" => r==null?"未获得":"已获得",
            "事件" or "灾害" => r==null?"未经历":"已经历",
            "刑级" => r==null?"未担任":"已担任",
            _ => !collectible?"查阅":r==null?"待发现":r.Level==2?"已使用":"已发现"
        };
    }

    public static class ArchiveCatalog
    {
        public static readonly string[] Titles={"新手入门","宫殿侍从","监狱犯人","空间站船员","个人履历"};
        public static readonly string[][] Sections={
            new[]{"操作指南"}, new[]{"宫殿玩法","侍从任务","物品图鉴"},
            new[]{"监狱作息","刑级","设施","事件"}, new[]{"生存指南","设备","灾害"},
            new[]{"对局记录","纪念印章"}
        };
        static List<ArchiveEntry> entries;
        public static IReadOnlyList<ArchiveEntry> All => entries ??= Build();
        public static ArchiveEntry Find(string id) => All.FirstOrDefault(e=>e.id==id);
        public static string Tool(string id) => id switch {"mop"=>"Mop","paper_roll"=>"PaperRoll","wrench"=>"Wrench",_=>"tool."+id};

        static string Room(string key)=>Tasks.PalaceTaskManager.RoomLabel(key,key);

        // AnnalsSetup exports the same steps and tool IDs as the in-game notebook.
        static string Instructions(string id,string steps)
        {
            var lines=steps.Split(" → ").Select((step,index)=>{
                var pair=step.Split(" · ");
                string action=pair[^1].Replace("〔装〕","").Replace("〔放〕","");
                var repeat=action.Split('×');
                if(repeat.Length==2)action=$"{repeat[0]}，一共做 {repeat[1]} 次";
                string hand=pair.Length==1?"":pair[0]=="空手"?"空手，":action.Contains(pair[0])?"":$"拿好{pair[0]}，";
                return $"{index+1}.  {hand}{action}。";
            });
            string intro=id=="BA-03"?"纸架上只剩个空纸芯了。趁陛下还没发现，赶紧换一卷。\n\n":"";
            return intro+string.Join("\n",lines)+"\n\n空手时按住 E，用工具时按住 F。要摆东西就按 E。要做几次，就松开再按几次。手记上打了勾，这件差事就办妥了。";
        }

        static string ToolJobs(string jobs)
        {
            return string.Join("\n",jobs.Split('。').Select(job=>{
                var fields=job.Split(" · ");
                if(fields.Length!=3)return job;
                var room=fields[0].Split(' ',2);
                string action=fields[2].Replace("〔装〕","").Replace("〔放〕","");
                int duration=action.LastIndexOf(' ',action.Length-2);
                if(action.EndsWith(" 秒") && duration>=0)action=action.Substring(0,duration);
                return $"{Room(room[^1])}的{fields[1]}：{action}。";
            }).Distinct());
        }

        static List<ArchiveEntry> Build()
        {
            var list=new List<ArchiveEntry>();
            int chapter=0;
            void Add(string id,string name,string text,string group="",string hint="",string story="") =>
                list.Add(new ArchiveEntry{id=id,title=name,body=text,chapter=chapter,group=group,hint=hint,story=story,collectible=hint.Length>0});
            Add("score","这游戏到底怎么玩？","找个厕所，拉完，擦干净，冲水。听起来很简单吧？\n\n等你跑到门口，可能有人已经坐下了。等他出来，马桶堵了。好不容易轮到你，卷纸又不见了。\n\n没忍住也能补救。认准自己的颜色，赶紧把留在外面的屎清掉。最后比谁留下的面积小，一样大就并列。\n\n在地上，同一个人的屎叠在一起只算一次。到了太空，飘着的、粘在墙上的都算。就算空间站没撑住，也照样排名。");
            Add("body","我怎么知道自己想拉了？","看看屏幕上的肠道。等东西挤到出口，便意到了 40，就能按 C 了。先找好厕所再试！\n\n肠道一共 64 格，连着塞满 32 格，你就走不快了。全塞满了会肚子疼，再憋上 5 秒，身体可能就替你做决定了。\n\n看得想吐？转过头，离那摊东西远一点，等自己缓过来。镇定耗光了可就真吐了。");
            Add("seat","第一次上厕所","先走到空马桶跟前，正对着它。隔着半间屋子按 C，你就得自己擦地了。\n\n按 C 坐下。坐稳了，有便意再按一次 C。\n拉完按住 F，够得着卷纸就会自动拿来擦。\n擦干净了，按 E 站起来。\n对准冲水按钮，再按 E。\n\n手边没纸，手又空着？按住 F 也能擦。只是这只手就脏了。");
            Add("hands","两只手怎么换着用？","对准东西按 E 拿起来，再按一次就能放下。手里只有淡淡的影子？那是让你看拿起来会是什么样，还没拿到呢。\n\n按 Tab 换手，按 F 用手里的东西。\n\n想扔出去就按住 E，瞄准，松手。临时改主意了，按 Esc。至于扔给谁，就看你们的交情了。");
            Add("clean","已经拉在地上了，怎么办？","先看颜色。跟你颜色一样的，就是你的。\n\n在宫殿，趁湿拿拖把拖掉。干了就用刮铲，或者先喷点玫瑰水再拖。\n\n在监狱，拖把只能拖公共区里别人留下的湿便。想清自己的，等劳务时腾出手，刮已经干掉的。\n\n到了太空，飘着的用吸尘器，粘在墙上的趁湿用清洁刷。干透了也算在你头上。");
            Add("hud","我该往哪儿走？","在宫殿按 J 翻开侍从手记，按数字键选件差事，跟着标记走。地方找到了，按 Backspace 就能收起指路标记。\n\n在太空按 1 到 4 看舱图。在监狱轮到你供人时，数字键先用来选人。\n\n忘了按哪个键就按 Esc 看操作。想退出这局，按住 Q 一秒。");
            chapter=1;
            Add("duties","我今天要干什么？","新来的？先看左上角那本侍从手记。陛下今天给你派了五件差事。你可能得去厨房洗盘子，也可能只要换卷厕纸。\n\n按 J 翻开手记，按数字键挑一件，跟着标记走。该拿什么、去哪儿、下一步做什么，手记上都写着。\n\n要是肚子急，先去厕所。盘子又不会自己跑。");
            Add("bells","为什么一直有人敲钟？","陛下每隔两分钟就要查一次活儿。第一次钟响，你得干完一件。第二次钟响，一共得干完两件。提前做的也算。\n\n第六分钟查三件，第八分钟查四件。听完这第四声钟，剩下两分钟就没人催了。\n\n第五件随你。想拿最后一份赏赐，就再辛苦一趟。");
            Add("spray","钟响了，活儿还没干完呢？","还有三秒。快找块空地，别冲着刚擦干净的地毯！\n\n接下来你会一边往前冲，一边往后喷。停不下来，只能拐弯。坐在马桶上也会被顶飞。\n\n少干一件，喷八秒。每多欠一件，再加四秒。沿路留下的，全算你的。");
            Add("rewards","干完活有什么好处？","看见地上那道金光了吗？陛下给你的赏赐就落在那儿。记得过去捡！\n\n第一件是鎏金刮铲，第二件是玫瑰水喷壶。再干一件，就有只发条银龟替你干活了。\n\n第四件是宽头拖把，第五件是王室印章。要是宫里只有你一个人，最后拿到的也是银龟。");
            var cfg=PalaceItemConfig.Current;
            foreach(var p in cfg.items)
            {
                int reward=Array.IndexOf(cfg.rewards,p.model)+1;
                string source=reward>0?$"办完第 {reward} 件差事，去金光底下捡。":Room(p.room)+(string.IsNullOrEmpty(p.extraRoom)?"":" / "+Room(p.extraRoom))+(p.locked?" · 先开锁":" · 柜内");
                string effect=p.model switch {
                    "Key"=>"先关好门、柜子或隔间门，再对准它按 F。能锁一次，也能开一次。",
                    "Weight"=>"按住 E 瞄准，松手扔出去。砸得够快就能把人砸晕。记得捡回来。",
                    "Scraper"=>"拖不动了？对准那一摊按住 F，干的湿的都能刮，旁边一米内的也能带走。干的得多刮一会儿。",
                    "Sprayer"=>"地上的屎干了，拖把拖不动？对准它按 F 喷点玫瑰水。等它湿了，换拖把再拖。",
                    "Turtle"=>"按 F 把它放下来。接下来 20 秒，它会在你身边 9 米内找你留下的屎。干湿都吃，吃完歇一会儿。",
                    "WideMop"=>"对准湿的那一摊按住 F。拖一下，旁边那一片也跟着干净了。用完还能接着拖。",
                    "Stamp"=>"对准自己留下的屎按 F。这一盖，周围两米内你留下的屎就算在离它最近的别人头上了。单人时改发银龟。",
                    _=>$"按 F 喝下去。接下来 {p.seconds} 秒，你{(p.move!=0?"走路":"排便")}的速度会变成平时的 {1+p.move+p.release:0.##} 倍。重复喝只能续时间，反着喝会抵消。"};
                string story=p.model switch {
                    "Coffee"=>"国宴允许迟到。前提是您赶在陛下发现以前抵达。",
                    "Calm"=>"宫廷医师建议从容赴死。瓶上只印了前半句。",
                    "Laxative"=>"御医许诺今日事今日毕。他确实办到了。",
                    "Relief"=>"王室擅长延期。连肠道也获准列席议会。",
                    "Key"=>"每扇门都有自由。行使自由的钥匙由专人保管。",
                    "Weight"=>"原用于镇住公文。偶尔也镇住递送公文的人。",
                    "Scraper"=>"史官最珍爱的工具。昨夜的事，今晨可以从未发生。",
                    "Sprayer"=>"宫廷里最昂贵的香水，最终还是用在了地板上。",
                    "Turtle"=>"前任清洁主管留下的唯一继承人。它从不过问污渍的来历。",
                    "WideMop"=>"两名侍从的编制，最后批下来一根柄。",
                    "Stamp"=>"史实可以商议。落款一经盖印，概不退换。",_=>""};
                Add(p.model,p.label,effect+(p.charges>0?$" 一共能用 {p.charges} 次。":""),reward>0?"御赐赏物":"皇家珍品",source,story);
            }
            void Item(string id,string title,string text,string group,string source="宫殿内 · E 拾取")=>Add(id,title,text,group,source);
            Item("PaperRoll","卷纸","拉完按住 F。手边有纸就会自动拿来擦。纸用光了，记得换一卷。","清洁工具");
            Item("Mop","拖把","趁地上还湿，对准它按住 F。到了监狱，只能拖公共区里别人留下的。","清洁工具");
            Item("Plunger","疏通器","对准堵住的马桶按 F，等一下再来，一共四次。要是管道坏了，还得另外修。","维修工具");
            Item("Wrench","扳手","修接头或调节器之前，先关水。再对准坏的地方按住 F。冲水把手坏了也能用它修。","维修工具");
            Item("Screwdriver","螺丝刀","站到够得着吊灯的地方，对准坏掉的部位按住 F 六秒。","维修工具");
            Item("Bucket","水桶","对着水槽按 F 接水，最多装三升。按 E 打开马桶水箱盖，再按 F 加水。也可以往倒灌的地方倒。","清洁工具");
            Item("StepStool","脚凳","够不着？找块空地按 F 放下脚凳，跳上去再试。","侍从用品");
            Add("plumbing","谁把马桶弄堵了？","先别急着按冲水按钮。看看马桶里堆了多少，再看看水箱里有没有水。\n\n没水就去查阀门。马桶和洗手盆用的是同一套水管。堵了就找疏通器。\n\n按 E 冲水只能安全冲走最新的一份。要是已经堆了好几份，这一冲，整个屋子都得遭殃。");
            foreach(var line in Resources.Load<TextAsset>("Annals").text.Split('\n'))
            {
                var a=line.Trim().Split('|');
                if(a.Length!=4) continue;
                if(a[0].StartsWith("tool."))
                {
                    string id=Tool(a[0].Substring(5));
                    var same=list.Find(e=>e.id==id);
                    string jobs=ToolJobs(a[3]);
                    if(same!=null) same.body+="\n\n"+jobs;
                    else Item(id,a[1],"拿在手里，对准手记标出的地方按住 F。\n\n"+jobs,"侍从用品","接到这件差事后，跟着手记的标记找。");
                }
                else Add(a[0],a[1],Instructions(a[0],a[3]),"侍从任务",Room(a[2])+" · "+a[0]);
            }
            chapter=2;
            Add("sentence","我被判了什么刑？","先翻翻自己的登记表，再去「刑级」那页看清楚。\n\n拘役？算你走运，随时能上厕所。查人时别忘了回岗亭那头。\n\n终身监禁？起床站黄线，放茅排队，劳务得交差。\n\n死刑？四号牢房归你。那儿有个便桶。至于墙角那块地……你可以试着挖挖看。");
            Add("relief","什么时候能上厕所？","听见放茅就去排队。总共两个坑，前面的人不起来，后头的人都得等。\n\n判了终身，碰上有人占着坑还没拉，你又比他急？等自己能拉了，空着手按 E，试试能不能把他挤下去。\n\n坐上去也别光顾着歇脚。累计十五秒没拉，狱警就把你赶下来了。");
            Add("checkin","查人了，我该去哪儿？","先看你判了什么刑。起床查人，终身监禁得站回自己牢房的黄线。拘役回岗亭那头或洗衣区。四号室的死刑犯这回不用到。\n\n翻到「作息与查人」，选自己的刑级，拖动时间条。红线就是检查的时刻。提前回去，别掐着点。\n\n人没到，或是让狱警在地道里逮着了，都得关十五秒禁闭。");
            Add("mopping","为什么拖不掉我自己的？","这里的拖把只管公共区里别人留下的湿便，还只能拖掉一半。剩下的当场就干了。\n\n想清自己的？只要你没判拘役，等到劳务时间，先把屁股擦干净，再腾出手，对准干掉的那摊按住 F。刮一次，少一半。\n\n记得赶在验收前干完。不然下回放茅，别人可就排到你前头了。");
            Add("lights","熄灯了，终于能睡了？","最后一次放茅，能拉就赶紧拉。\n\n开局八分十秒一到，灯灭了，手上的事也全停了。肚子里已经能拉出来的，全落在你自己的床上，照样算进排名。\n\n明天还得睡这张床。");
            Add("inmate","个人犯人登记表","照片取自当前装束。履历按入狱时的模式分别存放。");
            Add("schedule","作息与查人","先选刑级，再拖时间条。红线就是检查的时刻。");
            Add("Detained","拘役","你随时都能进厕所。到了劳务时间，正门还只放你进去。查人时别忘了回岗亭附近或洗衣区。\n\n别人留下的湿便会挡住你。拖把在别人手里？腾只手出来，走到他身边一米半以内按 E 就能夺过来。拖地可不会让你自己少算面积。","刑级","入狱时分配，也可能中途换级");
            Add("Lifer","终身监禁","起床站到自己牢房的黄线上。劳务验收前，记得空手按住 F 刮一次干掉的屎。\n\n放茅要排队。你已经能拉、又比坑上那位更急，而他还没开始拉？空着手按 E 就能挤他下来。\n\n小心脚下。踩了别人留下的湿便，接下来的脚印可算你的。","刑级","入狱时分配，也可能中途换级");
            Add("Condemned","死刑","四号牢房归你。起床查人不用到，脚下的湿便也挡不住你。劳务时，想刮就刮。\n\n只有你能端走便桶。屋里还有根绳，拉一下，二号坑就堵了。想抄近路去厕所？试试挖地道。走正门还是得等放行。","刑级","换了刑级，记得换牢房");
            Add("pit","占着坑不拉会怎样？","累计十五秒没拉，狱警就会把你赶下来，接下来十秒不许坐。想把计时清零，得离开坑位超过十秒。\n\n还有，坑里凑到第四份就会炸。别问我是怎么知道的。","事件","坐上坑位");
            Add("ChamberPot","便桶","谁都能用。把桶放地上，挨近些，离桶别超过七十厘米。装到第四份，整桶都得洒。\n\n只有死刑犯能按 E 端起来看装了几份。对着没人用、没堵的坑按 F 倒进去。没对好就全泼在面前，谁拉的还算谁的。","设施","四号牢房");
            Add("rope","拉绳","判了死刑，门锁着或是到了劳务时间，就能在四号牢房按 E 拉这根绳。\n\n二号坑会堵住。要是上头还坐着个没拉完的，你俩就得换刑级。","设施","二号坑还没堵的时候");
            Add("dig","地道与供人","在四号牢房按住 E，每两秒挖一下，十下就能直通厕所。查人之前赶紧出来！地道会被填上，人在里头还得被押回去。\n\n轮到你供人时，十秒内按数字键选一个终身监禁的跟你换刑级。没选就随机挑一个。","事件","在四号牢房动手挖地道");
            Add("lock","禁闭与排队","查人没到、躲在地道里，或是在亮处主动拉在桶外，都可能被押回去关十五秒。刚解禁错过查人，还有八秒补到。\n\n放茅迟到就排后面。后两轮，先交差的人先走，每隔三秒半放一个。","事件","被狱警押回去");
            Add("labor","干活还能换刑级？","除了拘役，劳务时都能空手按住 F 刮干掉的屎。先擦净自己，再去走廊、洗衣区或死囚室。一次刮掉一半，帮别人清也能抵自己的。\n\n查人时，公共区里谁留下的湿便和新印子最多、又够一平方米，谁就跟拘役换。\n\n没人够数，拘役又一摊没拖？要是他刚才没换过级，地上还留着别人的湿便，最先交差的终身犯就有机会跟他换。","事件","劳务时刮过一次干便");
            chapter=3;
            Add("flight","我怎么停不下来？","刚上站的都这样。松开方向键，人还会往前飘。往反方向推一把，或者找根扶手抓住。\n\n靠近扶手按 E，转向你想去的地方。按住 Space 蓄力，松手就能把自己弹出去。想先留在这儿，按 E 取消。\n\n听到变轨预警？十秒内抓牢扶手或躲进厕所胶囊。撞得太快会掉 5 点血，工具和脏东西也会飘过来。");
            Add("toiletSpace","在太空怎么上厕所？","A 舱和 C 舱各有一个厕所胶囊，D 舱有两个。先飘进去，确认你已经从里面往外看了。门关上了，可不代表你人在里头。\n\n按 C 排便，尿意到 30 后按 V 排尿。通电时，尿会存进全站共用的罐子里。断电也能进去躲变轨，可别指望它抽水。\n\n相信我，你不会想追着自己的屎满舱飞的。");
            Add("air","为什么要把尿攒起来？","因为咱们还得喘气。胶囊里收起来的尿，能拿到 D 舱尽头的制氧站换空气。\n\n先到 B 舱驾驶台按 E 掀盖。按 E 选一座通电又没人的厕所，再对准制氧机按 E。换完电要等十五秒才能再换。\n\n去 D 舱按 E 看储尿量。有尿、空气没满，再按 E 确认，等三秒。\n\n五台设备只有三路电。给净化器通电，污染耗气减半，账上的屎可没少。");
            Add("float","有东西飘过来了！","去 D 舱拿工具。还在飘的，用吸尘器吸回来。已经粘上墙的，换清洁刷，趁湿刷掉。\n\n靠近一点，对准它按住 F。刷到一半别松手，停久了就得从头刷。\n\n干透了可就麻烦了。它还算在留下它的人头上。");
            Add("alarm","警报响了，往哪儿跑？","辐射要来了？你有十五秒，快去 B 舱。进屏蔽舱，关好门，等辐射过去。\n\n陨石撞上来了？等撞击结束，小心破口把五米内的工具和脏东西吸过去。先装钢板，再用锤子修牢。\n\n有人倒下了？去 B 舱壁柜取 AED，带到队友身边，按 E 接好两片电极，再确认。下回说不定就轮到他救你了。");
            Add("crew","船员档案","空气和尿全站共用，屎各算各的。看看你救过几个人，制了多少氧。");
            Add("chart","空间站结构图","点一下你要去的舱，看看里面有什么、从哪儿进。");
            Add("sim","生命维持模拟器","拖动滑块，算算这些尿能换多少空气。放心，纸上试试不费尿。");
            void Device(string id,string name,string where,string how)=>Add(id,name,how,"设备",where);
            Device("SpaceVacuum","吸尘器","D 舱工具区","离它三米以内，对准飘着的东西按住 F。吸到的尿会存起来制氧。已经粘在墙上了？换清洁刷。");
            Device("SpaceBrush","清洁刷","D 舱工具区","凑到三米以内，趁墙上那摊还没干，按住 F 刷干净。中途换人，或是停了半秒多，就得从头刷。干透了照样算面积。");
            Device("plate","钢板","D 舱工具区","A、C 或 D 舱的墙漏了？拿钢板对准高处的破口，按 F 装上。对齐后再换锤子，光盖上钢板还没修好。");
            Device("hammer","锤子","D 舱工具区","先盖好钢板，再对准破口按住 F 三秒。别敲一半就走，停久了得重新来。");
            Device("SpaceAED","AED","B 舱壁柜","拿上 AED，对准倒下的队友按 E。照着标记接好两片电极，按确认，等他醒来。人要是飘走了，救援就断了。");
            Device("oxygen","制氧站","D 舱尽头","先在 B 舱驾驶台给制氧机通电，再按 E 看看还剩多少尿。有尿、空气又没满，就再按一次 E。等三秒，每单位尿能换回 0.2 单位空气。");
            Device("capsule","厕所胶囊","A、C 舱各一个，D 舱两个","先确认自己已经从胶囊里面往外看。光把门关上可不算进去。按 C 拉屎，尿意到 30 再按 V 撒尿。断电时不抽吸。恢复供电时，还飘在原胶囊里的排泄物会被吸走。");
            Device("shelter","屏蔽舱","B 舱中枢","听见辐射预警，赶紧进 B 舱的屏蔽舱，把屏蔽门关好。辐射持续十秒，站在门边可躲不过去。");
            Device("rail","扶手","各舱的墙上","靠到 1.8 米以内，按 E 抓住扶手，转向要去的地方。按住 Space 一秒半就蓄满了，松手飞出去。想取消就按 E。");
            Device("door","舱门","B 舱通往 A、C、D 舱","离面板两米以内，按 E 就能穿到另一边。厕所胶囊和屏蔽舱的门要另外开。");
            Add("radiation","辐射预警","还有十五秒！赶快去 B 舱，进屏蔽舱，关好门。","灾害","经历辐射预警");
            Add("meteor","陨石撞击","警报响十五秒后，陨石会接连撞上来，持续五秒。等撞完，去找漏气的地方。先装钢板，再用锤子修。","灾害","经历撞击");
            Add("leak","舱壁泄漏","发现空气掉得快，赶快找破口。算进耗气量的破口，每秒会漏掉 0.5 单位空气。","灾害","见证破口");
            chapter=4;
            Add("career","履历与航次","离线和多人分开统计。选择记录查看时间线。");
            string[] medals={"体面人|正式结算零残留","有失体统|宫殿欠差喷射","陛下的好帮手|单局完成五项","欲加之罪|多人成功转移残留","龟途漫漫|银龟清理成功","铁窗泪|首次禁闭","大起大落|一局三种刑级","劳动最光荣|一局两次实际劳务","循环经济|成功利用储尿制氧","太空清道夫|单局清除五片污染","今天谁也不能死|多人救援后空间站坚持到结束","文明的尽头|三图多人第一","来过，但没有留下痕迹|三图正式零残留"};
            for(int i=0;i<medals.Length;i++)
            {
                var a=medals[i].Split('|');
                Add("medal"+i,a[0],a[1],"纪念印章",a[1]);
            }
            return list;
        }
    }
}
