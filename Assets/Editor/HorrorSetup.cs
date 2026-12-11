using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HorrorSetup
{
    [MenuItem("Tools/A10/Create Horror Atmosphere")]
    static void Create()
    {
        if (Object.FindFirstObjectByType<HorrorAtmosphere>())
        {
            Debug.Log("A10 atmosphere already exists in this scene.");
            return;
        }
        var root = new GameObject("A10 Horror Atmosphere");
        Undo.RegisterCreatedObjectUndo(root, "Create A10 atmosphere");
        var director = root.AddComponent<HorrorAtmosphere>();
        director.ambience = Source(root.transform, "Building ambience", false);
        director.tension = Source(root.transform, "Tension layer", false);
        director.eventSource = Source(root.transform, "Distant event - move to corridor end", true);
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("Assign corridor lights in route order and audio clips. Keep emergency and clue lights outside corridorLights.");
    }

    static AudioSource Source(Transform parent, string name, bool spatial)
    {
        var child = new GameObject(name);
        child.transform.SetParent(parent, false);
        var source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = spatial ? 1 : 0;
        source.minDistance = 2;
        source.maxDistance = 22;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.dopplerLevel = 0;
        return source;
    }
}
