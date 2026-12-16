using UnityEngine;
using System;
using UnityEditor.SceneManagement;
using UnityEditor;
using System.Linq;
using NatureCalls.Facility;

namespace NatureCalls.Editor
{
    public static partial class PalaceBuilder
    {
        // One-off migration of the previously saved scene, preserving its original object IDs.
        public static void FinishSync()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var root=GameObject.Find("Palace").transform;
            var art=root.Find("Palace art");
            foreach(var window in art.GetComponentsInChildren<Curtain>())
            {
                window.Slide.SetOpen(false,true);
                window.Slide.Configure(window.transform.Find("Left curtain"),window.transform.Find("Right curtain"),.60f,true,.60f);
                EditorUtility.SetDirty(window.Slide);
            }
            foreach(var zone in Zones)
            {
                var room=art.Find(zone.Name);
                if(zone.Name is "Music room" or "Chapel")
                {
                    var cols=room.Cast<Transform>().Where(t=>t.name=="FlutedColumn").ToArray();
                    if(cols.Length!=2)throw new InvalidOperationException(zone.Name);
                    foreach(var col in cols)
                    {
                        var p=col.localPosition;
                        p.x=zone.Bounds.center.x+Mathf.Sign(p.x-zone.Bounds.center.x)*2.48f;
                        col.localPosition=p;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(col);
                    }
                }
                if(!zone.Name.StartsWith("Guest") && zone.Name is not ("Second bedroom" or "Royal suite" or "Bedchamber"))continue;
                foreach(var light in room.GetComponentsInChildren<Light>().Where(l=>l.name=="Reflected light"))
                {
                    var p=light.transform.position;
                    p.y=zone.Elevation+zone.Spring-.67f;
                    light.transform.position=p;
                    light.intensity=.87f;
                }
            }
            using(new Map.PalaceLighting.Override(root.GetComponent<Map.PalaceLighting>().Pipeline)) RoomReflections(root);
            Verify();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new InvalidOperationException("Save failed");
            AssetDatabase.SaveAssets();
        }
    }
}
