using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NatureCalls.Camera
{
    /// <summary>
    /// Caps how many pixels the 3D scene is drawn with. Retina and 4K windows draw it smaller and scale it up,
    /// while overlay UI stays at native resolution. Windows up to 1080p are never reduced.
    /// </summary>
    internal static class RenderBudget
    {
        internal const float MaxPixels = 2.6e6f;
        private static readonly Dictionary<UniversalRenderPipelineAsset, float> authored = new();
        private static UniversalRenderPipelineAsset current;
        private static int width, height;

        internal static float Scale(int width, int height) =>
            width <= 0 || height <= 0 ? 1 : Mathf.Min(1, Mathf.Sqrt(MaxPixels / ((float)width * height)));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            // In the Editor this would write into the shared pipeline assets.
            if (Application.isEditor || Core.RuntimeMode.Dedicated) return;
            RenderPipelineManager.beginContextRendering += (_, _) => Apply();
        }

        // Maps swap pipeline assets, and the window can be resized at any time.
        private static void Apply()
        {
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset pipeline ||
                pipeline == current && width == Screen.width && height == Screen.height) return;
            current = pipeline;
            width = Screen.width;
            height = Screen.height;
            if (!authored.TryGetValue(pipeline, out float scale)) authored[pipeline] = scale = pipeline.renderScale;
            pipeline.renderScale = scale * Scale(width, height);
        }
    }
}
