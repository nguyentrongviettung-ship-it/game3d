using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class A10QuestSetup
{
    const string PrefabPath = "Assets/Prefabs/A10QuestRoute.prefab";

    [MenuItem("Tools/A10/Create Gem Quest Route")]
    public static void CreateInScene()
    {
        if (UnityEngine.Object.FindFirstObjectByType<A10QuestManager>())
        {
            Debug.LogWarning("This scene already has an A10 quest route.");
            return;
        }
        var anchor = Selection.activeTransform;
        var root = Build();
        if (anchor) root.transform.position = anchor.position;
        var manager = root.GetComponent<A10QuestManager>();
        manager.atmosphere = UnityEngine.Object.FindFirstObjectByType<HorrorAtmosphere>();
        Undo.RegisterCreatedObjectUndo(root, "Create Gem quest route");
        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("Gem quest route created. Move stations onto accessible desks and corridor positions before Play.");
    }

    // Also callable with Unity -batchmode -executeMethod A10QuestSetup.BuildPrefab.
    [MenuItem("Tools/A10/Build Gem Quest Prefab")]
    public static void BuildPrefab()
    {
        var root = Build();
        try
        {
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("A10_QUEST_PREFAB_READY " + PrefabPath);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static GameObject Build()
    {
        var root = new GameObject("A10 Quest Route - Gem Models");
        try
        {
            var manager = root.AddComponent<A10QuestManager>();
            Item(root, manager, "01 Ghi chú", "Gem/ghi_chu.blend", A10QuestInteractable.Kind.Note, new Vector3(0, 1.05f, 0), 0.35f);
            Item(root, manager, "02 Chìa khóa", "Gem/chia_khoa.blend", A10QuestInteractable.Kind.Key, new Vector3(3, 1.05f, 0), 0.2f);
            Item(root, manager, "03 Ổ khóa tủ", "Gem/OKhoa.blend", A10QuestInteractable.Kind.Lock, new Vector3(6, 1.1f, 0), 0.25f);
            var fuse = Item(root, manager, "04 Cầu chì", "Gem/CauChi.blend", A10QuestInteractable.Kind.Fuse, new Vector3(6, 1.1f, -0.5f), 0.25f);
            manager.fuseObject = fuse;
            fuse.SetActive(true);
            Item(root, manager, "05 Lắp cầu chì và bật điện", "Gem/cong_tac_do.blend", A10QuestInteractable.Kind.Switch, new Vector3(9, 1.2f, 0), 0.4f);
            Item(root, manager, "06 Bàn phím nhập mã", "Gem/BanPhim_NhapMa.blend", A10QuestInteractable.Kind.Keypad, new Vector3(9, 1.2f, 3), 0.4f);
            var card = Item(root, manager, "07 Thẻ xe", "Gem/the_xe.blend", A10QuestInteractable.Kind.Card, new Vector3(6, 1.05f, 3), 0.25f);
            manager.cardObject = card;
            card.SetActive(false);
            Item(root, manager, "08 Lối thoát EXIT", "BienBao/bien_exit.blend", A10QuestInteractable.Kind.Exit, new Vector3(0, 1.6f, 3), 0.8f);
            return root;
        }
        catch { UnityEngine.Object.DestroyImmediate(root); throw; }
    }

    static GameObject Item(GameObject root, A10QuestManager manager, string name, string path,
        A10QuestInteractable.Kind kind, Vector3 position, float size)
    {
        var item = Model(root.transform, name, path, position, size);
        A10QuestColliderUpgrade.AddMeshColliders(item, false);
        var interaction = item.AddComponent<A10QuestInteractable>();
        interaction.manager = manager;
        interaction.kind = kind;
        if (kind == A10QuestInteractable.Kind.Switch) item.AddComponent<PowerSwitchAnimation>();
        return item;
    }

    static GameObject Model(Transform parent, string name, string path, Vector3 position, float longestSide)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Model/" + path);
        if (!asset) throw new InvalidOperationException("Model not imported: Assets/Model/" + path);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        model.name = name;
        model.transform.SetParent(parent, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) throw new InvalidOperationException("Model has no renderers: " + path);
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        float extent = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        float scale = extent > 0.0001f ? longestSide / extent : 1;
        var center = bounds.center - model.transform.position;
        model.transform.localScale *= scale;
        model.transform.localPosition = position - center * scale;
        return model;
    }
}

