using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class EmberWebBuild
{
    [MenuItem("Ember Arena/Build Web Playtest")]
    public static void Build()
    {
        const string scenePath = "Assets/EmberArena.unity";
        if (!File.Exists(scenePath))
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            if (!EditorSceneManager.SaveScene(scene, scenePath))
                throw new InvalidOperationException("Could not save the playtest scene.");
        }

        string projectPath = Directory.GetParent(Application.dataPath).FullName;
        string output = Path.Combine(projectPath, "build", "WebGL");
        Directory.CreateDirectory(output);
        WebGLCompressionFormat previousCompression = PlayerSettings.WebGL.compressionFormat;
        try
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            var options = new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = output,
                target = BuildTarget.WebGL,
                options = BuildOptions.Development
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Web build failed: " + report.summary.result);
        }
        finally
        {
            PlayerSettings.WebGL.compressionFormat = previousCompression;
        }
    }
}
