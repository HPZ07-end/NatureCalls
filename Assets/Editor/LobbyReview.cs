using System;
using System.Globalization;
using System.IO;
using NatureCalls.Camera;
using NatureCalls.Facility;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace NatureCalls.Editor
{
    /// <summary>
    /// Captures the lobby hall at player height and measures rotation flicker and exposure, so the clay
    /// baseline can be compared with the Palace review numbers instead of judged by memory.
    /// </summary>
    public static class LobbyReview
    {
        private static readonly string[] Names =
        {
            "compartment-toilet", "compartment-door", "hall-mirrors", "hall-compartments",
            "mirror-close", "map-door", "hall-overview", "swatch-close"
        };

        private static readonly Vector3[] Positions =
        {
            new(-4.125f, 1.55f, 20.80f), new(-4.125f, 1.55f, 21.90f),
            new(0, 1.60f, 17.80f), new(0, 1.60f, 16.80f),
            new(-4.125f, 1.55f, 14.60f), new(3.20f, 1.55f, 15.55f),
            new(-4.90f, 2.40f, 19.60f), new(-3.30f, 1.45f, 14.20f)
        };

        private static readonly Vector3[] Targets =
        {
            new(-4.125f, 1.35f, 22.40f), new(-4.125f, 1.50f, 19.00f),
            new(0, 1.35f, 13.40f), new(0, 1.60f, 21.00f),
            new(-4.125f, 1.50f, 13.10f), new(5.45f, 1.30f, 15.55f),
            new(2.50f, 1.20f, 14.20f), new(-3.265f, .95f, 13.72f)
        };

        public static void Review()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("lobby-review needs UNITY_NOGRAPHICS=0");
            var pass = Environment.GetEnvironmentVariable("LOBBY_PASS") ?? "after";
            if (string.IsNullOrWhiteSpace(pass) || pass.Contains("..") || pass.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("Use a folder name for LOBBY_PASS");
            var folder = Path.Combine("Artifacts/LobbyReview", pass);
            Directory.CreateDirectory(folder);

            EditorSceneManager.OpenScene(DressingRoomSceneBuilder.ScenePath);
            // Runtime swaps world labels to the handwriting font; the review must match that look.
            NatureCalls.UI.HandwritingFont.ApplyAll();
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PalacePipeline.asset");
            if (pipeline == null) throw new FileNotFoundException("PalacePipeline is missing.", "Assets/Settings/PalacePipeline.asset");
            var template = Object.FindFirstObjectByType<CameraController>(FindObjectsInactive.Include);
            if (template == null || template.Output == null) throw new InvalidOperationException("The dressing-room camera is missing.");

            var camObject = new GameObject("Lobby review camera");
            var camera = camObject.AddComponent<UnityEngine.Camera>();
            camera.CopyFrom(template.Output);
            camera.enabled = false;
            camera.allowMSAA = true;
            camera.nearClipPlane = .03f;
            camera.farClipPlane = 45;
            camera.fieldOfView = 66;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.16f, .17f, .19f);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.targetTexture = null;

            const int width = 1280, height = 800, sheetWidth = 416, sheetHeight = 260;
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB, pipeline.msaaSampleCount);
            var small = RenderTexture.GetTemporary(sheetWidth, sheetHeight);
            var shot = new Texture2D(width, height, TextureFormat.RGB24, false);
            var sheet = new Texture2D(sheetWidth * 2, sheetHeight * 4, TextureFormat.RGB24, false);
            var previousPipeline = QualitySettings.renderPipeline;
            var previousSamples = QualitySettings.antiAliasing;
            using var clayscope = new NatureCalls.Map.PalaceLighting.Override(pipeline);
            try
            {
                QualitySettings.renderPipeline = pipeline;
                camera.targetTexture = rt;
                using var csv = new StreamWriter(Path.Combine(folder, "lobby-review.csv"));
                csv.WriteLine("index,view,meanLuma,clippedHighPermille,clippedLowPermille,rotatingOutliersPerMillion");
                for (int index = 0; index < Names.Length; index++)
                {
                    var rotation = Quaternion.LookRotation(Targets[index] - Positions[index], Vector3.up);
                    void Shoot(Quaternion value)
                    {
                        camera.transform.SetPositionAndRotation(Positions[index], value);
                        camera.Render();
                        RenderTexture.active = rt;
                        shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    }
                    Shoot(rotation);
                    // LateUpdate does not run in the review, so drive the planar mirrors by hand:
                    // borrow the review camera as the viewer to capture real reflections.
                    var mirrors = Object.FindObjectsByType<PlanarMirror>(FindObjectsSortMode.None);
                    foreach (var mirror in mirrors) mirror.RenderInView(camera);
                    Shoot(rotation);
                    File.WriteAllBytes(Path.Combine(folder, $"{index:00}-{Names[index]}.jpg"), shot.EncodeToJPG(94));
                    Graphics.Blit(rt, small);
                    RenderTexture.active = small;
                    sheet.ReadPixels(new Rect(0, 0, sheetWidth, sheetHeight),
                        index % 2 * sheetWidth, (3 - index / 2) * sheetHeight);

                    var baseline = shot.GetPixels32();
                    long samples = 0, outliers = 0;
                    foreach (int degree in new[] { 1, 2, 3, 2, 1, 0 })
                    {
                        Shoot(Quaternion.AngleAxis(degree, Vector3.up) * rotation);
                        if (degree == 0) break;
                        var current = shot.GetPixels32();
                        float focal = height * .5f / Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
                        var transform = Quaternion.Inverse(camera.transform.rotation) * rotation;
                        for (int x = 32; x < width - 32; x += 3)
                        {
                            for (int y = 32; y < height - 32; y += 3)
                            {
                                int k = y * width + x;
                                var ray = transform * new Vector3(x + .5f - width * .5f, y + .5f - height * .5f, focal);
                                if (ray.z <= .001f) continue;
                                float sx = width * .5f - .5f + focal * ray.x / ray.z;
                                float sy = height * .5f - .5f + focal * ray.y / ray.z;
                                int ix = (int)sx, iy = (int)sy;
                                if (ix < 24 || ix >= width - 25 || iy < 24 || iy >= height - 25) continue;
                                int v0 = Luma(baseline[k]);
                                if (Math.Abs(v0 - Luma(baseline[k - 1])) + Math.Abs(v0 - Luma(baseline[k + 1])) +
                                    Math.Abs(v0 - Luma(baseline[k - width])) + Math.Abs(v0 - Luma(baseline[k + width])) > 15) continue;
                                int j = iy * width + ix;
                                float v1 = Mathf.Lerp(Mathf.Lerp(Luma(current[j]), Luma(current[j + 1]), sx - ix),
                                    Mathf.Lerp(Luma(current[j + width]), Luma(current[j + width + 1]), sx - ix), sy - iy);
                                samples++;
                                if (Mathf.Abs(v1 - v0) > 20) outliers++;
                            }
                        }
                    }

                    long high = 0, low = 0;
                    double sum = 0;
                    for (int k = 0; k < baseline.Length; k++)
                    {
                        int value = Luma(baseline[k]);
                        sum += value;
                        if (value >= 250) high++;
                        if (value <= 5) low++;
                    }
                    csv.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:F1},{3:F1},{4:F1},{5:F1}",
                        index, Names[index], sum / baseline.Length, 1000.0 * high / baseline.Length,
                        1000.0 * low / baseline.Length, 1e6 * outliers / Math.Max(1, samples)));
                    csv.Flush();
                }
                File.WriteAllBytes(Path.Combine(folder, "sheet.jpg"), sheet.EncodeToJPG(94));
            }
            finally
            {
                camera.targetTexture = null;
                QualitySettings.renderPipeline = previousPipeline;
                if (QualitySettings.antiAliasing != previousSamples) QualitySettings.antiAliasing = previousSamples;
                RenderTexture.ReleaseTemporary(rt);
                RenderTexture.ReleaseTemporary(small);
                Object.DestroyImmediate(camObject);
                Object.DestroyImmediate(shot);
                Object.DestroyImmediate(sheet);
            }
            Debug.Log($"LOBBY_REVIEW_OK|views={Names.Length}|folder={folder}");
        }

        private static int Luma(Color32 c) => (54 * c.r + 183 * c.g + 19 * c.b) >> 8;
    }
}
