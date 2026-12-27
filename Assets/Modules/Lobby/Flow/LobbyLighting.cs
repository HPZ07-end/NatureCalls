using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NatureCalls.Map
{
    /// <summary>
    /// Scopes the Palace clay render pipeline (MSAA, additional-light shadows) to the DressingRoom lobby.
    /// The rest of the project keeps its own pipeline; entering a map restores the previous quality level.
    /// </summary>
    public sealed class LobbyLighting : MonoBehaviour
    {
        public RenderPipelineAsset Pipeline;
        private bool applied;
        private RenderPipelineAsset previous;
        private int previousSamples;

        private void Awake()
        {
            // Spread the warm pools of light away from the clay walls.
            foreach (var lamp in GetComponentsInChildren<Light>())
            {
                if (lamp.name.StartsWith("Mirror Wall Light "))
                {
                    lamp.intensity = .64f;
                    var position = lamp.transform.position;
                    position.x = Mathf.Clamp(position.x, -4.1f, 4.1f);
                    lamp.transform.position = position + Vector3.forward * .42f;
                }
                else if (lamp.name == "Map Door Light")
                {
                    lamp.intensity = .53f;
                    lamp.transform.position += Vector3.left * .45f;
                }
            }
        }

        private void OnEnable()
        {
            if (Pipeline == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            previous = QualitySettings.renderPipeline;
            previousSamples = QualitySettings.antiAliasing;
            QualitySettings.renderPipeline = Pipeline;
            applied = true;
        }

        // The player camera is created with post processing off; the clay look relies on the scene volume.
        // Reflection cameras render to textures but must match, so the mirror image is graded the same way.
        private void LateUpdate()
        {
            if (!applied) return;
            foreach (var camera in UnityEngine.Camera.allCameras)
            {
                var data = camera.GetUniversalAdditionalCameraData();
                if (data == null || data.renderPostProcessing) continue;
                var isReflection = camera.targetTexture != null &&
                    (camera.transform.parent == null || camera.transform.parent.GetComponentInParent<NatureCalls.Facility.PlanarMirror>() != null);
                if (camera.targetTexture == null || isReflection) data.renderPostProcessing = true;
            }
        }

        private void OnDisable()
        {
            if (!applied) return;
            applied = false;
            if (QualitySettings.renderPipeline != Pipeline) return;
            QualitySettings.renderPipeline = previous;
            if (QualitySettings.antiAliasing != previousSamples) QualitySettings.antiAliasing = previousSamples;
        }
    }
}
