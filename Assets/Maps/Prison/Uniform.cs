using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    [DefaultExecutionOrder(-20)]
    public sealed class Uniform : MonoBehaviour
    {
        PlayerAppearance appearance;
        Prison prison;
        int slot;
        SkinnedMeshRenderer skin;
        Mesh mesh;
        Material[] materials;
        MaterialPropertyBlock block;
        Material coat;
        Texture2D numbered;

        internal void Bind(Prison map, int index)
        {
            prison = map;
            slot = index;
            appearance = GetComponent<PlayerAppearance>();
            LateUpdate();
        }
        void LateUpdate()
        {
            if (!prison || !MapRules.Current.Prison) { Destroy(this); return; }
            if (!appearance || !appearance.OutfitRenderer || skin == appearance.OutfitRenderer) return;
            Restore();
            appearance.ResetClothing();
            skin = (SkinnedMeshRenderer)appearance.OutfitRenderer;
            mesh = skin.sharedMesh;
            materials = skin.sharedMaterials;
            block = new MaterialPropertyBlock();
            skin.GetPropertyBlock(block,1);
            var wardrobe = appearance.ActiveAnimator.transform.parent.GetComponent<MapOutfit>();
            skin.sharedMesh = wardrobe.Prison;
            coat = new Material(wardrobe.Fabric);
            var copy = skin.sharedMaterials;
            copy[1] = coat;
            skin.sharedMaterials = copy;
            // Preserve the same catalogue tint block as the lobby and the first-person sleeve mesh.
            skin.SetPropertyBlock(block,1);
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            numbered = new Texture2D(512,512,TextureFormat.RGBA32,true);
            var pixels = new Color32[512*512];
            System.Array.Fill(pixels, new Color32(255,255,255,255));
            numbered.SetPixels32(pixels);
            string[] glyphs = {"010110010010111","111001111100111","111001111001111","101101111001001","000000111000000"};
            int col = 147;
            foreach (int digit in new[]{slot,4,0})
            {
                for (int i=0;i<15;i++)
                    if (glyphs[digit][i]=='1')
                        for (int a=0;a<3;a++) for (int b=0;b<3;b++)
                            numbered.SetPixel(col+i%3*3+a,328-i/3*3+b,Color.black);
                col += 13;
            }
            numbered.Apply();
            coat.mainTexture = numbered;
        }
        void Restore()
        {
            if (skin && appearance)
            {
                appearance.ResetClothing();
                skin.sharedMesh = mesh;
                skin.sharedMaterials = materials;
                skin.SetPropertyBlock(block,1);
            }
            if (coat) Destroy(coat);
            if (numbered) Destroy(numbered);
        }
        void OnDestroy() => Restore();
    }
}
