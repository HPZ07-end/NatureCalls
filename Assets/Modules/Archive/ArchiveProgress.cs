using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace NatureCalls.Archive
{
    [Serializable] public class Record
    {
        public string id;
        public int pickups, uses;
        public bool viewed;
        public int Level => uses > 0 ? 2 : pickups > 0 ? 1 : 0;
    }

    [Serializable] public class Journey
    {
        public string map, date, result, lastRank;
        public bool online;
        public int place, starts, finishes, wins, labor, locks, seats, swaps, rescued, repaired, cleaned, survived;
        public float seconds, oxygen, removed;
        public double area = -1;
        public List<string> notes = new();
        public void Add(Journey j)
        {
            starts += j.starts; finishes += j.finishes; wins += j.wins;
            labor += j.labor; locks += j.locks; seats += j.seats; swaps += j.swaps;
            rescued += j.rescued; repaired += j.repaired; cleaned += j.cleaned; survived += j.survived;
            seconds += j.seconds; oxygen += j.oxygen; removed += j.removed;
            if (j.area >= 0 && (area < 0 || j.area < area)) area = j.area;
            if (!string.IsNullOrEmpty(j.lastRank)) lastRank = j.lastRank;
        }
        public string Verdict => locks >= 3 ? "建议延长刑期" : locks >= 2 ? "屡教不改" :
            locks == 1 ? "重点观察" : labor >= 2 ? "模范犯人" : "表现良好";
        public string Best => area < 0 ? "未记录" : area.ToString("0.0000")+" m²";
    }

    [Serializable] public class ArchiveProgress
    {
        public int version = 1;
        public List<TutorialProgress> lessons = new();
        [NonSerialized] internal bool readOnly;
        public string number = Guid.NewGuid().ToString("N").Substring(0,8).ToUpperInvariant();
        public bool mute;
        public float position;
        public string anchor;
        public List<Record> entries = new();
        public List<Journey> totals = new(), history = new();
        public Record Get(string id) => entries.Find(x=>x.id==id);
        public bool Grant(string id, bool use)
        {
            var r = Get(id);
            if (r == null) entries.Add(r = new Record {id=id});
            bool first = r.Level == 0;
            if (use) r.uses++; else r.pickups++;
            return first;
        }
        public Journey Sum(string map, bool online)
        {
            var all = new Journey();
            var total = totals.Find(j=>j.map==map && j.online==online);
            if (total!=null) all.Add(total);
            foreach(var j in history) if(j.map==map && j.online==online) all.Add(j);
            return all;
        }
        public void Start(Journey j)
        {
            history.Insert(0,j);
            while(history.Count>30)
            {
                var old=history[history.Count-1];
                var total=totals.Find(x=>x.map==old.map && x.online==old.online);
                if(total==null) totals.Add(total=new Journey{map=old.map,online=old.online});
                total.Add(old);
                history.RemoveAt(history.Count-1);
            }
        }
    }

    public static class ArchiveSaveService
    {
        static string PathName => Path.Combine(Application.isEditor && (Application.isBatchMode || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NATURECALLS_RUN_PATH")))
            ? Environment.GetEnvironmentVariable("NATURECALLS_RUN_PATH") ?? Application.temporaryCachePath
            : Application.persistentDataPath,"annals.json");
        static ArchiveProgress current;
        static ArchiveProgress sandbox;
        internal static void Sandbox(ArchiveProgress progress) => sandbox = progress;
        public static ArchiveProgress Data => sandbox ?? (current ??= Load(PathName));
        public static ArchiveProgress Load(string path)
        {
            foreach(string suffix in new[]{"",".tmp",".bak"})
            {
                try
                {
                    if(!File.Exists(path+suffix)) continue;
                    var s=File.ReadAllText(path+suffix);
                    if(!s.Contains("\"version\"") || !s.Contains("\"entries\"")) continue;
                    var d=JsonUtility.FromJson<ArchiveProgress>(s);
                    if(d==null || d.entries==null)continue;
                    if(d.version>1){return new ArchiveProgress{readOnly=true};}
                    if(d.version==0)
                    {
                        d.history??=new List<Journey>();
                        d.totals??=new List<Journey>();
                        d.version=1;
                    }
                    if(string.IsNullOrWhiteSpace(d.number))d.number=Guid.NewGuid().ToString("N").Substring(0,8).ToUpperInvariant();
                    if(!float.IsFinite(d.position))d.position=0;
                    if(d.version!=1 || d.history==null || d.totals==null ||
                        d.entries.Any(r=>r==null || string.IsNullOrEmpty(r.id)) ||
                        d.history.Concat(d.totals).Any(j=>j==null || j.notes==null)) continue;
                    return d;
                }
                catch(Exception e){ Debug.LogWarning("Annals: "+e.Message); }
            }
            return new ArchiveProgress();
        }
        public static bool Write(string path,ArchiveProgress data)
        {
            try
            {
                if(data.readOnly)return false;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path+".tmp",JsonUtility.ToJson(data));
                if(File.Exists(path)) File.Replace(path+".tmp",path,path+".bak");
                else File.Move(path+".tmp",path);
                return true;
            }
            catch(Exception e){ Debug.LogWarning("Annals: "+e.Message); return false; }
        }
        public static void Save(){ if(sandbox==null && current!=null) Write(PathName,current); }
    }
}
