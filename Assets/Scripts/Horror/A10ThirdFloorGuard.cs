using System;
using System.Collections.Generic;
using UnityEngine;

// Appearance for the third-floor guard; its separate patrol controls movement.
[ExecuteAlways, DisallowMultipleComponent]
public class A10ThirdFloorGuard : MonoBehaviour
{
    public Transform model;
    public Transform glasses;
    public float standingHeight = 1.75f;

    void OnEnable() { RefreshAppearance(); }

    [ContextMenu("Refresh guard appearance")]
    public void RefreshAppearance()
    {
        if (!model || !glasses) return;
        var body = new List<Renderer>();
        Renderer head = null, visor = null;
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.transform.IsChildOf(glasses)) continue;
            string name = renderer.name;
            if (name.StartsWith("Den pin", StringComparison.OrdinalIgnoreCase) ||
                name.IndexOf("DenPin", StringComparison.OrdinalIgnoreCase) >= 0)
            { renderer.enabled = false; continue; }
            body.Add(renderer);
            if (name.StartsWith("Dau", StringComparison.OrdinalIgnoreCase) && name.Contains("mesh tao hinh")) head = renderer;
            if (name.Contains("luoi trai")) visor = renderer;
        }
        foreach (var light in model.GetComponentsInChildren<Light>(true)) light.enabled = false;
        if (body.Count == 0) return;
        if (head && visor)
        {
            Vector3 forward = Vector3.ProjectOnPlane(visor.bounds.center - head.bounds.center, Vector3.up);
            if (forward.sqrMagnitude > 0.0001f)
                model.Rotate(Vector3.up, Vector3.SignedAngle(forward, transform.forward, Vector3.up), Space.World);
        }
        Bounds bounds = body[0].bounds;
        foreach (var renderer in body) bounds.Encapsulate(renderer.bounds);
        if (bounds.size.y > 0.01f) model.localScale *= standingHeight / bounds.size.y;
        bounds = body[0].bounds;
        foreach (var renderer in body) bounds.Encapsulate(renderer.bounds);
        model.position += transform.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

        if (!head) return;
        Vector3 direction = transform.forward;
        if (visor)
        {
            var delta = Vector3.ProjectOnPlane(visor.bounds.center - head.bounds.center, Vector3.up);
            if (delta.sqrMagnitude > 0.0001f) direction = delta.normalized;
        }
        Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
        Bounds h = head.bounds;
        float width = 2 * Vector3.Dot(Abs(right), h.extents);
        float depth = Vector3.Dot(Abs(direction), h.extents);
        glasses.SetPositionAndRotation(h.center + Vector3.up * h.size.y * 0.12f + direction * (depth * 0.96f + 0.008f),
            Quaternion.LookRotation(direction));
        glasses.SetParent(head.transform, true);
        Fit("Left Lens", new Vector3(-width * 0.23f, 0, 0), new Vector3(width * 0.38f, h.size.y * 0.19f, 0.018f));
        Fit("Right Lens", new Vector3(width * 0.23f, 0, 0), new Vector3(width * 0.38f, h.size.y * 0.19f, 0.018f));
        Fit("Bridge", Vector3.zero, new Vector3(width * 0.12f, 0.012f, 0.018f));
        Fit("Left Temple", new Vector3(-width * 0.46f, 0.006f, -depth * 0.8f), new Vector3(0.012f, 0.012f, depth * 1.7f));
        Fit("Right Temple", new Vector3(width * 0.46f, 0.006f, -depth * 0.8f), new Vector3(0.012f, 0.012f, depth * 1.7f));
    }
    void Fit(string name, Vector3 position, Vector3 scale)
    {
        var part = glasses.Find(name);
        if (!part) return;
        part.localPosition = position;
        part.localRotation = Quaternion.identity;
        part.localScale = scale;
    }
    static Vector3 Abs(Vector3 value) => new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
}
