using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Upgrade legacy generated routes once. Keep every existing transform and decoration in place.
[InitializeOnLoad]
public static class A10QuestColliderUpgrade
{
    static A10QuestColliderUpgrade() { EditorApplication.delayCall += UpgradeExisting; }

    [MenuItem("Tools/A10/Move Quest Colliders Onto Models")]
    public static void UpgradeExisting()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        const string path = "Assets/Prefabs/A10QuestRoute.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path))
        {
            var prefab = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (UpgradeRoot(prefab, false) > 0) PrefabUtility.SaveAsPrefabAsset(prefab, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }
        foreach (var manager in Object.FindObjectsByType<A10QuestManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!manager.gameObject.scene.IsValid() || EditorUtility.IsPersistent(manager)) continue;
            if (UpgradeRoot(manager.gameObject, true) > 0)
                EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        }
    }

    static int UpgradeRoot(GameObject root, bool undo)
    {
        int count = 0;
        foreach (var old in root.GetComponentsInChildren<A10QuestInteractable>(true))
        {
            var model = old.transform.Find("Model");
            if (!model || model.GetComponent<A10QuestInteractable>() ||
                model.GetComponentsInChildren<MeshFilter>(true).Length == 0) continue;
            if (undo) Undo.RecordObject(model.gameObject, "Move quest interaction onto model");
            model.name = old.name;
            var interaction = undo ? Undo.AddComponent<A10QuestInteractable>(model.gameObject)
                : model.gameObject.AddComponent<A10QuestInteractable>();
            interaction.manager = old.manager;
            interaction.kind = old.kind;
            AddMeshColliders(model.gameObject, undo);
            if (old.manager)
            {
                if (undo) Undo.RecordObject(old.manager, "Update quest item references");
                if (old.manager.fuseObject == old.gameObject) old.manager.fuseObject = model.gameObject;
                if (old.manager.cardObject == old.gameObject) old.manager.cardObject = model.gameObject;
            }
            // Preserve inactive quest items while making the model independently movable.
            bool active = old.gameObject.activeSelf && model.gameObject.activeSelf;
            if (undo) Undo.SetTransformParent(model, old.transform.parent, "Detach quest model");
            else model.SetParent(old.transform.parent, true);
            model.gameObject.SetActive(active);
            foreach (var collider in old.GetComponents<Collider>())
                if (undo) Undo.DestroyObjectImmediate(collider); else Object.DestroyImmediate(collider);
            if (undo) Undo.DestroyObjectImmediate(old); else Object.DestroyImmediate(old);
            // Leave empty holders/decorations intact so user-authored layout is preserved.
            count++;
        }
        return count;
    }

    public static void AddMeshColliders(GameObject model, bool undo)
    {
        foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!filter.sharedMesh || filter.GetComponent<Collider>()) continue;
            var collider = undo ? Undo.AddComponent<BoxCollider>(filter.gameObject)
                : filter.gameObject.AddComponent<BoxCollider>();
            var bounds = filter.sharedMesh.bounds;
            collider.center = bounds.center;
            Vector3 scale = filter.transform.lossyScale;
            collider.size = new Vector3(
                Mathf.Max(bounds.size.x, 0.01f / Mathf.Max(Mathf.Abs(scale.x), 0.0001f)),
                Mathf.Max(bounds.size.y, 0.01f / Mathf.Max(Mathf.Abs(scale.y), 0.0001f)),
                Mathf.Max(bounds.size.z, 0.01f / Mathf.Max(Mathf.Abs(scale.z), 0.0001f)));
        }
    }
}
