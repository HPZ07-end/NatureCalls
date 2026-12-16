using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    public static partial class PalaceBuilder
    {
        private static void ConfigureRendering(Transform root, UnityEngine.Camera viewer, SerializedObject settings)
        {
            const string rendererPath = "Assets/Settings/PalaceRenderer.asset";
            var slot = settings.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (!renderer)
            {
                renderer = Object.Instantiate((UniversalRendererData)slot.objectReferenceValue);
                renderer.name = "PalaceRenderer";
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }
            // Clustered lighting prevents changes in the closest 8 lights as the player turns.
            renderer.renderingMode = RenderingMode.ForwardPlus;
            var ao = renderer.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().FirstOrDefault();
            if (!ao)
            {
                ao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ao.name = "Clay contact";
                AssetDatabase.AddObjectToAsset(ao,renderer);
                renderer.rendererFeatures.Add(ao);
                var data = new SerializedObject(renderer);
                var ids = data.FindProperty("m_RendererFeatureMap");
                ids.arraySize = renderer.rendererFeatures.Count;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ao, out string _, out long id);
                ids.GetArrayElementAtIndex(ids.arraySize - 1).longValue = id;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            var feature = new SerializedObject(ao);
            var props = feature.FindProperty("m_Settings");
            props.FindPropertyRelative("AOMethod").enumValueIndex = 1; // stable interleaved gradient
            props.FindPropertyRelative("Intensity").floatValue = 1.12f;
            props.FindPropertyRelative("Radius").floatValue = .165f;
            props.FindPropertyRelative("DirectLightingStrength").floatValue = .36f;
            props.FindPropertyRelative("Falloff").floatValue = 17f;
            feature.ApplyModifiedPropertiesWithoutUndo();
            ao.Create();
            EditorUtility.SetDirty(renderer);
            slot.objectReferenceValue = renderer;
            settings.FindProperty("m_MSAA").intValue = 4;
            settings.FindProperty("m_ReflectionProbeBoxProjection").boolValue = true;
            settings.FindProperty("m_ReflectionProbeBlending").boolValue = true;
            settings.FindProperty("m_RequireDepthTexture").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();

            // Keep the total requested shadow area below the atlas limit, even looking across all rooms.
            foreach(var light in root.GetComponentsInChildren<Light>())
            {
                if(light.shadows==LightShadows.None) continue;
                bool key=light.name is "Throne wash" or "Table wash" or "Stair wash" or "Window light" ||
                    (light.name=="Candlelight" && light.range>9);
                var data=new SerializedObject(light.GetUniversalAdditionalLightData());
                data.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue=key?2:0;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.66f,.675f,.72f);
            RenderSettings.ambientEquatorColor=new Color(.532f,.493f,.448f);
            RenderSettings.ambientGroundColor=new Color(.405f,.305f,.265f);
            RenderSettings.reflectionIntensity=.47f;
            const string profilePath = "Assets/Settings/PalaceVolume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile,profilePath);
            }
            T Effect<T>() where T : VolumeComponent
            {
                if (!profile.TryGet<T>(out var component))
                {
                    component = profile.Add<T>();
                    AssetDatabase.AddObjectToAsset(component,profile);
                }
                EditorUtility.SetDirty(component);
                return component;
            }
            var bloom=Effect<Bloom>();
            bloom.threshold.Override(1.07f);
            bloom.intensity.Override(.115f);
            bloom.scatter.Override(.46f);
            Effect<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var focus=Effect<DepthOfField>();
            focus.mode.Override(DepthOfFieldMode.Gaussian);
            focus.gaussianStart.Override(11f);
            focus.gaussianEnd.Override(25f);
            focus.gaussianMaxRadius.Override(.62f);
            focus.highQualitySampling.Override(true);
            var grade=Effect<ColorAdjustments>();
            grade.postExposure.Override(.43f);
            grade.contrast.Override(5);
            var volume=Node(root,"Palace light",Vector3.zero).gameObject.AddComponent<Volume>();
            volume.isGlobal=true;
            volume.sharedProfile=profile;
            EditorUtility.SetDirty(profile);
            viewer.allowMSAA=true;
            viewer.allowHDR=true;
            viewer.GetUniversalAdditionalCameraData().renderPostProcessing=true;
        }

        // Capture low-frequency reflections from the authored room once, with no runtime cube cameras.
        private static void RoomReflections(Transform root)
        {
            const string dir=ArtPath+"/Reflections";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(ArtPath,"Reflections");
            var eye = new GameObject("Probe capture").AddComponent<UnityEngine.Camera>();
            eye.enabled=false;
            eye.nearClipPlane=.12f;
            eye.farClipPlane=32;
            eye.allowHDR=false;
            eye.clearFlags=CameraClearFlags.SolidColor;
            eye.backgroundColor=new Color(.44f,.41f,.38f);
            bool render=SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null;
            try
            {
                foreach(var p in root.GetComponentsInChildren<ReflectionProbe>(true)) p.enabled=false;
                foreach(var zone in Zones)
                {
                    var rect=zone.Bounds;
                    var pos=new Vector3(rect.center.x,zone.Elevation+1.95f,rect.center.y);
                    var path=dir+"/"+zone.Name+".asset";
                    var cube=AssetDatabase.LoadAssetAtPath<Cubemap>(path);
                    if(!cube)
                    {
                        if(!render) continue;
                        cube=new Cubemap(64,TextureFormat.RGBA32,true);
                        AssetDatabase.CreateAsset(cube,path);
                    }
                    if(render)
                    {
                        eye.transform.position=pos;
                        if(!eye.RenderToCubemap(cube)) throw new System.InvalidOperationException("Probe capture failed in "+zone.Name);
                        cube.Apply(true);
                        cube.filterMode=FilterMode.Trilinear;
                        EditorUtility.SetDirty(cube);
                    }
                    var room=root.Find(zone.Name);
                    var existing=room.Find("Interior reflection");
                    var probe=existing ? existing.GetComponent<ReflectionProbe>() :
                        Node(room,"Interior reflection",pos).gameObject.AddComponent<ReflectionProbe>();
                    probe.mode=ReflectionProbeMode.Custom;
                    probe.customBakedTexture=cube;
                    probe.boxProjection=true;
                    probe.center=Vector3.up*(zone.Height*.5f-1.95f);
                    probe.size=new Vector3(rect.width,zone.Height,rect.height);
                    probe.intensity=.68f;
                    probe.blendDistance=.3f;
                    probe.enabled=false;
                }
                foreach(var p in root.GetComponentsInChildren<ReflectionProbe>(true)) p.enabled=true;
                AssetDatabase.SaveAssets();
            }
            finally { Object.DestroyImmediate(eye.gameObject); }
        }
    }
}
