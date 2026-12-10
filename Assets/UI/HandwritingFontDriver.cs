using UnityEngine;
using UnityEngine.SceneManagement;

namespace NatureCalls.UI
{
    public sealed class HandwritingFontDriver : MonoBehaviour
    {
        private float nextScan;
        private void OnEnable()=>SceneManager.sceneLoaded+=Loaded;
        private void OnDisable()=>SceneManager.sceneLoaded-=Loaded;
        private void Loaded(Scene scene,LoadSceneMode mode)=>HandwritingFont.ApplyAll();
        private void LateUpdate(){if(Time.unscaledTime<nextScan)return;nextScan=Time.unscaledTime+.25f;HandwritingFont.ApplyAll();}
    }
}
