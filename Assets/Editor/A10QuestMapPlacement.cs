using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class A10QuestMapPlacement
{
    public static void Inspect()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity");
        var text = new StringBuilder();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string name = t.name.ToLowerInvariant();
            if (!(name.Contains("ban_giao") || name.Contains("tu_sat") || name.Contains("cau_thang") ||
                name.Contains("phong") || name.Contains("player") || name.Contains("tang0") ||
                name.Contains("exit") || t.GetComponent<DoorInteraction>())) continue;
            var renderers = t.GetComponentsInChildren<Renderer>(true);
            Bounds b = new Bounds(t.position, Vector3.zero);
            if (renderers.Length > 0) { b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds); }
            text.AppendLine(t.name + " | parent=" + (t.parent ? t.parent.name : "ROOT") +
                " | pos=" + t.position.ToString("F3") + " | bounds=" + b.center.ToString("F3") + " size=" + b.size.ToString("F3"));
        }
        File.WriteAllText("Temp/QuestMapInspection.txt", text.ToString());
        Debug.Log("QUEST_MAP_INSPECTED");
    }
}
