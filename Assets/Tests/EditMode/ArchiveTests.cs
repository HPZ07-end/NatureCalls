using System.IO;
using System.Linq;
using NatureCalls.Archive;
using NatureCalls.Core;
using NatureCalls.Map;
using NatureCalls.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NatureCalls.Tests
{
    public class ArchiveTests
    {
        [Test] public void PagesSeparateTasksFromItemsAndHistory()
        {
            foreach(var e in ArchiveCatalog.All)
                CollectionAssert.Contains(ArchiveCatalog.Sections[e.chapter],e.Section,e.id);
            foreach(var e in ArchiveCatalog.All.Where(e=>e.chapter==1 && e.collectible))
                Assert.AreEqual(e.group=="侍从任务"?"侍从任务":"物品图鉴",e.Section,e.id);
            var used=new Record{uses=1};
            Assert.AreEqual("已完成",ArchiveCatalog.Find("BA-03").State(used));
            Assert.AreEqual("未完成",ArchiveCatalog.Find("BA-03").State(null));
            Assert.AreEqual("已使用",ArchiveCatalog.Find("Mop").State(used));
            Assert.AreEqual("已获得",ArchiveCatalog.Find("medal0").State(used));
            Assert.AreEqual("对局记录",ArchiveCatalog.Find("career").Section);
        }
        [Test] public void GuideKeepsTasksInOrderAndOutOfCollectionCounts()
        {
            var catalog=ArchiveCatalog.All;
            Assert.AreEqual(126,catalog.Count(e=>e.collectible));
            foreach(var id in new[]{"duties","spray","rewards","sentence","relief","checkin","mopping","flight","air","alarm"})
                Assert.False(ArchiveCatalog.Find(id).collectible,id);
            foreach(var e in catalog.Where(e=>e.group=="侍从任务"))
            {
                StringAssert.Contains("1.  ",e.body);
                StringAssert.DoesNotContain("→",e.body);
                StringAssert.DoesNotContain("〔",e.body);
            }
            var roll=ArchiveCatalog.Find("BA-03");
            StringAssert.Contains("厕间",roll.hint);
            Assert.Less(roll.body.IndexOf("取下空纸芯"),roll.body.IndexOf("安装到纸架"));
            StringAssert.Contains("3.  空手，调整厕纸卷方向",roll.body);
            StringAssert.DoesNotContain("0.45 秒",ArchiveCatalog.Find("tool.cloth").body);
        }

        [Test] public void CatalogMatchesGame()
        {
            var a=ArchiveCatalog.All;
            Assert.AreEqual(a.Count,a.Select(e=>e.id).Distinct().Count());
            var tasks=AssetDatabase.LoadAssetAtPath<PalaceTaskCatalog>("Assets/Settings/PalaceTasks/PalaceTaskCatalog.asset");
            CollectionAssert.AreEquivalent(tasks.Definitions.Select(d=>d.TaskId),a.Where(e=>e.group=="侍从任务").Select(e=>e.id));
            foreach(var spec in Facility.PalaceItemConfig.Current.items)
            {
                Assert.AreEqual(spec.label,ArchiveCatalog.Find(spec.model).title);
                Assert.True(ArchiveModels.Library.parts.Exists(p=>p.id==spec.model && p.mesh));
            }
            Debug.Log("Annals count "+a.Count+" collectibles "+a.Count(e=>e.collectible));
            var table=new PrisonDay(Resources.Load<MapCatalog>("MapCatalog").Resolve("Assets/Scenes/Prison.unity").PrisonSettings).Timetable;
            CollectionAssert.AreEqual(new[]{19.5f,197f,367f,424f},table.Where(p=>p.Checked).Select(p=>p.Check));
            Assert.AreEqual(490,table.Last().End);
        }
        [Test] public void RollingHistoryKeepsTotalsAndModes()
        {
            var d=new ArchiveProgress();
            for(int i=0;i<40;i++) d.Start(new Journey{map="Prison",online=i%2==0,starts=1,area=i,seconds=i});
            Assert.AreEqual(30,d.history.Count);
            Assert.AreEqual(20,d.Sum("Prison",true).starts);
            Assert.AreEqual(1,d.Sum("Prison",false).area);
            Assert.AreEqual(0,d.Sum("Prison",true).area);
            Assert.AreEqual("模范犯人",new Journey{labor=2}.Verdict);
            Assert.AreEqual("建议延长刑期",new Journey{locks=3}.Verdict);
        }
        [Test] public void AtomicSaveAndBackup()
        {
            string path=Path.Combine(Application.temporaryCachePath,System.Guid.NewGuid()+".json");
            try
            {
                var d=new ArchiveProgress();
                Assert.True(d.Grant("Stamp",false));
                Assert.False(d.Grant("Stamp",true));
                Assert.AreEqual(2,d.Get("Stamp").Level);
                d.Start(new Journey{map="Palace",online=true,starts=1});
                Assert.True(ArchiveSaveService.Write(path,d));
                d.Get("Stamp").viewed=true;
                Assert.True(ArchiveSaveService.Write(path,d));
                Assert.True(ArchiveSaveService.Load(path).Get("Stamp").viewed);
                File.WriteAllText(path,"{}");
                var recovered=ArchiveSaveService.Load(path);
                Assert.False(recovered.Get("Stamp").viewed);
                Assert.AreEqual(1,recovered.Sum("Palace",true).starts);
                File.WriteAllText(path,"{\"version\":0,\"entries\":[]}");
                var migrated=ArchiveSaveService.Load(path);
                Assert.AreEqual(1,migrated.version);
                Assert.IsNotEmpty(migrated.number);
                File.WriteAllText(path,"{\"version\":2,\"entries\":[]}");
                Assert.IsFalse(ArchiveSaveService.Write(path,ArchiveSaveService.Load(path)));
            }
            finally {foreach(string suffix in new[]{"",".tmp",".bak"}) File.Delete(path+suffix);}
        }
    }
}
