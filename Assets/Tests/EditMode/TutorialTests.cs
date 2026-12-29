using System.IO;
using System.Linq;
using NatureCalls.Archive;
using NUnit.Framework;

namespace NatureCalls.Tests
{
    public class TutorialTests
    {
        [Test]
        public void StableKeysAreUnique()
        {
            var lessons=Lesson.Book.SelectMany(group=>group).ToArray();
            Assert.AreEqual(12,lessons.Length);
            CollectionAssert.AllItemsAreUnique(lessons.Select(l=>l.id).ToArray());
            CollectionAssert.AllItemsAreUnique(lessons.SelectMany(l=>l.keys).ToArray());
            foreach(var l in lessons)
            {
                Assert.AreEqual(l.keys.Length,l.labels.Length);
                Assert.That(l.keys.Length,Is.InRange(2,5));
                Assert.True(l.keys.All(k=>k.StartsWith(l.id+".")));
            }
        }

        [Test]
        public void OriginalV1AndSkippedPracticeRoundTrip()
        {
            var path=Path.Combine(Path.GetTempPath(),System.Guid.NewGuid()+".json");
            try
            {
                File.WriteAllText(path,"{\"version\":1,\"number\":\"TEST0001\",\"entries\":[{\"id\":\"Stamp\",\"uses\":2}],\"history\":[{\"map\":\"Palace\",\"notes\":[\"saved\"]}],\"totals\":[{\"map\":\"Space\",\"wins\":3,\"notes\":[]}]}");
                var data=ArchiveSaveService.Load(path);
                ArchiveSaveService.Sandbox(data);
                var l=Lesson.Book[0][0];
                var p=l.Progress;
                p.Mark(l.keys[0],false);p.Mark(l.keys[0],false);
                p.Mark(l.keys[1],true);p.checkpoint=l.keys[1];
                Assert.True(ArchiveSaveService.Write(path,data));
                var restored=ArchiveSaveService.Load(path);
                Assert.AreEqual(2,restored.Get("Stamp").uses);
                Assert.AreEqual("saved",restored.history.Single().notes.Single());
                Assert.AreEqual(3,restored.totals.Single().wins);
                var saved=restored.lessons.Single();
                CollectionAssert.AreEqual(new[]{l.keys[0]},saved.done);
                Assert.AreEqual(l.keys[1],saved.skipped.Single());
                Assert.AreEqual(l.keys[1],saved.checkpoint);
                Assert.False(saved.Finished);
            }
            finally
            {
                ArchiveSaveService.Sandbox(null);
                foreach(var suffix in new[]{"",".bak",".tmp"}) File.Delete(path+suffix);
            }
        }
    }
}
