using System.Linq;
using NatureCalls.Facility;
using NatureCalls.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    public static class PalaceRepairSetup
    {
        private const string Folder = "Assets/Settings/Repair";
        [MenuItem("NatureCalls/Configure Palace Repairs")]
        public static void Apply()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(PalaceBuilder.ScenePath);
            ConfigureScene(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            Automation.Validate();
            Debug.Log("PALACE_REPAIRS_OK");
        }

        public static void ConfigureScene(Scene scene)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Settings","Repair");
            var tap = Config("Faucet","修复水龙头",RepairToolKind.Wrench,5,RepairMethod.Install);
            var handle = Config("FlushHandle","更换冲水把手",RepairToolKind.Wrench,5,RepairMethod.Install);
            var drain = Config("DrainPipe","疏通排污管",RepairToolKind.Plunger,8,RepairMethod.Clear);
            var tank = Config("WaterTank","修复漏水水箱",RepairToolKind.Wrench,5,RepairMethod.Install);
            var lamp = Config("Chandelier","更换灯泡",RepairToolKind.Screwdriver,6,RepairMethod.Replace);
            var hearth = Config("Fireplace","修复壁炉",RepairToolKind.Wrench,5,RepairMethod.Replace);
            var root = GameObject.Find("Palace").transform;
            var art = root.Find("Palace art");
            // Only top-level placed modules, never the imported mesh children with matching names.
            var props = art.Cast<Transform>().SelectMany(room=>room.Cast<Transform>()).ToArray();
            foreach (var prop in props)
            {
                var classification = prop.GetComponent<PropClassification>() ?? prop.gameObject.AddComponent<PropClassification>();
                classification.Label = prop.name;
                classification.Interactive = new[]{"Door","Bath","Sink","Toilet","Cistern","Sofa","Armchair","Chair","Bench","CoffeeTable","DiningTable","Desk","Worktable","Bed","Cabinet","Wardrobe","Bookcase","StorageRack","Fireplace","Barrel","Crate","Flowers","Mirror","Chandelier","Sconce","Candelabrum"}.Contains(prop.name) || prop.GetComponent<Door>() != null;
                classification.Damageable = prop.name=="Pilaster" || classification.Interactive && prop.name != "Crate" && !(prop.name=="Flowers" && prop.parent.name=="Bathroom");
                classification.Interactive |= prop.name is "Teacup" or "Throne" or "Footstool" or "Service" or "Journal" or "Cookware" or "Luggage";
            }
            var faucetPrefab = FaucetPrefab(tap);
            foreach (var prop in props)
            {
                if (prop.name=="Sink")
                {
                    var sink = prop.GetComponent<Sink>() ?? prop.gameObject.AddComponent<Sink>();
                    var old = prop.Find("Repair faucet");
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(faucetPrefab,prop);
                    instance.name = "Repair faucet";
                    instance.transform.localPosition = new Vector3(0,1.04f,.18f);
                    var faucet=instance.GetComponentInChildren<RepairPoint>();
                    faucet.AffectedSink=sink;
                    faucet.InitiallyBroken=prop.parent.name=="WC";
                }
                if (prop.name=="Toilet")
                {
                    var toilet=prop.GetComponent<Toilet>() ?? prop.gameObject.AddComponent<Toilet>();
                    var anchor=prop.Find("Seat");
                    if(anchor==null){anchor=new GameObject("Seat").transform;anchor.SetParent(prop,false);anchor.localPosition=new Vector3(0,0,-.4f);}
                    toilet.Anchor=anchor;
                    Point(prop,"FlushHandlePoint",new Vector3(.28f,1.0f,0),handle).AffectedToilet=toilet;
                    Point(prop,"DrainPipePoint",new Vector3(.28f,.32f,0),drain).AffectedToilet=toilet;
                    Point(prop,"WaterTankPoint",new Vector3(-.28f,1.0f,0),tank).AffectedToilet=toilet;
                }
                if (prop.name=="Chandelier")
                    Point(prop,"BulbPoint",new Vector3(0,-1.5f,0),lamp).FunctionTargets = prop.GetComponentsInChildren<Light>().Cast<Behaviour>().ToArray();
                if (prop.name=="Fireplace")
                {
                    var flame = prop.Find("Repairable flame");
                    if (flame == null)
                    {
                        flame = new GameObject("Repairable flame").transform; flame.SetParent(prop,false);
                        flame.localPosition = new Vector3(0,.5f,-.3f);
                        var light = flame.gameObject.AddComponent<Light>(); light.color = new Color(1,.4f,.08f); light.intensity=1.5f; light.range=2;
                    }
                    Point(prop,"HearthPoint",new Vector3(0,.75f,-.4f),hearth).FunctionTargets = flame.GetComponents<Behaviour>();
                }
            }
            var manager = root.GetComponent<RepairManager>() ?? root.gameObject.AddComponent<RepairManager>();
            if (root.GetComponent<RepairProgressUI>()==null) root.gameObject.AddComponent<RepairProgressUI>();
            Tools(root);
        }

        private static RepairConfig Config(string name,string label,RepairToolKind tool,float seconds,RepairMethod method)
        {
            string path=Folder+"/"+name+".asset";
            var config=AssetDatabase.LoadAssetAtPath<RepairConfig>(path);
            if(config!=null) return config; // Inspector changes are authoritative authoring data.
            config=ScriptableObject.CreateInstance<RepairConfig>(); AssetDatabase.CreateAsset(config,path);
            config.ActionLabel=label; config.RequiredTool=tool; config.Duration=seconds; config.Method=method;
            EditorUtility.SetDirty(config); return config;
        }
        private static RepairPoint Point(Transform parent,string name,Vector3 position,RepairConfig config)
        {
            var old=parent.Find(name); if(old!=null) Object.DestroyImmediate(old.gameObject);
            var go=new GameObject(name); go.transform.SetParent(parent,false); go.transform.localPosition=position;
            var collider=go.AddComponent<BoxCollider>(); collider.size=Vector3.one*.22f; collider.isTrigger=true;
            var point=go.AddComponent<RepairPoint>(); point.Config=config; point.HitArea=collider;
            var fault=GameObject.CreatePrimitive(PrimitiveType.Sphere); fault.name="Fault"; fault.transform.SetParent(go.transform,false);
            fault.transform.localScale=Vector3.one*.09f; Object.DestroyImmediate(fault.GetComponent<Collider>());
            fault.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Palace/Materials/Copper.mat");
            point.FaultVisual=fault;
            var done=GameObject.CreatePrimitive(PrimitiveType.Sphere); done.name="Completion";
            Object.DestroyImmediate(done.GetComponent<Collider>());
            done.transform.SetParent(go.transform,false); done.transform.localScale=Vector3.one*.08f;
            var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Repair success.mat");
            if(material==null)
            {
                material=new Material(Shader.Find("Universal Render Pipeline/Unlit")); material.SetColor("_BaseColor",new Color(.2f,1,.45f));
                AssetDatabase.CreateAsset(material,Folder+"/Repair success.mat");
            }
            done.GetComponent<Renderer>().sharedMaterial=material;
            done.AddComponent<RepairCompletionEffect>(); done.SetActive(false); point.CompletionVisual=done;
            return point;
        }
        private static GameObject FaucetPrefab(RepairConfig config)
        {
            const string folder="Assets/Prefabs/Repair";
            if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Prefabs","Repair");
            var root=new GameObject("Faucet");
            var point=Point(root.transform,"FaucetPoint",Vector3.zero,config);
            // A small replaceable tap, separate from the sink's imported art.
            var model=GameObject.CreatePrimitive(PrimitiveType.Cylinder); model.name="FaucetModel";
            model.transform.SetParent(point.transform,false); model.transform.localScale=new Vector3(.06f,.10f,.06f);
            Object.DestroyImmediate(model.GetComponent<Collider>());
            var leak=new GameObject("Leak"); leak.transform.SetParent(point.transform,false);
            var line=leak.AddComponent<LineRenderer>(); line.useWorldSpace=false; line.positionCount=2;
            line.SetPosition(0,new Vector3(0,0,-.04f)); line.SetPosition(1,new Vector3(0,-.3f,-.04f));
            line.startWidth=.015f; line.endWidth=.009f;
            line.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Palace/Materials/Water.mat");
            Object.DestroyImmediate(point.FaultVisual);
            point.FaultVisual=leak;
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,"Assets/Prefabs/Repair/Faucet.prefab");
            Object.DestroyImmediate(root); return prefab;
        }
        public static void Tools(Transform root)
        {
            var cabinets=root.GetComponentsInChildren<HingedContainer>(true);
            if(cabinets.Length==0)return; // Prop setup creates the working cabinet doors first.
            var old=root.Find("Repair tools"); if(old!=null) Object.DestroyImmediate(old.gameObject);
            // Re-running setup replaces only these authored supplies, including unopened cabinet contents.
            foreach(var item in root.GetComponentsInChildren<Item>(true).Where(i=>i.PickupContainer!=null).ToArray())Object.DestroyImmediate(item.gameObject);
            Transform Cabinet(string room)=>cabinets.First(c=>c.transform.parent.name==room && c.name=="Cabinet").transform;
            var stand=Cabinet("Bathroom");
            var wrench=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Gallery/Props/Tools-Wrench.prefab"),stand);
            PlaceTool(wrench,stand);
            stand=Cabinet("Wardrobe");
            var plunger=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Gallery/Props/Tools-DrainAuger.prefab"),stand);
            PlaceTool(plunger,stand);
            stand=Cabinet("Library");
            var screwdriver=GameObject.CreatePrimitive(PrimitiveType.Cube); screwdriver.name="Screwdriver prototype";
            screwdriver.transform.SetParent(stand,false);
            screwdriver.transform.localRotation=Quaternion.Euler(0,90,0);
            screwdriver.transform.localScale=new Vector3(.05f,.05f,.3f); screwdriver.AddComponent<Screwdriver>().PromptLabel="螺丝刀";
            PlaceTool(screwdriver,stand);
        }
        private static void PlaceTool(GameObject tool,Transform cabinet)
        {
            tool.transform.localPosition=new Vector3(0,.3f,0);
            var item=tool.GetComponent<Item>();item.PickupContainer=cabinet.GetComponent<HingedContainer>();
            // Fit the complete visible model inside the cabinet, without distorting its proportions.
            var renderers=tool.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;
            foreach(var renderer in renderers.Skip(1))bounds.Encapsulate(renderer.bounds);
            float scale=Mathf.Min(1,.9f/bounds.size.x,.45f/bounds.size.y,.36f/bounds.size.z);
            tool.transform.localScale*=scale;
            bounds=renderers[0].bounds;foreach(var renderer in renderers.Skip(1))bounds.Encapsulate(renderer.bounds);
            // Cabinet mesh has its bottom shelf at .12 m with .12 m thickness.
            tool.transform.position+=cabinet.TransformPoint(new Vector3(0,.18f+bounds.extents.y,.02f))-bounds.center;
            var body=tool.GetComponent<Rigidbody>();if(body!=null){body.isKinematic=true;body.useGravity=false;}
        }
    }
}
