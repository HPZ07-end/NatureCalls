using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Facility;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace NatureCalls.Editor
{
    public static class PalacePropSetup
    {
        private const string MeshFolder="Assets/Art/Palace/InteractionMeshes";
        [MenuItem("NatureCalls/Configure Palace Prop Actions")]
        public static void Apply()
        {
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.OpenScene(PalaceBuilder.ScenePath);
            ConfigureScene(scene);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);Automation.Validate();
            Debug.Log("PALACE_PROP_ACTIONS_OK");
        }
        public static void ConfigureScene(Scene scene)
        {
            if(!AssetDatabase.IsValidFolder(MeshFolder))AssetDatabase.CreateFolder("Assets/Art/Palace","InteractionMeshes");
            var root=GameObject.Find("Palace").transform;
            Get<Map.PalaceRound>(root);Get<UI.PalaceRoundView>(root);
            foreach(var repair in root.GetComponentsInChildren<RepairPoint>(true))repair.InitiallyBroken=false;
            var catalog=AssetDatabase.LoadAssetAtPath<Map.MapCatalog>(LobbyFlowBuilder.MapCatalogPath);
            if(catalog!=null){for(int i=0;i<catalog.Count;i++)if(catalog[i].ScenePath==PalaceBuilder.ScenePath)catalog[i].RoundSeconds=Map.PalaceRound.Duration;EditorUtility.SetDirty(catalog);}
            var world=Object.FindFirstObjectByType<Map.Playground>();
            var worldSettings=new SerializedObject(world);worldSettings.FindProperty("startOfflineRoundOnDirectPlay").boolValue=true;worldSettings.ApplyModifiedPropertiesWithoutUndo();
            var art=root.Find("Palace art");
            var props=art.Cast<Transform>().SelectMany(room=>room.Cast<Transform>()).ToArray();
            var switches=new Dictionary<string,int>();
            foreach(var prop in props)
            {
                if(new[]{"Throne","Chair","Armchair","Sofa","Bench","Bed","Bath"}.Contains(prop.name))Seat(prop);
                if(new[]{"CoffeeTable","DiningTable","Desk","Worktable","Bookcase","StorageRack","Teacup","Flowers","Barrel","Crate","Candelabrum","Service","Journal","Cookware","Luggage"}.Contains(prop.name))Carry(prop);
                if(prop.name=="Cabinet" || prop.name=="Wardrobe")Cabinet(prop);
                if(prop.name=="Mirror")Mirror(prop,world.Camera.Output);
                if(prop.name=="Window")WindowCurtain(prop);
                if(prop.name=="Sink")Tap(prop);
                if(prop.name=="Sconce" || prop.name=="Chandelier")
                {
                    int index=switches.TryGetValue(prop.parent.name,out var count)?count:0;switches[prop.parent.name]=index+1;
                    var floor=root.Find(prop.parent.name)?.Find("Floor");
                    if(floor==null)continue;
                    var bounds=floor.GetComponent<Renderer>().bounds;
                    var node=Child(prop,"Light switch",Vector3.zero);
                    // Leave both traffic lanes and the service access clear.
                    node.position=prop.parent.name switch
                    {
                        "East gallery" => new Vector3(8.18f,bounds.max.y+1.2f,15f+index*.24f),
                        "Kitchen" => new Vector3(12.86f+index*.23f,bounds.max.y+1.2f,23.18f),
                        _ => new Vector3(bounds.min.x+.18f,bounds.max.y+1.2f,bounds.min.z+.6f+index*.24f)
                    };
                    Shape(node,new Vector3(.09f,.16f,.08f),true);
                    var effect=prop.Find("Candlelight");
                    if(effect==null){effect=Child(prop,"Candlelight",Vector3.zero);var light=effect.gameObject.AddComponent<Light>();light.color=new Color(1,.8f,.5f);light.range=3;}
                    var toggle=Get<FixtureSwitch>(node);toggle.Effect=effect.gameObject;toggle.InitiallyOn=true;toggle.Label="灯";toggle.Shape=node.GetComponent<Collider>();toggle.Repair=prop.GetComponentInChildren<RepairPoint>();
                    toggle.EmissiveParts=prop.GetComponentsInChildren<MeshRenderer>().Where(r=>r.sharedMaterial.name=="Flame").Cast<Renderer>().ToArray();
                }
                if(prop.name=="Fireplace")
                {
                    var toggle=Get<FixtureSwitch>(prop);toggle.Shape=prop.GetComponent<Collider>();toggle.InitiallyOn=true;toggle.Label="壁炉";
                    toggle.Effect=prop.Find("Repairable flame")?.gameObject;toggle.Repair=prop.GetComponentInChildren<RepairPoint>();
                }
            }
            Toilet(root,props);
            PalaceRepairSetup.Tools(root);
            // Reuse existing paper and bucket prefabs for actual toileting and water interactions.
            var supplies=Child(root,"Action supplies",Vector3.zero);
            Supply(supplies,"PaperRoll","Assets/Art/Gallery/Props/Paper roll.prefab",new Vector3(7.05f,PalaceBuilder.UpperLevel+.85f,25.45f));
            Supply(supplies,"Bucket","Assets/Art/Gallery/Props/Tools-Bucket.prefab",new Vector3(7.35f,PalaceBuilder.UpperLevel+.03f,20));
            Supply(supplies,"Mop","Assets/Art/Gallery/Props/Tools-Mop.prefab",new Vector3(7.75f,PalaceBuilder.UpperLevel+.03f,20));
        }
        private static T Get<T>(Transform t) where T:Component
        {var component=t.GetComponent<T>();return component!=null ? component : t.gameObject.AddComponent<T>();}
        private static Transform Child(Transform parent,string name,Vector3 position)
        {
            var child=parent.Find(name);if(child==null){child=new GameObject(name).transform;child.SetParent(parent,false);}
            child.localPosition=position;return child;
        }
        private static BoxCollider Shape(Transform t,Vector3 size,bool visual=false)
        {
            var shape=Get<BoxCollider>(t);shape.size=size;
            var marker=t.Find("Control");if(marker!=null)Object.DestroyImmediate(marker.gameObject);
            return shape;
        }
        private static Bounds Bounds(Transform t)
        {
            var bounds=new Bounds();bool first=true;
            foreach(var r in t.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled))
            {
                foreach(var corner in new[]{r.bounds.min,r.bounds.max})
                {var p=t.InverseTransformPoint(corner);if(first){bounds=new Bounds(p,Vector3.zero);first=false;}else bounds.Encapsulate(p);}
            }
            return bounds;
        }
        private static void Seat(Transform prop)
        {
            var seat=Get<FurnitureSeat>(prop);seat.Shape=prop.GetComponent<Collider>();
            if(seat.Shape==null){var b=Bounds(prop);var c=Get<BoxCollider>(prop);c.center=b.center;c.size=b.size;seat.Shape=c;}
            seat.LieDown=prop.name=="Bed";
            seat.Anchor=Child(prop,"Furniture anchor",new Vector3(0,seat.LieDown?.94f:prop.name=="Bath"?.48f:.59f,0));
            seat.Anchor.localRotation=Quaternion.Euler(0,seat.LieDown?180:0,0);
        }
        private static void Carry(Transform prop)
        {
            var b=Bounds(prop);var c=Get<BoxCollider>(prop);c.center=b.center;c.size=b.size;
            var item=Get<PlaceableItem>(prop);item.FloorOnly=prop.name is not ("Teacup" or "Flowers" or "Candelabrum" or "Service" or "Journal" or "Cookware");
            item.PromptLabel="搬起"+(prop.name switch
            {
                "Service"=>"餐具", "Journal"=>"书册", "Cookware"=>"锅具", "Luggage"=>"行李箱", _=>prop.name
            });item.PickupHeightOffset=Mathf.Min(1,b.center.y);
        }
        private static void Tap(Transform prop)
        {
            var sink=Get<Sink>(prop);
            var faucet=prop.GetComponentInChildren<RepairPoint>();
            var node=Child(prop,"Tap control",new Vector3(.19f,1.02f,-.13f));
            var toggle=Get<FixtureSwitch>(node);toggle.Shape=Shape(node,Vector3.one*.13f);toggle.Label="水龙头";toggle.Sink=sink;toggle.Repair=faucet;
            var stream=Child(node,"Running water",Vector3.zero);var line=Get<LineRenderer>(stream);
            line.useWorldSpace=false;line.positionCount=2;line.SetPosition(0,new Vector3(-.19f,.1f,0));line.SetPosition(1,new Vector3(-.19f,-.19f,0));
            line.startWidth=.018f;line.endWidth=.012f;line.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Palace/Materials/Water.mat");
            toggle.Effect=stream.gameObject;sink.SupplySwitch=toggle;
        }
        private static void Toilet(Transform root,Transform[] props)
        {
            var prop=props.Single(t=>t.name=="Toilet");var toilet=prop.GetComponent<Facility.Toilet>();
            var water=prop.GetComponentsInChildren<MeshRenderer>().First(r=>r.sharedMaterial.name=="Water");
            toilet.Interior=Child(prop,"Bowl opening",prop.InverseTransformPoint(water.bounds.center));
            toilet.Anchor=Child(prop,"Seat",new Vector3(0,.025f,.09f));
            var area=Child(prop,"Toilet use area",new Vector3(0,.3f,.63f));var box=Shape(area,new Vector3(1.25f,.8f,1.3f));box.isTrigger=true;toilet.OpenUseArea=box;
            var cistern=props.Single(t=>t.name=="Cistern");
            var control=Child(cistern,"Flush control",new Vector3(.31f,.88f,.16f));
            var flush=Get<ToiletFlushButton>(control);flush.SetToilet(toilet);flush.SnapOnStart=false;
            Shape(control,Vector3.one*.13f,true).isTrigger=true;
        }
        private static void Supply(Transform parent,string name,string path,Vector3 position)
        {
            var supply = parent.Find(name);
            if (!supply)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab) throw new InvalidOperationException("Missing supply " + path);
                supply = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)).transform;
                supply.name = name;
            }
            supply.localPosition = position;
            if (name == "PaperRoll") PropSupportReview.RollStand(supply, PalaceBuilder.UpperLevel);
            else PropSupportReview.Ground(supply, PalaceBuilder.UpperLevel);
        }
        private static void Mirror(Transform prop,UnityEngine.Camera viewer)
        {
            if(prop.Find("Mirror height adjusted")==null){prop.localPosition-=Vector3.up*.25f;Child(prop,"Mirror height adjusted",Vector3.zero);}
            if(prop.GetComponent<PlanarMirror>()!=null){prop.GetComponent<PlanarMirror>().ViewerCamera=viewer;return;}
            var glass=prop.GetComponentsInChildren<MeshRenderer>().Single(r=>r.sharedMaterial.name=="Glass");
            var plane=Child(prop,"Reflection surface",Vector3.zero);plane.position=glass.bounds.center+prop.forward*.015f;plane.rotation=prop.rotation*Quaternion.Euler(0,180,0);
            plane.localScale=new Vector3(.62f,1.23f,1);
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(MeshFolder+"/Mirror.asset");
            if(mesh==null)
            {
                mesh=new Mesh{name="Palace mirror"};mesh.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0)};
                mesh.uv=new[]{new Vector2(1,0),new Vector2(0,0),new Vector2(1,1),new Vector2(0,1)};mesh.triangles=new[]{0,2,1,2,3,1};mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,MeshFolder+"/Mirror.asset");
            }
            Get<MeshFilter>(plane).sharedMesh=mesh;var surface=Get<MeshRenderer>(plane);
            surface.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/DressingRoom/Mirror.mat");surface.shadowCastingMode=ShadowCastingMode.Off;glass.enabled=false;
            var camera=Get<UnityEngine.Camera>(Child(prop,"Reflection camera",Vector3.zero));camera.enabled=false;
            const string path="Assets/Materials/Palace/Mirror.renderTexture";
            var target=AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
            if(!target)
            {
                target=new RenderTexture(896,1024,24,RenderTextureFormat.ARGB32)
                    { useMipMap=true, autoGenerateMips=true, filterMode=FilterMode.Trilinear, wrapMode=TextureWrapMode.Clamp };
                AssetDatabase.CreateAsset(target,path);
            }
            camera.targetTexture=target;
            camera.allowHDR=false;
            var mirror=Get<PlanarMirror>(prop);mirror.ViewerCamera=viewer;mirror.ReflectionCamera=camera;mirror.Surface=surface;mirror.Size=Vector2.one;
        }
        private static void WindowCurtain(Transform prop)
        {
            var category=Get<PropClassification>(prop);category.Label="窗帘";category.Interactive=true;category.Damageable=true;
            if(prop.GetComponent<Curtain>()!=null)return;
            var filter=prop.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f=>f.GetComponent<MeshRenderer>()?.sharedMaterial.name=="Blue");
            if(filter==null)return;
            var source=filter.sharedMesh;var matrix=prop.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            var vertices=source.vertices.Select(v=>matrix.MultiplyPoint3x4(v)).ToArray();var faces=source.triangles;
            var panels=new[]{Child(prop,"Left curtain",Vector3.zero),Child(prop,"Right curtain",Vector3.zero)};
            for(int side=0;side<2;side++)
            {
                var selected=new List<int>();for(int i=0;i<faces.Length;i+=3)
                {float x=(vertices[faces[i]].x+vertices[faces[i+1]].x+vertices[faces[i+2]].x)/3;if((x<0)==(side==0))selected.AddRange(new[]{faces[i],faces[i+1],faces[i+2]});}
                var ids=selected.Distinct().ToArray();var lookup=ids.Select((id,index)=>(id,index)).ToDictionary(p=>p.id,p=>p.index);
                float min=ids.Min(id=>vertices[id].x),max=ids.Max(id=>vertices[id].x);
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshFolder}/Curtain-{side}.asset");if(mesh==null){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,$"{MeshFolder}/Curtain-{side}.asset");}
                mesh.Clear();mesh.vertices=ids.Select(id=>new Vector3((vertices[id].x-min)/Mathf.Max(.01f,max-min)*.74f+(side==0?-.74f:0),vertices[id].y,vertices[id].z)).ToArray();
                mesh.uv=mesh.vertices.Select(v=>new Vector2(v.x*1.3f,v.y*.7f)).ToArray();
                mesh.triangles=selected.Select(id=>lookup[id]).ToArray();mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
                Get<MeshFilter>(panels[side]).sharedMesh=mesh;Get<MeshRenderer>(panels[side]).sharedMaterials=filter.GetComponent<MeshRenderer>().sharedMaterials;
                var collider=Get<BoxCollider>(panels[side]);collider.center=mesh.bounds.center;collider.size=mesh.bounds.size;collider.isTrigger=true;
            }
            filter.GetComponent<Renderer>().enabled=false;
            var curtain=Get<Curtain>(prop);curtain.Slide=Get<ScreenSlide>(prop);curtain.Slide.Configure(panels[0],panels[1],.60f,true,.60f);
        }
        private static void Cabinet(Transform prop)
        {
            if(prop.GetComponent<HingedContainer>()!=null)return;
            bool wardrobe=prop.name=="Wardrobe";float width=wardrobe?1.89f:1.43f,height=wardrobe?2.46f:1.12f,depth=wardrobe?.63f:.58f;
            var hinges=new[]{Child(prop,"Left door hinge",new Vector3(-width*.46f,0,depth*.41f)),Child(prop,"Right door hinge",new Vector3(width*.46f,0,depth*.41f))};
            int rendererIndex=0;
            foreach(var filter in prop.GetComponentsInChildren<MeshFilter>().ToArray())
            {
                var renderer=filter.GetComponent<MeshRenderer>();if(renderer==null)continue;
                var source=filter.sharedMesh;var matrix=prop.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                var vertices=source.vertices.Select(v=>matrix.MultiplyPoint3x4(v)).ToArray();
                var triangles=new[]{new List<int>(),new List<int>(),new List<int>()};var faces=source.triangles;
                for(int i=0;i<faces.Length;i+=3)
                {
                    var c=(vertices[faces[i]]+vertices[faces[i+1]]+vertices[faces[i+2]])/3;
                    int group=c.z>depth*.30f && c.y>height*.10f && c.y<height*.87f && Mathf.Abs(c.x)<width*.46f ? (c.x<0?1:2) : 0;
                    triangles[group].AddRange(new[]{faces[i],faces[i+1],faces[i+2]});
                }
                for(int group=0;group<3;group++)
                {
                    if(triangles[group].Count==0)continue;
                    var parent=group==0?prop:hinges[group-1];var pivot=group==0?Vector3.zero:parent.localPosition;
                    var indices=triangles[group].Distinct().ToArray();var lookup=indices.Select((id,index)=>(id,index)).ToDictionary(p=>p.id,p=>p.index);
                    string path=$"{MeshFolder}/{prop.name}-{rendererIndex}-{group}.asset";
                    var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(mesh==null){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}
                    mesh.Clear();mesh.vertices=indices.Select(id=>vertices[id]-pivot).ToArray();
                    var uv=source.uv;
                    if(uv.Length==vertices.Length)mesh.uv=indices.Select(id=>uv[id]).ToArray();
                    mesh.triangles=triangles[group].Select(id=>lookup[id]).ToArray();mesh.RecalculateNormals();if(mesh.uv.Length>0)mesh.RecalculateTangents();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
                    var part=Child(parent,$"Cabinet mesh {rendererIndex}-{group}",Vector3.zero);Get<MeshFilter>(part).sharedMesh=mesh;Get<MeshRenderer>(part).sharedMaterials=renderer.sharedMaterials;
                }
                renderer.enabled=false;rendererIndex++;
            }
            var container=Get<HingedContainer>(prop);container.Hinges=hinges;container.Shape=prop.GetComponent<Collider>();
        }
    }
}
