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
            foreach(float z in new[]{-1.45f,2.45f})
            {
                Table("State dining",14.5f,z,.988f);
                foreach(float dz in new[]{-1.09f,1.09f})
                    In("State dining","Candelabrum",14.5f,z+dz,.911f,0,.92f);
            }
            In("Royal suite","Journal",-13.72f,9.9f,.872f,180);
            In("Kitchen","Cookware",17.24f,25.12f,.96f,90);
            In("Kitchen","PlateRail",12.55f,27.66f,1.96f);
            In("Pantry","PlateRail",12.95f,18.32f,2.54f,180);
            In("Bathroom","LinenRail",-.67f,25.81f,1.77f,-90);
            In("WC","LinenRail",5.29f,25.6f,1.69f,-90,.76f);
            In("Store room","LinenRail",-16,.32f,1.56f,180,1.37f);
            In("State dining","PlateRail",19.66f,-1.3f,1.62f,90);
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
            foreach(int side in new[]{-1,1})
            {
                var pilaster=In("Central salon","FlutedColumn",side*5.93f,17.48f,0,0,1.34f);
                Paint(pilaster,ArtMaterials["Ivory"],"Dark");
                Paint(pilaster,ArtMaterials["Gilt"],"Blue");
                var room=art.Find("State dining");
                var column=In("State dining","FlutedColumn",11.55f,.5f+side*4.65f,0,-90,1.45f);
                Paint(column,ArtMaterials["Gilt"],"Blue");
                var crown=Place(room,"Chandelier",new Vector3(14.5f,UpperLevel+5.81f,.5f+side*1.95f),0,Vector3.one*.88f);
                Place(crown.transform,"CrystalBasket",Vector3.zero);
                float length=Zones.Single(s=>s.Name=="State dining").Height-5.81f;
                var chain=Place(room,"SoftBlock",crown.transform.position+Vector3.up*(length*.5f),0,new Vector3(.045f,length,.045f));
                Paint(chain,ArtMaterials["Gilt"]);
                var fill=crown.GetComponentInChildren<Light>();
                fill.range=6.8f;
                fill.intensity=2.3f;
                fill.shadowStrength=.48f;
            }
            In("West gallery","MantelClock",-9.5f,17.65f,1.63f,0,.95f);
            In("East gallery","MantelClock",9.5f,6.35f,1.63f,180,.95f);
            foreach(Transform bed in art.Cast<Transform>().SelectMany(room=>room.Cast<Transform>()).Where(t=>t.name=="Bed").ToArray())
            {
                var room=bed.parent;
                var quilt=Place(bed,"Quilt",Vector3.zero);
                Paint(quilt,ArtMaterials[room.name=="Royal suite" ? "Rose" : "Blue"],"Blue");
                Place(bed,"SilkCrown",Vector3.zero);
                if(room.name!="Royal suite") continue;
                In(room.name,"ClayLandscape",-15.94f,17.685f,2.19f,0,.78f);
                In(room.name,"Luggage",-18.94f,6.94f,.014f,-90,.94f);
                In(room.name,"MantelClock",-18.11f,17.69f,2.66f,0,.64f);
            }
            In("Store room","ClayLandscape",-11.32f,2.86f,1.95f,90,.78f);
            In("Store room","MantelClock",-18.92f,5.65f,2.03f,0,.73f);
            Place(art.Find("Store room/OrangeryPot"),"Fern",Vector3.up*.54f,14,Vector3.one*1.13f);
            foreach(var name in new[]{"State dining","Central salon"})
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
