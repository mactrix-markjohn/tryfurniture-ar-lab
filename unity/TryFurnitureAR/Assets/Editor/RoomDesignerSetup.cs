using System;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

namespace TryFurniture
{
    public static class RoomDesignerSetup
    {
        private const string ScenePath = "Assets/Scenes/RoomDesigner.unity";
        private const string SettingsFolder = "Assets/Settings";

        [MenuItem("TryFurniture/Open Room Designer")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath);
                return;
            }

            ConfigureRendering();
            ConfigureXR();
            EnsureFolder("Assets", "Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            EditorApplication.ExecuteMenuItem("GameObject/XR/AR Session");
            Selection.activeObject = null;
            EditorApplication.ExecuteMenuItem("GameObject/XR/XR Origin (Mobile AR)");
            var origin = UnityEngine.Object.FindAnyObjectByType<XROrigin>();
            if (!origin || !UnityEngine.Object.FindAnyObjectByType<ARSession>())
                throw new InvalidOperationException("The AR Foundation scene objects were unavailable.");

            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            origin.CameraYOffset = 0;
            origin.gameObject.AddComponent<ARPlaneManager>().requestedDetectionMode = PlaneDetectionMode.Horizontal;
            var designer = new GameObject("Room Designer").AddComponent<RoomDesigner>();
            designer.roomCamera = origin.Camera;
            designer.raycaster = origin.gameObject.AddComponent<ARRaycastManager>();
            designer.anchors = origin.gameObject.AddComponent<ARAnchorManager>();

            var light = new GameObject("Furniture Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.transform.rotation = Quaternion.Euler(45, -30, 0);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.65f, 0.65f, 0.65f);
            EditorSceneManager.SaveScene(scene, ScenePath);
            if (!EditorBuildSettings.scenes.Any(entry => entry.path == ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes
                    .Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureRendering()
        {
            EnsureFolder("Assets", "Settings");
            var rendererPath = $"{SettingsFolder}/MobileARRenderer.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (!renderer)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
                var background = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
                background.name = "AR Camera Background";
                AssetDatabase.AddObjectToAsset(background, renderer);
                renderer.rendererFeatures.Add(background);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(background, out _, out long id);
                var serialized = new SerializedObject(renderer);
                var featureMap = serialized.FindProperty("m_RendererFeatureMap");
                featureMap.arraySize = 1;
                featureMap.GetArrayElementAtIndex(0).longValue = id;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(renderer);
            }

            var pipelinePath = $"{SettingsFolder}/MobileARPipeline.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (!pipeline)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureXR()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey,
                    out XRGeneralSettingsPerBuildTarget settings))
            {
                settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(settings, "Assets/XR/XRGeneralSettings.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, settings, true);
            }
            EnableLoader(settings, BuildTargetGroup.iOS, "UnityEngine.XR.ARKit.ARKitLoader");
            EnableLoader(settings, BuildTargetGroup.Android, "UnityEngine.XR.ARCore.ARCoreLoader");
            EnableLoader(settings, BuildTargetGroup.Standalone, "UnityEngine.XR.Simulation.SimulationLoader");
            PlayerSettings.iOS.cameraUsageDescription = "Show your room so you can place furniture in augmented reality.";
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        private static void EnableLoader(XRGeneralSettingsPerBuildTarget settings, BuildTargetGroup target, string loader)
        {
            if (!settings.HasManagerSettingsForBuildTarget(target))
                settings.CreateDefaultManagerSettingsForBuildTarget(target);
            var manager = settings.ManagerSettingsForBuildTarget(target);
            if (!manager.activeLoaders.Any(item => item && item.GetType().FullName == loader) &&
                !XRPackageMetadataStore.AssignLoader(manager, loader, target))
                throw new InvalidOperationException($"Could not enable {loader} for {target}.");
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
