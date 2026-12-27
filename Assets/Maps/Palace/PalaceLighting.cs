using UnityEngine;
using UnityEngine.Rendering;

namespace NatureCalls.Map
{
    // Scope the additional shadow atlas to the palace and restore the user's quality level on exit.
    public sealed class PalaceLighting : MonoBehaviour
    {
        public RenderPipelineAsset Pipeline;
        private Override active;

        // URP copies the pipeline MSAA level into QualitySettings when it initialises.
        // Restore both values so a render or a map change does not edit other levels.
        public readonly struct Override : System.IDisposable
        {
            private readonly RenderPipelineAsset pipeline, previous;
            private readonly int samples;
            public Override(RenderPipelineAsset asset)
            {
                previous=QualitySettings.renderPipeline;
                samples=QualitySettings.antiAliasing;
                pipeline=asset;
                if(asset!=null) QualitySettings.renderPipeline=asset;
            }

            public void Dispose()
            {
                if(pipeline==null || QualitySettings.renderPipeline!=pipeline)return;
                QualitySettings.renderPipeline=previous;
                if(QualitySettings.antiAliasing!=samples) QualitySettings.antiAliasing=samples;
            }
        }

        private void Start() => gameObject.AddComponent<PalaceVisibility>();

        private void OnEnable()
        {
            if (Pipeline != null && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                active=new Override(Pipeline);
        }

        private void OnDisable() => active.Dispose();
    }
}
