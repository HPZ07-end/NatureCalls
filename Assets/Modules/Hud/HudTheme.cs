using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    // Shared presentation only. Map rules and the network never depend on a skin.
    internal sealed class HudTheme
    {
        internal readonly Color Ink, Accent, Paper;
        readonly int radius;
        readonly bool metal, gilded;
        Sprite plate;

        HudTheme(uint ink, uint accent, uint paper, int radius, bool metal = false, bool gilded = false)
        {
            static Color Rgb(uint n) => new Color32((byte)(n >> 16), (byte)(n >> 8), (byte)n, 255);
            Ink = Rgb(ink); Accent = Rgb(accent); Paper = Rgb(paper);
            this.radius = radius; this.metal = metal; this.gilded = gilded;
        }

        static readonly HudTheme ceramic = new(0x123641, 0x74dfcc, 0xfff6dd, 18);
        static readonly Dictionary<string,HudTheme> skins = new()
        {
            ["SpaceMapV2Prototype"] = new(0x172f3b, 0x79e2ce, 0xfff3db, 10, metal:true),
            ["Prison"] = new(0x202c2e, 0xffad53, 0xffefd1, 7, metal:true),
            ["Palace"] = new(0x382035, 0xecca80, 0xfff0cc, 15, gilded:true),
            ["Gallery"] = new(0x282346, 0xf0a3ab, 0xfff2d7, 22, gilded:true),
            ["Map1"] = new(0x203556, 0x8fcefd, 0xfff6ed, 12),
            ["Map2"] = new(0x173c36, 0xaad86d, 0xe8f7d5, 9, metal:true),
            ["Map3"] = new(0x382f23, 0xebc649, 0xfff4bc, 3),
            ["MapLayoutPrototype"] = new(0x24334b, 0x74eadc, 0xecffff, 5),
            ["DressingRoom"] = new(0x223e41, 0xf3c17a, 0xfff5e2, 20)
        };
        internal static HudTheme For(string scene) => scene != null && skins.TryGetValue(scene, out var skin) ? skin : ceramic;
        internal static HudTheme Current => For(Hud.World ? Hud.World.gameObject.scene.name : UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);

        // A nine-sliced relief. The bevel, inset rules and rivets stay the same size on large cards.
        internal void Frame(Image image)
        {
            if (!plate) plate = Bake();
            image.sprite = plate;
            image.type = Image.Type.Sliced;
            image.color = Color.white;
        }

        // IMGUI equivalent of Frame(Image), using the same relief and nine-slice border.
        GUIStyle frameStyle;
        internal void Frame(Rect rect)
        {
            if (!plate) plate = Bake();
            if (frameStyle == null || frameStyle.normal.background != plate.texture)
            {
                frameStyle = new GUIStyle { border = new RectOffset(24, 24, 24, 24) };
                frameStyle.normal.background = plate.texture;
            }
            if (Event.current.type == EventType.Repaint)
                frameStyle.Draw(rect, GUIContent.none, false, false, false, false);
        }

        Sprite Bake()
        {
            const int n = 80;
            var texture = new Texture2D(n,n,TextureFormat.RGBA32,false) { wrapMode=TextureWrapMode.Clamp, hideFlags=HideFlags.HideAndDontSave };
            var pixels = new Color32[n*n];
            for (int y=0; y<n; y++)
            for (int x=0; x<n; x++)
            {
                float u=Mathf.Min(x,n-1-x)+.5f, v=Mathf.Min(y,n-1-y)+.5f;
                var d = new Vector2(radius-u,radius-v);
                float inset=radius-Vector2.Max(d,Vector2.zero).magnitude-Mathf.Min(Mathf.Max(d.x,d.y),0);
                float light = (y>n/2 ? .14f : -.14f) * Mathf.Clamp01(1-inset/6);
                Color c=Color.Lerp(Ink,Paper,.065f*y/n);
                if (inset<2) c=Color.Lerp(Ink,Color.black,.65f);
                else if (inset<4 || gilded && inset>7 && inset<8.4f) c=Color.Lerp(Ink,Accent,gilded?.93f:.44f);
                if (metal)
                {
                    float dist=new Vector2(u-10,v-10).magnitude;
                    if(dist<3.8f) c=dist<2.6f ? Color.Lerp(Ink,Paper,.28f+.1f*(v-10)) : Ink*.4f;
                }
                if (gilded && Mathf.Abs(u-12)+Mathf.Abs(v-12)<3.5f) c=Accent;
                c+=new Color(light,light,light);
                c.a=Mathf.Clamp01(inset)*.96f;
                pixels[x+y*n]=c;
            }
            texture.SetPixels32(pixels); texture.Apply(false,true);
            var sprite=Sprite.Create(texture,new Rect(0,0,n,n),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,Vector4.one*24);
            sprite.hideFlags=HideFlags.HideAndDontSave;
            return sprite;
        }

        internal void Box(Rect rect)
        {
            var old = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,Ink,0,radius);
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,Accent,2,radius);
            GUI.color = old;
        }
    }
}
