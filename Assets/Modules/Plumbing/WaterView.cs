using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace NatureCalls.Facility
{
    public sealed class WaterView : MonoBehaviour
    {
        private Toilet toilet;
        private Transform surface, lid;
        private Material material;
        private int serial;
        private float shake;
        private readonly Dictionary<Transform,Vector3> props = new();
        private void Start()
        {
            toilet = GetComponent<Toilet>(); serial = toilet.StrongFlushSerial;
            material = new Material(MessArt.Current.Urine); material.color = new Color(.35f,.65f,.8f,.65f);
            surface = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform; surface.name = "Bowl water level";
            Destroy(surface.GetComponent<Collider>()); surface.SetParent(transform, true);
            surface.GetComponent<Renderer>().sharedMaterial = material;
            var flush = Object.FindObjectsByType<ToiletFlushButton>(FindObjectsSortMode.None).FirstOrDefault(f=>f.Toilet==toilet);
            if (flush != null)
            {
                lid = GameObject.CreatePrimitive(PrimitiveType.Cube).transform; lid.name="Water tank cover";
                // The primitive's built-in material has no URP pass in the Player.
                var porcelain = GetComponentsInChildren<MeshRenderer>()
                    .Select(r => r.sharedMaterial).FirstOrDefault(m => m && m.name == "Porcelain");
                lid.GetComponent<Renderer>().sharedMaterial = porcelain ? porcelain : material;
                Destroy(lid.GetComponent<Collider>()); lid.SetParent(flush.transform, false);
                lid.localPosition = new Vector3(-.2f,.17f,0); lid.localScale = new Vector3(.42f,.035f,.25f);
                // The Palace button sits on the front of a real tank, so the cover belongs on top of that tank.
                if (flush.transform.parent.name == "Cistern") lid.position = flush.transform.parent.TransformPoint(0, 1.435f, 0);
            }
            foreach (var mesh in (transform.parent ?? transform).GetComponentsInChildren<MeshFilter>())
                if (mesh.GetComponent<Collider>() == null && mesh.transform != surface && mesh.transform != lid) props[mesh.transform]=mesh.transform.localPosition;
        }
        private void LateUpdate()
        {
            if (toilet == null || surface == null) return;
            surface.position = toilet.TargetCenter + Vector3.up*(.005f+.18f*toilet.Water.Extra/4);
            surface.localScale=new Vector3(.32f,.005f,.32f);
            surface.gameObject.SetActive(toilet.Water.Extra>.01f);
            if(lid!=null)lid.localRotation=Quaternion.RotateTowards(lid.localRotation,Quaternion.Euler(toilet.LidOpen?-75:0,0,0),Time.deltaTime*180);
            if(serial!=toilet.StrongFlushSerial){serial=toilet.StrongFlushSerial;shake=1;}
            if(shake<=0)return;
            shake=Mathf.Max(0,shake-Time.deltaTime);
            var offset=new Vector3(Mathf.Sin(shake*95),Mathf.Sin(shake*73),0)*(.018f*shake);
            foreach(var pair in props)if(pair.Key!=null)pair.Key.localPosition=pair.Value+offset;
        }
        private void OnDestroy(){foreach(var p in props)if(p.Key!=null)p.Key.localPosition=p.Value;if(material!=null)Destroy(material);}
    }
}
