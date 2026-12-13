using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    public static class HandwritingFont
    {
        private static Font font;
        public static Font Shared=>font!=null?font:font=Resources.Load<Font>("Fonts/LXGWWenKaiLite-Regular");
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if(Core.RuntimeMode.Dedicated)return;
            if(Object.FindFirstObjectByType<HandwritingFontDriver>()==null)
            {var go=new GameObject("Handwriting UI typography");Object.DontDestroyOnLoad(go);go.AddComponent<HandwritingFontDriver>();}
            ApplyAll();
        }
        public static void ApplyAll()
        {
            if(Shared==null)return;
            foreach(var label in Object.FindObjectsByType<Text>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(label.font!=Shared)label.font=Shared;
            foreach(var label in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(label.font!=Shared){label.font=Shared;var renderer=label.GetComponent<MeshRenderer>();if(renderer!=null)renderer.sharedMaterial=Shared.material;}
        }
        public static void ApplyGui()
        {
            if(Shared==null)return;
            GUI.skin.font=Shared;
            foreach(var style in new[]{GUI.skin.label,GUI.skin.box,GUI.skin.button,GUI.skin.toggle,GUI.skin.textArea,GUI.skin.textField,GUI.skin.window})style.font=Shared;
        }
    }
}
