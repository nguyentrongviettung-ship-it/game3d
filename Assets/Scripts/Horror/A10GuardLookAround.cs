using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class A10GuardLookAround
{
    readonly Transform pivot;
    readonly Quaternion rest;
    readonly Vector3 yawAxis;
    float yaw;

    A10GuardLookAround(Transform pivot)
    {
        this.pivot = pivot;
        rest = pivot.localRotation;
        yawAxis = pivot.InverseTransformDirection(Vector3.up);
    }

    public static A10GuardLookAround Create(Transform guard, Transform model)
    {
        if (!model) return null;
        Renderer head = null;
        var renderers = model.GetComponentsInChildren<Renderer>(true);
        foreach (var renderer in renderers)
            if (renderer.name.StartsWith("Dau", StringComparison.OrdinalIgnoreCase) && renderer.name.Contains("mesh tao hinh"))
            { head = renderer; break; }
        if (!head) return null;

        var parts = new HashSet<Transform>();
        Bounds h = head.bounds;
        foreach (var renderer in renderers)
        {
            Vector3 center = renderer.bounds.center;
            Vector3 horizontal = Vector3.ProjectOnPlane(center - h.center, Vector3.up);
            bool nearHead = center.y >= h.min.y - 0.025f &&
                horizontal.magnitude < Mathf.Max(h.size.x, h.size.z) * 0.85f;
            if (renderer == head || nearHead) parts.Add(renderer.transform);
        }
        // Reparent complete meshes, including their children (the black glasses follow the head).
        var roots = new List<Transform>();
        foreach (var part in parts)
        {
            bool nested = false;
            for (Transform parent = part.parent; parent && parent != model; parent = parent.parent)
                if (parts.Contains(parent)) { nested = true; break; }
            if (!nested) roots.Add(part);
        }
        var pivot = new GameObject("Search Head Pivot").transform;
        pivot.SetParent(model, false);
        pivot.SetPositionAndRotation(new Vector3(h.center.x, h.min.y + 0.02f, h.center.z), guard.rotation);
        foreach (var part in roots) part.SetParent(pivot, true);
        return new A10GuardLookAround(pivot);
    }

    public void Update(bool searching, float progress, float dt)
    {
        if (!pivot) return;
        // Center -> left -> right -> center over the existing investigation duration.
        float target = searching ? Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI * 2) * 48f : 0f;
        yaw = Mathf.MoveTowardsAngle(yaw, target, 110f * dt);
        pivot.localRotation = rest * Quaternion.AngleAxis(yaw, yawAxis);
    }
}
