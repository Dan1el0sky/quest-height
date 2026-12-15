using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace QuestHeight.Editor
{
    // Run headless with:  Unity -batchmode -quit -projectPath <dir> -executeMethod QuestHeight.Editor.BuildScript.Build
    public static class BuildScript
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string OutputPath = "Builds/QuestHeight.apk";

        [MenuItem("Quest Height/Build APK")]
        public static void Build()
        {
            try
            {
                string skip = Environment.GetEnvironmentVariable("QH_SKIP") ?? "";
                CreateScene(skip.Contains("app"));
                ConfigurePlayer();
                if (!skip.Contains("xr")) ConfigureXR();
                if (!skip.Contains("meta")) ConfigureMeta();
                // IncludeShaders() removed: always-included shader entries break unity_builtin_extra write; Resources shader is included anyway
                AssetDatabase.SaveAssets();

                Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = OutputPath,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                Debug.Log("[QuestHeight] Build result: " + report.summary.result + ", size " + report.summary.totalSize);
                if (Application.isBatchMode)
                    EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogError("[QuestHeight] Build failed: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        static void CreateScene(bool empty)
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("QuestHeightApp");
            if (!empty) go.AddComponent<HeightApp>();
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "QuestHeight";
            PlayerSettings.productName = "Quest Height";
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "com.questheight.app");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        }

        static void ConfigureXR()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perBuild))
            {
                Directory.CreateDirectory("Assets/XR");
                perBuild = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perBuild, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perBuild, true);
            }

            var group = BuildTargetGroup.Android;
            if (!perBuild.HasSettingsForBuildTarget(group)) perBuild.CreateDefaultSettingsForBuildTarget(group);
            if (!perBuild.HasManagerSettingsForBuildTarget(group)) perBuild.CreateDefaultManagerSettingsForBuildTarget(group);

            var general = perBuild.SettingsForBuildTarget(group);
            general.InitManagerOnStart = true;
            var manager = perBuild.ManagerSettingsForBuildTarget(group);
            XRPackageMetadataStore.AssignLoader(manager, "UnityEngine.XR.OpenXR.OpenXRLoader", group);
            EditorUtility.SetDirty(perBuild);

            // OpenXR features: Meta's feature plus the Touch controller profiles.
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            foreach (OpenXRFeature f in settings.GetFeatures<OpenXRFeature>())
            {
                string n = f.name ?? "";
                bool want = n.Contains("MetaXRFeature") || n.Contains("Meta XR Feature")
                    || n.Contains("OculusTouchControllerProfile") || n.Contains("MetaQuestTouchPlusControllerProfile")
                    || n.Contains("MetaQuestTouchProControllerProfile");
                if (want) { f.enabled = true; EditorUtility.SetDirty(f); }
                Debug.Log("[QuestHeight] OpenXR feature " + n + " enabled=" + f.enabled);
            }
            EditorUtility.SetDirty(settings);
        }

        static void ConfigureMeta()
        {
            var cfg = OVRProjectConfig.CachedProjectConfig;
            cfg.targetDeviceTypes = new List<OVRProjectConfig.DeviceType>
            {
                OVRProjectConfig.DeviceType.Quest3, OVRProjectConfig.DeviceType.Quest3S
            };
            cfg.handTrackingSupport = OVRProjectConfig.HandTrackingSupport.ControllersOnly;
            cfg.insightPassthroughSupport = OVRProjectConfig.FeatureSupport.Required;
            OVRProjectConfig.CommitProjectConfig(cfg);
        }

        static void IncludeShaders()
        {
            var gs = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(gs);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            foreach (string name in new[] { "QuestHeight/VertexColor" })
            {
                Shader sh = Shader.Find(name);
                if (sh == null) { Debug.LogWarning("[QuestHeight] Shader not found: " + name); continue; }
                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == sh) present = true;
                if (present) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = sh;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
