using System.Linq;
using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.Editor
{
    public static partial class PalaceBuilder
    {
        private static void WinterGarden(Transform room)
        {
            var vault=room.Find("Vault");
            for(int i=0;i<10;i++)
            {
                float x=(i-4.5f)*3.54f;
                var sky=Place(room,"Skylight",new Vector3(x,UpperLevel+6.42f,31.5f));
                sky.transform.SetParent(vault,true);
                if(i%2==0)Lamp(room,"Skylight bounce",new Vector3(x,UpperLevel+4,31.5f),2.1f,7,false);
            }
            void Plant(float x,float z,float scale,float yaw)
            {
                var pot=Place(room,"OrangeryPot",new Vector3(x,UpperLevel,z),yaw,Vector3.one*scale);
                // The spreading foliage overhangs the solid terracotta base.
                var box=pot.GetComponent<BoxCollider>();
                pot.transform.localScale*=.82f;
                box.center=Vector3.up*.62f;
                box.size=new Vector3(.92f,1.24f,.92f);
            }
            foreach(var (x,z,s) in new[]{(-16.7f,29.1f,1f),(-16f,33.9f,.9f),(-14.8f,34f,.65f),
                (-11f,33.8f,.73f),(-8.7f,29.1f,.83f),(-7.5f,29.2f,.65f),(-6f,33.8f,1f),
                (2.7f,33.8f,.78f),(5.6f,29.2f,1f),(9.2f,34f,.65f),(16.8f,29.2f,.92f)})
                Plant(x,z,s,x*31);
            foreach(float x in new[]{-12.4f,-3.5f,7.5f})
            {
                Plant(x,33.75f,.88f,0);
                var stand=Place(room,"SoftBlock",new Vector3(x+.61f,UpperLevel+.32f,33.4f),0,new Vector3(.44f,.64f,.43f));
                stand.name="Watering stand";
                Paint(stand,ArtMaterials["Walnut"]);
                stand.AddComponent<BoxCollider>().size=Vector3.one;
                var lip=Place(room,"SoftBlock",new Vector3(x+.61f,UpperLevel+.65f,33.4f),0,new Vector3(.49f,.04f,.48f));
                Paint(lip,ArtMaterials["Gilt"]);
            }
            Rug(room,"FloralRug",0,33.25f,4.3f,2.35f);
            Prop(room,"Bench",0,34.15f);
            Prop(room,"CoffeeTable",0,32.94f);
            Prop(room,"Armchair",-1.78f,33.27f,-66);
            Prop(room,"Armchair",1.78f,33.27f,66);
            Prop(room,"Bench",-1,28.76f,180);
            Prop(room,"Cabinet",2.4f,28.62f,180);
            Prop(room,"Flowers",2.4f,28.62f,180,UpperLevel+1.14f);
            Prop(room,"StorageRack",16.95f,33,90);
            Prop(room,"Worktable",12.2f,34.03f);
            var bench=room.Find("Worktable");
            var surface=bench.GetComponent<BoxCollider>();
            var seedling=Place(bench,"OrangeryPot",new Vector3(.48f,surface.center.y+surface.size.y/2,0),26,Vector3.one*.23f);
            Object.DestroyImmediate(seedling.GetComponent<BoxCollider>());
            Prop(room,"Crate",14.4f,34);
            Prop(room,"Barrel",15.38f,34);
            Prop(room,"Teacup",0,32.94f,elevation:UpperLevel+.58f);
            Prop(room,"Journal",11.84f,34.03f,elevation:UpperLevel+.89f);
        }

        private static void StateRooms(Transform art)
        {
            var stores=art.Find("Store room");
            Prop(stores,"StorageRack",-14,5.4f);
            Prop(stores,"Barrel",-12,.92f);
            Prop(stores,"Crate",-13,.89f);
            Prop(stores,"Worktable",-16,.9f);
            Prop(stores,"StorageRack",-19.4f,3,-90);
            Prop(stores,"OrangeryPot",-18.76f,1);
            Prop(stores,"Luggage",-12,4.89f);
            Prop(stores,"Chair",-11.82f,2.8f,90);
            Lamp(stores,"Table wash",new Vector3(-16,UpperLevel+3.1f,1.6f),4.4f,5,true);
            var salon=art.Find("Central salon");
            Prop(salon,"Pianoforte",6.48f,15.68f,90);
            Prop(salon,"Bench",5.12f,15.68f,90);
            var suite=art.Find("Royal suite");
            Rug(suite,"BedRug",-15.5f,12,4.6f,4.9f);
            Prop(suite,"Bed",-17.4f,12,-90);
            Prop(suite,"Wardrobe",-18.3f,17.39f);
            Prop(suite,"Cabinet",-15.55f,17.37f);
            Prop(suite,"Flowers",-15.55f,17.37f,elevation:UpperLevel+1.14f);
            Prop(suite,"Bookcase",-11.62f,11,90);
            Prop(suite,"Desk",-13.96f,9.9f,180);
            Prop(suite,"Chair",-13.96f,11.1f);
            Prop(suite,"Candelabrum",-14.46f,9.9f,elevation:UpperLevel+.88f);
            var banquet = art.Find("State dining");
            foreach(float z in new[]{-1.45f,2.45f})
                Lamp(banquet,"Table wash",new Vector3(14.75f,UpperLevel+3.7f,z),6.4f,5.5f,true);
            Rug(banquet,"DiningRug",14.5f,.5f,4.7f,9.5f);
            foreach (float z in new[]{-1.45f,2.45f})
            {
                Prop(banquet,"DiningTable",14.5f,z);
                Prop(banquet,"Flowers",14.5f,z,elevation:UpperLevel+.91f);
                foreach (int side in new[]{-1,1})
                for (int i=-1;i<=1;i++)
                {
                    Prop(banquet,"Chair",14.5f+side*1.4f,z+i*1.06f,side*90);
                    Prop(banquet,"Teacup",14.5f+side*.54f,z+i*.988f+.162f,elevation:UpperLevel+.91f);
                }
            }
            Prop(banquet,"Worktable",19.2f,-1.3f,90);
            foreach (float z in new[]{-2.9f,2.9f})
                Prop(banquet,"Throne",19.1f,z,90);

            // Recessed display bays on the south wall of the salon, away from both landings.
            var gallery=art.Find("Central salon");
            foreach(var (x,height) in new[]{(-6f,2.15f),(6f,2.09f),(-.64f,.31f),(.91f,.46f)})
            {
                var pos=new Vector3(x,UpperLevel+height,6.45f);
                var ledge=Place(gallery,"Ledge",pos);
                var slab=ledge.GetComponent<BoxCollider>();
                slab.center=new Vector3(0,-.045f,0);
                slab.size=new Vector3(1.48f,.09f,.46f);
                var cup=Place(gallery,"Teacup",pos+Vector3.forward*.15f);
                if(height<1)
                {
                    var hood=Place(gallery,"SoftBlock",pos+Vector3.up*.43f,0,new Vector3(1.48f,.08f,.44f));
                    Paint(hood,ArtMaterials["Walnut"]);
                    hood.AddComponent<BoxCollider>();
                }
                var access=cup.AddComponent<PalaceShelf>();
                access.Bay=x< -5?PalaceShelf.Kind.Tall:x>5?PalaceShelf.Kind.Stool:
                    x<0?PalaceShelf.Kind.Swift:PalaceShelf.Kind.Crouch;
                Paint(cup,ArtMaterials[x< -5?"Rose":x>5?"Blue":x<0?"Sage":"Porcelain"],"Blue");
                access.Home=cup.transform.position;
                float grip=height>1 ? 1.61f : .66f;
                var anchor=pos+Vector3.forward*.30f;
                var pull=Node(gallery,"Shelf pull",new Vector3(x,UpperLevel+grip,anchor.z));
                access.Pull=pull;
                var touch=pull.gameObject.AddComponent<BoxCollider>();
                touch.isTrigger=true;
                touch.size=new Vector3(.24f,.28f,.16f);
                var braid=Place(pull,"SoftBlock",new Vector3(0,(height-grip)/2,-.036f),0,
                    new Vector3(.047f,Mathf.Abs(height-grip)+.05f,.05f));
                Paint(braid,ArtMaterials["Gilt"]);
                Place(pull,"PorcelainButton",Vector3.zero,0,Vector3.one*1.32f);
            }
            var stool=Place(gallery,"Footstool",new Vector3(7,UpperLevel,7.08f));
            stool.AddComponent<StepStool>().PromptLabel="搬起脚凳";
        }

        private static void ConfigureClayProps(Transform root)
        {
            // Static feet only. Movable items rely on the real-time spotlight shadow maps.
            const string path="Assets/Materials/Palace/Contact.mat";
            var contact=UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
            if(contact==null)
            {
                contact=new Material(Shader.Find("NatureCalls/Palace/Contact"));
                UnityEditor.AssetDatabase.CreateAsset(contact,path);
            }
            foreach(var shape in root.GetComponentsInChildren<BoxCollider>())
            {
                if(shape.isTrigger || shape.name is not ("Chair" or "Bench" or "Armchair" or "Throne" or "Bed"
                    or "Sofa" or "OrangeryPot" or "Cabinet" or "Wardrobe" or "Pianoforte" or "Bath")) continue;
                var shade=GameObject.CreatePrimitive(PrimitiveType.Quad);
                shade.name="Floor contact";
                Object.DestroyImmediate(shade.GetComponent<Collider>());
                shade.transform.SetParent(shape.transform,false);
                var center=shape.center;
                center.y=.024f;
                shade.transform.localPosition=center;
                shade.transform.localRotation=Quaternion.Euler(90,0,0);
                shade.transform.localScale=new Vector3(shape.size.x*1.65f,shape.size.z*1.65f,1);
                var renderer=shade.GetComponent<Renderer>();
                renderer.sharedMaterial=contact;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            const string clayPath="Assets/Materials/Palace/Small clay.physicMaterial";
            var clay=UnityEditor.AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(clayPath);
            if(!clay)
            {
                clay=new PhysicsMaterial("Small clay");
                UnityEditor.AssetDatabase.CreateAsset(clay,clayPath);
            }
            clay.bounciness=.18f;
            clay.bounceCombine=PhysicsMaterialCombine.Maximum;
            clay.staticFriction=.63f;
            clay.dynamicFriction=.47f;
            UnityEditor.EditorUtility.SetDirty(clay);
            foreach(var piece in root.GetComponentsInChildren<PlaceableItem>())
                if(!piece.FloorOnly) piece.GetComponent<BoxCollider>().sharedMaterial=clay;
            foreach(var flush in root.GetComponentsInChildren<ToiletFlushButton>())
                Place(flush.transform,"PorcelainButton",Vector3.zero).name="Flush enamel";
            foreach(var toggle in root.GetComponentsInChildren<FixtureSwitch>())
            {
                if(toggle.Label=="壁炉")continue;
                var key=Place(toggle.transform,"PorcelainButton",Vector3.zero,90);
                key.name="Switch enamel";
                if(toggle.Sink!=null)key.transform.localScale=new Vector3(1,.8f,1.5f);
            }
            foreach(var access in root.GetComponentsInChildren<PalaceShelf>())
            {
                var item=access.GetComponent<PlaceableItem>();
                item.PickupHeightOffset=1.46f;
                item.PromptLabel="取出茶杯";
                // The decor parent is at the world origin. Use a marker on the finished floor.
                item.StandingReachFloor=Node(access.transform.parent,"Shelf floor",
                    new Vector3(access.Home.x,UpperLevel,access.Home.z));
            }
        }
    }
}
