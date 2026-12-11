using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class RoomSignCreator
{
    [MenuItem("Tools/Room Sign/Create 402 Sign")]
    public static void Create()
    {
        if (!TMP_Settings.defaultFontAsset)
        {
            EditorUtility.DisplayDialog("TextMeshPro", "Import TMP Essential Resources truoc: Window > TextMeshPro > Import TMP Essential Resources.", "OK");
            return;
        }
        GameObject source = null;
        foreach (string guid in AssetDatabase.FindAssets("RoomSign t:Model"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileName(path) == "RoomSign.fbx")
            { source = AssetDatabase.LoadAssetAtPath<GameObject>(path); break; }
        }
        if (!source) { Debug.LogError("Khong tim thay RoomSign.fbx. Copy ca thu muc RoomSign vao Assets."); return; }
        var root = new GameObject("Room Sign 402");
        Undo.RegisterCreatedObjectUndo(root, "Create room sign");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
        model.transform.SetParent(root.transform, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;
        Bounds bounds = GetBounds(model);
        // Resolve an alternate FBX axis conversion, if the thin axis is Y.
        if (bounds.size.y < bounds.size.z && bounds.size.y < bounds.size.x)
            model.transform.localRotation = Quaternion.Euler(90, 0, 0);
        bounds = GetBounds(model);
        model.transform.localScale *= 0.31f / bounds.size.x;
        bounds = GetBounds(model);
        model.transform.localPosition -= bounds.center;
        bounds = GetBounds(model);
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
        {
            bool isBoard = renderer.name.StartsWith("Board_Blue");
            renderer.sharedMaterial = GetMaterial(isBoard);
        }
        var textObject = new GameObject("Room Number", typeof(TextMeshPro));
        textObject.transform.SetParent(root.transform, false);
        textObject.transform.localPosition = new Vector3(0, 0, bounds.min.z - 0.002f);
        var text = textObject.GetComponent<TextMeshPro>();
        text.font = TMP_Settings.defaultFontAsset;
        text.color = new Color(0.95f, 0.96f, 0.94f);
        text.alignment = TextAlignmentOptions.Center;
        text.fontStyle = FontStyles.Bold;
        text.enableAutoSizing = true;
        text.fontSizeMin = 0.1f;
        text.fontSizeMax = 1.0f;
        text.rectTransform.sizeDelta = new Vector2(0.265f, 0.125f);
        text.overflowMode = TextOverflowModes.Overflow;
        text.text = "402";
        root.AddComponent<RoomNumberSign>().Configure(text);
        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.FrameSelected();
        Debug.Log("Bien da tao. Doi Room Number trong Inspector. Mat chu huong ve local -Z. Keo object vao Project de luu Prefab.");
    }
    private static Bounds GetBounds(GameObject model)
    {
        var renderers = model.GetComponentsInChildren<Renderer>();
        var result = renderers[0].bounds;
        foreach (var r in renderers) result.Encapsulate(r.bounds);
        return result;
    }
    private static Material GetMaterial(bool board)
    {
        const string folder = "Assets/RoomSignGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "RoomSignGenerated");
        string path = folder + (board ? "/Blue.mat" : "/Frame.mat");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        string pipeline = GraphicsSettings.currentRenderPipeline ? GraphicsSettings.currentRenderPipeline.GetType().Name : "";
        Shader shader = Shader.Find(pipeline.Contains("HDRender") ? "HDRP/Lit" : pipeline.Length > 0 ? "Universal Render Pipeline/Lit" : "Standard");
        if (!shader) shader = Shader.Find("Standard");
        material = new Material(shader);
        Color color = board ? new Color(0.28f, 0.39f, 0.46f) : new Color(0.82f, 0.84f, 0.82f);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
