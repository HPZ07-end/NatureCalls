using System.Linq;
using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.Editor
{
    public static partial class PalaceBuilder
    {
        private static void StateRooms(Transform art)
        {
            var scullery=art.Find("Scullery");
            Prop(scullery,"Worktable",-25,4.9f);
            Prop(scullery,"Fireplace",-28.37f,3,-90);
            Prop(scullery,"Barrel",-27.8f,1.1f);
            var plates=art.Find("Plate room");
            Prop(plates,"Worktable",-19.5f,.85f);
            for(int i=-1;i<=1;i++)Prop(plates,"Teacup",-19.5f+.45f*i,.85f,elevation:UpperLevel+.96f);
            var stores=art.Find("Store room");
            Prop(stores,"StorageRack",-14,5.4f);
            Prop(stores,"Barrel",-12,.92f);
            Prop(stores,"Crate",-13,.89f);
            var staff=art.Find("Staff room");
            Prop(staff,"Bed",12.8f,3,-90);
            Prop(staff,"Chair",15.75f,5);
            Prop(staff,"Cabinet",14.1f,.57f,180);
            var laundry=art.Find("Laundry");
            Prop(laundry,"Worktable",19.5f,.9f);
            for(int i=0;i<4;i++)
            {
                var towel=Place(laundry,"SoftBlock",new Vector3(19.5f,UpperLevel+1+i*.086f,.9f),i*3,new Vector3(.74f,.45f,.085f));
                Paint(towel,ArtMaterials[i%2==0?"Linen":"Blue"]);
            }
            var utility=art.Find("Utility room");
            Prop(utility,"StorageRack",28.4f,3,90);
            Prop(utility,"Barrel",26,5);
            Prop(utility,"Crate",27,5);
            var throne = art.Find("Throne room");
            Rug(throne,"HeraldicRug",18.4f,37.7f,4.6f,8);
            Place(throne,"StateArch",new Vector3(18.29f,UpperLevel,42.32f));
            Place(throne,"Baldachin",new Vector3(18.29f,UpperLevel,42.05f),180,new Vector3(1,1.052f,1));
            foreach(float x in new[]{17.55f,19.03f}) Prop(throne,"Throne",x,41.21f,180);
            foreach (float x in new[]{16.62f,19.96f})
                Prop(throne,"Candelabrum",x,40.89f);

            Lamp(throne,"Throne wash",new Vector3(18.4f,UpperLevel+3.8f,40.3f),6.8f,7,true);
            foreach (float z in new[]{34.1f,39.7f})Prop(throne,"Bench",9,z,-90);
            var ballroom = art.Find("Ballroom");
            Rug(ballroom,"EntryMedallion",0,37.5f,8,8);
            foreach (int side in new[]{-1,1})
            foreach (float z in new[]{33.15f,41.85f})
            {
                Place(ballroom,"Pilaster",new Vector3(side*6.5f,UpperLevel,z),side*90,new Vector3(1.4f,1.68f,1.4f));
                Prop(ballroom,"OrangeryPot",side*5.3f,z);
                Lamp(ballroom,"Gallery wash",new Vector3(side*5.1f,UpperLevel+3.6f,z),.72f,6,false);
            }
            var banquet = art.Find("State dining");
            foreach(float z in new[]{35.55f,39.45f})
                Lamp(banquet,"Table wash",new Vector3(-17.25f,UpperLevel+3.7f,z),6.4f,5.5f,true);
            Rug(banquet,"DiningRug",-17.5f,37.5f,4.7f,9.5f);
            foreach (float z in new[]{35.55f,39.45f})
            {
                Prop(banquet,"DiningTable",-17.5f,z);
                Prop(banquet,"Flowers",-17.5f,z,elevation:UpperLevel+.91f);
                foreach (int side in new[]{-1,1})
                for (int i=-1;i<=1;i++)
                {
                    Prop(banquet,"Chair",-17.5f+side*1.4f,z+i*1.06f,side*90);
                    Prop(banquet,"Teacup",-17.5f+side*.54f,z+i*.988f+.162f,elevation:UpperLevel+.91f);
                }
            }
            var music = art.Find("Music room");
            Rug(music,"FloralRug",-17.4f,46.8f,4,4);
            Prop(music,"Pianoforte",-17.4f,47.4f,180);
            Prop(music,"Bench",-17.4f,46,180);
            Prop(music,"Sofa",-11,49.13f);
            var chapel = art.Find("Chapel");
            Rug(chapel,"Runner",14,46.5f,2,6.5f);
            foreach(int side in new[]{-1,1})
            {
                for(int row=0;row<3;row++)Prop(chapel,"Bench",14+side*2.8f,44.3f+row*1.3f,180);
                Prop(chapel,"Candelabrum",14+side*1.3f,49);
            }
            Prop(chapel,"Desk",14,49);
            var garden=art.Find("Winter garden");
            for(int i=-1;i<=1;i++)
            {
                Prop(garden,"Skylight",i*3.54f,46.5f,elevation:UpperLevel+6.44f);
                Lamp(garden,"Skylight bounce",new Vector3(i*3.54f,UpperLevel+3.8f,46.5f),3,7,false);
            }
            for(int i=-3;i<=3;i++)
            foreach(float z in new[]{43.88f,49.1f})
                if(i!=0)Place(garden,"OrangeryPot",new Vector3(i*2.03f,UpperLevel,z),i*33,Vector3.one*.82f);
            foreach(var name in new[]{"Guest one","Guest two","Guest three","Guest four","Second bedroom","Royal suite"})
            {
                var r=Zones.Single(z=>z.Name==name).Bounds;
                var room=art.Find(name);
                int side=r.center.x<0?-1:1;
                float x=r.center.x,z=r.center.y;
                Rug(room,"BedRug",x,z,4.6f,4.9f);
                Prop(room,"Bed",x+side*1.9f,z,side*90);
                Prop(room,"Cabinet",x+side*2.6f,r.yMax-1);
                Prop(room,"Flowers",x+side*2.6f,r.yMax-1,elevation:UpperLevel+1.14f);
                Prop(room,"Armchair",x-side*1.7f,r.yMin+1,side*145);
                Prop(room,"Wardrobe",x-side*1.5f,r.yMax-.6f);
                if(name=="Royal suite")Prop(room,"Baldachin",x+3.56f,z,-90);
            }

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
