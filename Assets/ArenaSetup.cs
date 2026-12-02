#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ArenaSetup
{
    [MenuItem("Ember Arena/Open Prototype")]
    public static void Open()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        const string scenePath = "Assets/EmberArena.unity";
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            if (!EditorSceneManager.SaveScene(scene, scenePath))
                return;
        }
        else
        {
            EditorSceneManager.OpenScene(scenePath);
        }

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
    }
}
#endif
