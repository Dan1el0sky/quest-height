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
            PlayerSettings.colorSpace = ColorSpace.Linear; // Meta XR SDK with OpenXR requires Linear
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            SetIcon(android);
        }

        static void SetIcon(NamedBuildTarget target)
        {
            const string path = "Assets/Icons/AppIcon.png";
            AssetDatabase.ImportAsset(path);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) { Debug.LogWarning("[QuestHeight] Icon missing: " + path); return; }
            int na = PlayerSettings.GetIcons(target, UnityEditor.IconKind.Application).Length;
            if (na > 0)
            {
                var arr = new Texture2D[na];
                for (int i = 0; i < na; i++) arr[i] = tex;
                PlayerSettings.SetIcons(target, arr, UnityEditor.IconKind.Application);
            }
            foreach (var kind in new[] { UnityEditor.Android.AndroidPlatformIconKind.Legacy,
                                         UnityEditor.Android.AndroidPlatformIconKind.Round,
                                         UnityEditor.Android.AndroidPlatformIconKind.Adaptive })
            {
                var icons = PlayerSettings.GetPlatformIcons(target, kind);
                foreach (var icon in icons)
                {
                    int layers = icon.GetTextures().Length;
                    var t = new Texture2D[layers];
                    for (int i = 0; i < layers; i++) t[i] = tex;
                    icon.SetTextures(t);
                }
                PlayerSettings.SetPlatformIcons(target, kind, icons);
            }
            Debug.Log("[QuestHeight] App icon set");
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

            // OpenXR features. In batch mode the feature list starts empty, so refresh it first.
            UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(group);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            var wanted = new HashSet<string> {
                "MetaXRFeature", "OculusTouchControllerProfile",
                "MetaQuestTouchProControllerProfile", "MetaQuestTouchPlusControllerProfile" };
            int enabledCount = 0; bool meta = false;
            foreach (OpenXRFeature f in settings.GetFeatures<OpenXRFeature>())
            {
                string tn = f.GetType().Name;
                if (wanted.Contains(tn)) { f.enabled = true; EditorUtility.SetDirty(f); enabledCount++; if (tn == "MetaXRFeature") meta = true; }
                Debug.Log("[QuestHeight] OpenXR feature " + tn + " enabled=" + f.enabled);
            }
            if (!meta) throw new Exception("MetaXRFeature not found or not enabled; the app would hang on the loading screen");
            Debug.Log("[QuestHeight] OpenXR features enabled: " + enabledCount);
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
