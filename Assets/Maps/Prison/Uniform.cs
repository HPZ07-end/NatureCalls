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
            int index = (int)appearance.BodyType;
            skin.sharedMesh = prison.Meshes[index];
            coat = new Material(prison.Uniforms[index]);
            var copy = skin.sharedMaterials;
            copy[1] = coat;
            skin.sharedMaterials = copy;
            // Preserve the same catalogue tint block as the lobby and the first-person sleeve mesh.
            skin.SetPropertyBlock(block,1);
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var previous = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(512,512);
            Graphics.Blit(coat.mainTexture,rt);
            RenderTexture.active = rt;
            numbered = new Texture2D(512,512,TextureFormat.RGBA32,true);
            numbered.ReadPixels(new Rect(0,0,512,512),0,0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            // Remove the baked orange hue while retaining fabric shading and dark seam values.
            var pixels = numbered.GetPixels32();
            for (int i=0;i<pixels.Length;i++)
            {
                byte value = (byte)Mathf.Min(255, pixels[i].r * 1.32f);
                pixels[i] = new Color32(value,value,value,pixels[i].a);
            }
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
