
using UnityEditor;
using UnityEngine;
using static Readme;

public static class BuildingColliderTool
{
    [MenuItem("Tools/Add Colliders To Building")]
    public static void AddColliders()
    {
        int count = 0;

        foreach (GameObject root in Selection.gameObjects)
        {
            MeshFilter[] meshes =
                root.GetComponentsInChildren<MeshFilter>(true);

            foreach (MeshFilter filter in meshes)
            {
                if (filter.sharedMesh == null) continue;

                GameObject obj = filter.gameObject;

                if (obj.GetComponent<Collider>() != null)
                    continue;

                MeshCollider col =
                    Undo.AddComponent<MeshCollider>(obj);

                col.sharedMesh = filter.sharedMesh;
                col.convex = false;
                col.isTrigger = false;

                count++;
            }
        }

        Debug.Log("Da them " + count + " Mesh Colliders!");
    }
}