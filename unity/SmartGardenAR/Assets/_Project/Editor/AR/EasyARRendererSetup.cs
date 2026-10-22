using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SmartGarden.Editor
{
    public sealed class EasyARMarkerTextureImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/_Project/Resources/Markers/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.isReadable = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = false;
        }
    }

    public static class EasyARRendererSetup
    {
        const string RendererPath = "Assets/_Project/Settings/GardenRenderer.asset";

        [MenuItem("SmartGarden/Phase 09/Configure EasyAR Background")]
        public static void EnsureFeature()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (!renderer)
            {
                Debug.LogError("URP renderer asset was not found: " + RendererPath);
                return;
            }
            const string featureTypeName = "easyar.EasyARCameraImageRendererFeature";
            var featureType = TypeCache.GetTypesDerivedFrom<ScriptableRendererFeature>()
                .Where(type => type.FullName == featureTypeName)
                .FirstOrDefault(type => type != null);
            if (featureType == null || !typeof(ScriptableRendererFeature).IsAssignableFrom(featureType))
            {
                Debug.LogError("EasyAR camera renderer feature type was not found in the resolved package.");
                return;
            }
            if (renderer.rendererFeatures.Any(feature => feature && feature.GetType() == featureType))
            {
                Debug.Log("EasyAR camera background feature is already configured.");
                return;
            }
            var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(featureType);
            feature.name = "EasyAR Camera Background";
            renderer.rendererFeatures.Add(feature);
            AssetDatabase.AddObjectToAsset(feature, renderer);
            EditorUtility.SetDirty(renderer);
            AssetDatabase.SaveAssets();
            Debug.Log("Configured EasyAR camera background feature in GardenRenderer.");
        }
    }
}
