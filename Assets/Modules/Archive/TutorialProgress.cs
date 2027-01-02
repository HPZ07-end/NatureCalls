using System;
using System.Collections.Generic;

#if UNITY_EDITOR
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("NatureCalls.EditMode")]
#endif

namespace NatureCalls.Archive
{
    [Serializable]
    public sealed class TutorialProgress
    {
        public string id, checkpoint;
        public int version=1, visits, completions;
        public List<string> done=new(), skipped=new();
        public bool Finished => completions>0;
        internal void Mark(string step,bool skip)
        {
            if(skip){if(!skipped.Contains(step))skipped.Add(step);}
            else if(!done.Contains(step))done.Add(step);
        }
    }

    internal sealed class Lesson
    {
        internal readonly int chapter;
        internal readonly string id,title;
        internal readonly string[] labels,keys;
        internal Lesson(int chapter,string id,string title,params string[] steps)
        {
            this.chapter=chapter;this.id=id;this.title=title;
            labels=new string[steps.Length];keys=new string[steps.Length];
            for(int n=0;n<steps.Length;n++)
            {
                var s=steps[n].Split('/');
                keys[n]=id+"."+s[0];labels[n]=s[1];
            }
        }
        internal TutorialProgress Progress
        {
            get
            {
                var list=ArchiveSaveService.Data.lessons??=new();
                var value=list.Find(x=>x!=null && x.id==id);
                if(value==null){value=new TutorialProgress{id=id};list.Add(value);}
                value.done??=new();value.skipped??=new();
                return value;
            }
        }
        internal static readonly Lesson[][] Book={
            new Lesson[]{new(0,"call","自然的召唤","walk/迈出第一步","hands/善用双手","body/认识便意","seat/请坐","clean/善后")},
            new Lesson[]{new(1,"court","王室侍从的一天","book/翻阅侍从手记","job/完成一项委托","gift/领取王室赏赐","bell/应对钟声检查","clean/恢复宫殿整洁"),
                new(1,"pipe","管网维修","tools/拿起扳手","fix/关闭供水阀，修好洗手台"),
                new(1,"clog","疏通马桶","tools/拿起疏通器","fix/清除堵塞"),
                new(1,"drink","御赐饮品","take/拿起咖啡壶","use/品尝咖啡"),
                new(1,"key","宫门与钥匙","take/找到万能钥匙","lock/上锁","open/开锁")},
            new Lesson[]{new(2,"life","高墙之内","rank/确认刑级","line/回到指定黄线","pit/争夺坑位","work/完成劳务","night/熄灯之前"),
                new(2,"short","拘役 · 洗衣区","post/前往岗亭","take/取得拖把","clean/清理他人湿污"),
                new(2,"death","死刑 · 四号房","pot/便桶接取","carry/提起便桶","pour/倒桶","rope/拉绳","dig/开通地道")},
            new Lesson[]{new(3,"orbit","人类最后的文明","fly/适应失重","cycle/循环利用","clean/清理污染","shield/紧急避险"),
                new(3,"patch","舱壁泄漏","kit/拿齐工程工具","plate/安装钢板","seal/锤击封堵"),
                new(3,"aed","AED 救援","take/取得除颤仪","contact/接近伤员","revive/连接并电击")}
        };
    }
}
