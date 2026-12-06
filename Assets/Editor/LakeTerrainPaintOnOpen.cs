using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class LakeTerrainPaintOnOpen
{
    private const string MissionScenePath = "Assets/Scenes/Stage6.unity";

    static LakeTerrainPaintOnOpen()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.delayCall += PaintLoadedScenes;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode) => PaintIfNeeded(scene);

    private static void PaintLoadedScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            PaintIfNeeded(SceneManager.GetSceneAt(i));
    }

    private static void PaintIfNeeded(Scene scene)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.isLoaded ||
            scene.path != MissionScenePath)
            return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (LakeTerrainSurface surface in root.GetComponentsInChildren<LakeTerrainSurface>())
            {
                TerrainData painted = surface.BakeGrass();
                if (painted == null)
                    continue;

                EditorUtility.SetDirty(painted);
                AssetDatabase.SaveAssetIfDirty(painted);
                SceneView.RepaintAll();
            }
        }
    }
}
