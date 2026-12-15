using UnityEngine;
using UnityEngine.Rendering;

namespace NatureCalls.Map
{
    // Scope the additional shadow atlas to the palace and restore the user's quality level on exit.
    public sealed class PalaceLighting : MonoBehaviour
    {
        public RenderPipelineAsset Pipeline;
        private RenderPipelineAsset previous;

        private void OnEnable()
        {
            previous = QualitySettings.renderPipeline;
            if (Pipeline != null && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                QualitySettings.renderPipeline = Pipeline;
        }

        private void OnDisable()
        {
            if (QualitySettings.renderPipeline == Pipeline) QualitySettings.renderPipeline = previous;
        }
    }
}
