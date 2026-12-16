using System.Linq;
using UnityEngine;

namespace NatureCalls.Editor
{
    public static partial class PalaceBuilder
    {
        private static void DressRooms(Transform art)
        {
            GameObject In(string room,string model,float x,float z,float height,float yaw=0,float scale=1)
            {
                return Place(art.Find(room),model,new Vector3(x,UpperLevel+height,z),yaw,Vector3.one*scale);
            }

            void Table(string room,float x,float z,float stride)
            {
                foreach(int side in new[]{-1,1})
                for(int i=-1;i<=1;i++)
                    In(room,"Service",x+side*.49f,z+stride*i-(room=="State dining"?.315f:0),.891f,-side*90,.91f);
            }
            Table("Dining room",14.6f,14.2f,.99f);
            foreach(float z in new[]{35.55f,39.45f})
            {
                Table("State dining",-17.5f,z,.988f);
                foreach(float dz in new[]{-1.09f,1.09f})
                    In("State dining","Candelabrum",-17.5f,z+dz,.911f,0,.92f);
            }
            In("Library","Journal",-14.48f,14.18f,.872f,180);
            In("Chapel","Journal",14,49,.872f,0,1.12f);
            In("Kitchen","Cookware",12.91f,24.27f,.96f);
            In("Scullery","Cookware",-25,4.9f,.96f,180);
            In("Kitchen","PlateRail",12.55f,27.66f,1.96f);
            In("Pantry","PlateRail",15.89f,18.32f,1.71f,180);
            In("Scullery","PlateRail",-25,5.68f,1.62f);
            In("Plate room","PlateRail",-19.5f,.33f,1.58f,180);
            In("Plate room","PlateRail",-19.5f,.33f,2.22f,180,.86f);
            In("Bathroom","LinenRail",-.67f,25.81f,1.77f,-90);
            In("WC","LinenRail",5.29f,25.6f,1.69f,-90,.76f);
            In("Laundry","LinenRail",19.5f,.32f,1.56f,180,1.37f);
            In("Utility room","LinenRail",26,5.68f,1.52f);
            In("Store room","Luggage",-15.82f,5.24f,.01f);
            In("Utility room","Luggage",28.3f,1.28f,.01f,90);
            In("Staff room","ClayLandscape",13.65f,5.69f,2.01f,0,.79f);
            In("Staff room","LinenRail",11.35f,4.91f,1.71f,-90,.82f);
            In("Store room","PlateRail",-16.66f,1.45f,1.62f,-90,.79f);
            In("Wardrobe","MantelClock",-5.93f,27.64f,1.66f,0,.9f);
            In("Wardrobe","Luggage",-5.96f,27.37f,.03f);
            In("Wardrobe","LinenRail",-6.72f,21.53f,1.59f,-90);
            var honey=Clay("Salon damask","#DEA951",new Vector2(1.2f,1.2f),damask,.42f);
            var salon=art.Find("Central salon");
            foreach(Transform seat in salon.Cast<Transform>().Where(t=>t.name is "Sofa" or "Armchair"))
            {
                Paint(seat.gameObject,honey,"Rose");
                Paint(seat.gameObject,ArtMaterials["Gilt"],"Walnut");
            }
            var throne=art.Find("Throne room");
            var pelmet=Place(throne,"Valance",new Vector3(18.29f,UpperLevel+4.68f,41.68f),0,new Vector3(2.04f,2.63f,1.3f));
            Paint(pelmet,Clay("Garnet velvet","#712134",Vector2.one),"Rose");
            foreach(int side in new[]{-1,1})
            {
                In("Ballroom","FlutedColumn",side*7.46f,34.43f,0,side*90,1.95f);
                In("Ballroom","FlutedColumn",side*7.46f,40.75f,0,side*90,1.95f);
                In("Music room","FlutedColumn",-14.5f+side*2.48f,49.43f,0,0,1.28f);
                In("Chapel","FlutedColumn",14.5f+side*2.48f,49.45f,0,0,1.29f);
                var pilaster=In("Central salon","FlutedColumn",side*5.93f,17.48f,0,0,1.34f);
                Paint(pilaster,ArtMaterials["Ivory"],"Dark");
                Paint(pilaster,ArtMaterials["Gilt"],"Blue");
                foreach(var zone in new[]{"Throne room","Ballroom","State dining"})
                {
                    float x=zone=="Throne room"?18.24f+side*1.98f:zone=="State dining"?-17.5f:side*4.93f;
                    float z=zone=="Throne room"?39.92f:zone=="State dining"?37.5f+side*2.48f:37.5f;
                    float y=zone=="Ballroom"?8.26f:5.81f;
                    var room=art.Find(zone);
                    var crown=Place(room,"Chandelier",new Vector3(x,UpperLevel+y,z),0,
                        Vector3.one*(zone=="Ballroom"?1.3f:.88f));
                    Place(crown.transform,"CrystalBasket",Vector3.zero);
                    float length=Zones.Single(s=>s.Name==zone).Height-y;
                    var chain=Place(room,"SoftBlock",new Vector3(x,UpperLevel+y+length*.5f,z),0,new Vector3(.045f,length,.045f));
                    Paint(chain,ArtMaterials["Gilt"]);
                    var fill=crown.GetComponentInChildren<Light>();
                    fill.range=6.8f;
                    fill.intensity=2.3f;
                    fill.shadowStrength=.48f;
                }
                foreach(float x in new[]{-5.31f,5.31f})
                {
                    var column=In("Ballroom","FlutedColumn",x,37.5f+side*4.94f,0,side<0?180:0,1.95f);
                    Paint(column,ArtMaterials["Ivory"],"Dark");
                    Paint(column,ArtMaterials["Stone"],"Blue");
                }
            }
            In("Music room","MantelClock",-19.04f,49.64f,1.94f,0,.93f);
            In("Ballroom","MantelClock",7.64f,39.78f,3.08f,90,1.23f);
            In("West gallery","MantelClock",-9.5f,17.65f,1.63f,0,.95f);
            In("East gallery","MantelClock",9.5f,6.35f,1.63f,180,.95f);
            In("North service corridor","MantelClock",-20.64f,30,1.67f,-90);
            In("North service corridor","MantelClock",20.64f,30,1.67f,90);
            foreach(float x in new[]{-18f,-9,-4,4,10,18})
                In("North service corridor",x<0?"ClayCameo":"ClayLandscape",x,31.68f,2.08f,0,.72f);
            foreach(int side in new[]{-1,1})
            {
                var room=side<0?"West service corridor":"East service corridor";
                foreach(float z in new[]{8.21f,14.5f,21.9f})
                    In(room,z<10?"PlateRail":z<18?"MantelClock":"ClayLandscape",side*20.68f,z,1.79f,side*90,.75f);
            }

            foreach(Transform bed in art.Cast<Transform>().SelectMany(room=>room.Cast<Transform>()).Where(t=>t.name=="Bed").ToArray())
            {
                var room=bed.parent;
                var quilt=Place(bed,"Quilt",Vector3.zero);
                string cloth=room.name switch
                {
                    "Guest two" or "Staff room" => "Sage", "Guest three" => "Cloth",
                    "Guest four" or "Royal suite" => "Rose", "Second bedroom" => "Linen", _ => "Blue"
                };
                Paint(quilt,ArtMaterials[cloth],"Blue");
                if(room.name is "Royal suite" or "Bedchamber" or "Second bedroom" or "Guest three")
                {
                    var drapes=Place(bed,"SilkCrown",Vector3.zero);
                    if(room.name=="Guest three") Paint(drapes,ArtMaterials["Blue"],"Sage");
                }
                if(room.name is "Staff room" or "Bedchamber")continue;
                var r=Zones.Single(z=>z.Name==room.name).Bounds;
                int sign=r.center.x<0?-1:1;
                In(room.name,room.name is "Guest two" or "Guest four"?"ClayCameo":"ClayLandscape",
                    r.center.x+.44f*sign,r.yMax-.315f,2.19f,0,.78f);
                In(room.name,"Luggage",r.center.x+sign*2.81f,r.yMin+.94f,.014f,sign*90,.94f);
                if(room.name is "Guest one" or "Second bedroom" or "Royal suite")
                    In(room.name,"MantelClock",r.center.x+sign*2.61f,r.yMax-.31f,2.28f,0,.64f);
            }
            foreach(Transform plant in art.Find("Winter garden").Cast<Transform>().Where(t=>t.name=="OrangeryPot").ToArray())
            {
                float distance=Mathf.Abs(plant.position.x);
                bool north=plant.position.z>46;
                if((distance>5 || distance<3)==north)
                    Place(plant,"Fern",Vector3.up*.54f,north?14:77,Vector3.one*(distance<3?1.13f:1.34f));
                if(distance>3 && distance<5) Paint(plant.gameObject,ArtMaterials["Blue"],"Copper");
                if(!north) Paint(plant.gameObject,ArtMaterials["Linen"],"Rose");
            }
            // Keep the glow within the ceiling of each space. Candlelight remains on the original switch.
            foreach(var name in new[]{"Ballroom","State dining","Throne room","Central salon","Music room","Chapel"})
            {
                var room=art.Find(name);
                var main=room.Find("Chandelier");
                if(!main) continue;
                var glow=main.Find("Candlelight/Warm glass");
                if(glow)
                {
                    glow.localPosition=new Vector3(0,.59f,0);
                    glow.GetComponent<Light>().intensity=.96f;
                }
            }
        }
    }
}
