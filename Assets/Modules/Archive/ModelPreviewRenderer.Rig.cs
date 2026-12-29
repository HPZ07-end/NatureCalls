using System.Collections.Generic;
using UnityEngine;
using NatureCalls.Player;

namespace NatureCalls.Archive
{
    internal sealed partial class ModelPreviewRenderer
    {
        readonly Dictionary<Transform,Transform> bones=new();
        readonly Dictionary<HumanBodyBones,(Transform node,Quaternion rest)> joints=new();
        Transform character;
        // Rebuild only skin and joint transforms. Never clone the player's behaviours.
        void Articulate(Transform person,int chapter)
        {
            var look=person.GetComponent<PlayerAppearance>();
            if(!look || !look.ActiveAnimator || look.OutfitRenderer is not SkinnedMeshRenderer source)return;
            var wardrobe=look.ActiveAnimator.transform.parent.GetComponent<MapOutfit>();
            if(!wardrobe)return;
            character=new GameObject("Woodcut").transform;
            character.SetParent(model.transform,false);
            Transform Copy(Transform t)
            {
                if(!t || t==person)return character;
                if(bones.TryGetValue(t,out var known))return known;
                var b=new GameObject(t.name).transform;
                b.SetParent(Copy(t.parent),false);
                b.SetLocalPositionAndRotation(t.localPosition,t.localRotation);
                b.localScale=t.localScale;
                bones.Add(t,b);return b;
            }
            foreach(var part in model.GetComponentsInChildren<MeshRenderer>())part.enabled=false;
            var host=Copy(source.transform);host.gameObject.layer=31;
            var skin=host.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.bones=System.Array.ConvertAll(source.bones,Copy);
            skin.rootBone=Copy(source.rootBone);
            wardrobe.Dress(skin,chapter==3,chapter==1);
            if(chapter==2)skin.sharedMesh=wardrobe.Prison;
            skin.localBounds=source.localBounds;skin.updateWhenOffscreen=true;
            foreach(var key in new[]{HumanBodyBones.Head,HumanBodyBones.LeftUpperArm,HumanBodyBones.RightUpperArm,
                HumanBodyBones.LeftLowerArm,HumanBodyBones.RightLowerArm,HumanBodyBones.LeftUpperLeg,HumanBodyBones.RightUpperLeg,
                HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightLowerLeg})
            {
                var b=PlayerAppearance.FindBone(look.ActiveAnimator,key);
                if(b && bones.TryGetValue(b,out var node))joints.Add(key,(node,node.localRotation));
            }
        }
        void Pose(int chapter,bool done,float phase)
        {
            if(!character)return;
            void Bend(HumanBodyBones bone,float pitch,float yaw=0)
            {
                if(!joints.TryGetValue(bone,out var part))return;
                part.node.localRotation=part.rest;
                part.node.rotation=Quaternion.AngleAxis(pitch,character.right)*Quaternion.AngleAxis(yaw,character.up)*part.node.rotation;
            }
            bool sitting=done && (chapter==2 || chapter==0);
            float stride=!done && chapter<2?Mathf.Cos(phase)*Mathf.Sin(phase*8)*26:0;
            float drift=chapter==3?Mathf.Sin(phase)*14:0;
            float reach=chapter==1 || sitting? -57:chapter==3 && done?-85:0;
            Bend(HumanBodyBones.Head,done?9:3,done?5*Mathf.Sin(phase):18*Mathf.Cos(phase));
            Bend(HumanBodyBones.LeftUpperLeg,sitting?-89:stride+drift);
            Bend(HumanBodyBones.RightUpperLeg,sitting?-89:-stride-drift);
            Bend(HumanBodyBones.LeftLowerLeg,sitting?87:Mathf.Max(0,-stride));
            Bend(HumanBodyBones.RightLowerLeg,sitting?87:Mathf.Max(0,stride));
            Bend(HumanBodyBones.LeftUpperArm,reach*.5f-stride*.75f+drift);
            Bend(HumanBodyBones.RightUpperArm,reach*.5f+stride*.75f-drift);
            Bend(HumanBodyBones.LeftLowerArm,reach);
            Bend(HumanBodyBones.RightLowerArm,reach);
        }
    }
}
