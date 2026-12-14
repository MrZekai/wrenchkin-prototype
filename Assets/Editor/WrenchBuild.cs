using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Wrenchkin;

public static class WrenchBuild
{
    const string ScenePath="Assets/Hurda/Hurda.unity";

    [MenuItem("Wrenchkin/Prepare")]
    public static void Prepare()
    {
        if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            throw new BuildFailedException("Preparation cancelled");
        var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/RelayPipeline.asset");
        if(!pipeline) {
            var renderer=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/RelayRenderer.asset");
            if(!renderer) {
                renderer=ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer,"Assets/RelayRenderer.asset");
            }
            pipeline=ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
            var so=new SerializedObject(pipeline);
            var list=so.FindProperty("m_RendererDataList");
            if(list==null) throw new BuildFailedException("Check URP renderer list");
            list.arraySize=1;
            list.GetArrayElementAtIndex(0).objectReferenceValue=renderer;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(pipeline,"Assets/RelayPipeline.asset");
        }
        GraphicsSettings.defaultRenderPipeline=pipeline;
        int previous=QualitySettings.GetQualityLevel();
        for(int i=0;i<QualitySettings.names.Length;i++) {
            QualitySettings.SetQualityLevel(i,false);
            QualitySettings.renderPipeline=pipeline;
        }
        QualitySettings.SetQualityLevel(previous,false);
        PlayerSettings.productName="Hurda Tepesi";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.bangiapps.wrenchkin.fener");
        PlayerSettings.allowedAutorotateToLandscapeLeft=true;
        PlayerSettings.allowedAutorotateToLandscapeRight=true;
        PlayerSettings.allowedAutorotateToPortrait=false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;
        PlayerSettings.defaultInterfaceOrientation=UIOrientation.AutoRotation;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
        var scene=EditorSceneManager.OpenScene(ScenePath);
        var root=Object.FindFirstObjectByType<Hurda.HurdaBootstrap>();
        if(!root) throw new BuildFailedException("HurdaBootstrap missing from scene");
        root.unlit=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Hurda/Shaders/UnlitVertexColor.shader");
        EditorUtility.SetDirty(root);
        if(!root.unlit || !EditorSceneManager.SaveScene(scene,ScenePath))
            throw new BuildFailedException("Check Hurda shader and scene path");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Wrenchkin/Build Android")]
    public static void Android()
    {
        if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
            throw new BuildFailedException("Switch to Android first");
        Prepare();
        Directory.CreateDirectory("Builds");
        EditorUserBuildSettings.buildAppBundle=false;
        var report=BuildPipeline.BuildPlayer(new[]{ScenePath},"Builds/Wrenchkin.apk",BuildTarget.Android,BuildOptions.Development);
        if(report.summary.result!=BuildResult.Succeeded) throw new BuildFailedException(report.summary.result.ToString());
    }
}
