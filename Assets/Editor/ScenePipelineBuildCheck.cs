using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NatureCalls.Editor
{
    public sealed class ScenePipelineBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;

        // LobbyLighting switches pipelines at runtime. URP strips SSAO before the scene loads.
        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platformGroup == BuildTargetGroup.Standalone &&
                EditorUserBuildSettings.standaloneBuildSubtarget == StandaloneBuildSubtarget.Server) return;

            var pipelines = new List<UniversalRenderPipelineAsset>();
            if (!report.summary.platform.TryGetRenderPipelineAssets(pipelines))
                throw new BuildFailedException("No URP assets found for the player build.");

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            foreach (var path in AssetDatabase.GetDependencies(scenes))
            {
                if (!path.EndsWith(".asset", System.StringComparison.OrdinalIgnoreCase) ||
                    AssetDatabase.GetMainAssetTypeAtPath(path) != typeof(UniversalRenderPipelineAsset)) continue;
                if (!pipelines.Contains(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path)))
                    throw new BuildFailedException($"URP will strip resources needed by {path}. " +
                        "Run NatureCalls/Rendering/Include Scene Pipelines and rebuild.");
            }
        }

        [MenuItem("NatureCalls/Rendering/Include Scene Pipelines")]
        public static void IncludeScenePipelines()
        {
            var settings = GraphicsSettings.GetRenderPipelineSettings<IncludeAdditionalRPAssets>();
            settings.includeReferencedInScenes = true;
            var asset = AssetDatabase.LoadAssetAtPath<RenderPipelineGlobalSettings>(
                "Assets/UniversalRenderPipelineGlobalSettings.asset");
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
    }
}
