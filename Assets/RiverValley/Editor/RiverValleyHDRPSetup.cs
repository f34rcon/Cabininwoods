using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace RiverValley.EditorTools
{
    /// <summary>One-time project switch to HDRP (Vulkan on Linux) with the features the River Valley scene uses.</summary>
    public static class RiverValleyHDRPSetup
    {
        public const string AssetPath = "Assets/RiverValley/Settings/HDRP_RiverValley.asset";

        [MenuItem("Tools/River Valley/Setup HDRP")]
        public static void Setup()
        {
            if (!AssetDatabase.IsValidFolder("Assets/RiverValley/Settings")) AssetDatabase.CreateFolder("Assets/RiverValley", "Settings");
            var asset = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<HDRenderPipelineAsset>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }
            var s = asset.currentPlatformRenderPipelineSettings;
            s.supportWater = true;
            s.supportVolumetrics = true;
            s.supportVolumetricClouds = true;
            s.supportSSR = true;
            s.supportSSAO = true;
            s.supportRayTracing = false;
            s.supportSSGI = true;
            // basic, low-quality CPU water simulation so scripts (kayak buoyancy) can query wave height + current
            s.waterScriptInteractionsMode = WaterScriptInteractionsMode.CPUSimulation;
            s.waterFullCPUSimulation = false;
            var shadowParams = s.hdShadowInitParams;
            shadowParams.maxDirectionalShadowMapResolution = 4096;
            shadowParams.shadowResolutionDirectional = new IntScalableSetting(new[] { 1024, 2048, 4096, 4096 }, ScalableSettingSchemaId.With4Levels);
            s.hdShadowInitParams = shadowParams;
            asset.currentPlatformRenderPipelineSettings = s;
            EditorUtility.SetDirty(asset);

            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, false);
            QualitySettings.shadowDistance = 600f;

            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.Vulkan });
            AssetDatabase.SaveAssets();
            Debug.Log($"[RiverValley] HDRP asset active: {GraphicsSettings.defaultRenderPipeline?.name}; Linux APIs: {string.Join(",", PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneLinux64))}; quality: {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
        }

        /// <summary>Logs the hierarchy, meshes and materials of the downloaded Poly Haven models.</summary>
        public static void InspectModels()
        {
            var sb = new StringBuilder();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/RiverValley/External" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                sb.AppendLine($"MODEL {path}");
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    var b = mf.sharedMesh.bounds;
                    var mr = mf.GetComponent<MeshRenderer>();
                    sb.AppendLine($"  {mf.name}: tris {mf.sharedMesh.triangles.Length / 3} size {b.size} center {b.center} scale {mf.transform.lossyScale} mats [{string.Join(",", System.Array.ConvertAll(mr.sharedMaterials, m => m ? m.name : "null"))}]");
                }
            }
            Debug.Log("[RiverValley] " + sb);
        }
    }
}
