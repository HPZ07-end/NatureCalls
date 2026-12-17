using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;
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

            var paint = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Models/Characters/Clay/Clay.mat");
            if (!paint || !paint.mainTexture || !paint.mainTexture.isDataSRGB)
                throw new BuildFailedException("Missing or linear character palette. Reimport via ClayImport.Import with sRGB pigments.");

            var pipelines = new List<UniversalRenderPipelineAsset>();
            if (!report.summary.platform.TryGetRenderPipelineAssets(pipelines))
                throw new BuildFailedException("No URP assets found for the player build.");

            // Scene dependencies include the renderer resources, but Unity's keyword
            // prefilter also needs the Forward+ pipeline in the target's quality settings.
            var target = NamedBuildTarget.FromBuildTargetGroup(report.summary.platformGroup).TargetName;
            QualitySettings.GetRenderPipelineAssetsForPlatform<UniversalRenderPipelineAsset>(
                target, out var qualityPipelines, out bool allOverridden);
            if ((!allOverridden || QualitySettings.GetActiveQualityLevelsForPlatformCount(target) == 0)
                && GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset fallback)
                qualityPipelines.Add(fallback);

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            foreach (var path in AssetDatabase.GetDependencies(scenes))
            {
                if (!path.EndsWith(".asset", System.StringComparison.OrdinalIgnoreCase) ||
                    AssetDatabase.GetMainAssetTypeAtPath(path) != typeof(UniversalRenderPipelineAsset)) continue;
                var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (!pipelines.Contains(pipeline))
                    throw new BuildFailedException($"URP will strip resources needed by {path}. " +
                        "Run NatureCalls/Rendering/Include Scene Pipelines and rebuild.");
                if (!qualityPipelines.Contains(pipeline))
                    throw new BuildFailedException($"Unity may strip lighting variants needed by {path}. " +
                        $"Assign this pipeline to a quality level enabled for {target} in Project Settings > Quality.");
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
