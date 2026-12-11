using System.Collections;
using UnityEngine;

public class PowerSwitchAnimation : MonoBehaviour
{
    [Tooltip("Tự tìm nút đỏ trong model nếu chưa gán.")]
    public Transform button;
    public string buttonName = "Nút bấm đỏ";
    public Vector3 pressDirection = Vector3.up;
    [Min(0)] public float pressDistance = 0.004f;
    [Min(0.05f)] public float pressDuration = 0.18f;
    [Min(0)] public float holdDuration = 0.12f;
    [Min(0.05f)] public float settleDuration = 0.2f;
    [Range(0, 1)] public float latchedDepth = 0.4f;
    public AudioSource audioSource;
    public AudioClip clickSound;
    public bool IsOn { get; private set; }
    public bool IsPlaying { get; private set; }
    Vector3 restPosition;
    bool initialized;

    void Awake() { Initialize(); }

    bool Initialize()
    {
        if (initialized) return button != null;
        if (!button)
            foreach (var child in GetComponentsInChildren<Transform>(true))
                if (child.name.IndexOf(buttonName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                { button = child; break; }
        if (!button || button == transform) return false;
        restPosition = button.localPosition;
        initialized = true;
        return true;
    }

    public bool CanAnimate => Initialize();

    public IEnumerator PlayActivation()
    {
        if (!Initialize() || IsOn || IsPlaying) yield break;
        IsPlaying = true;
        Vector3 pressed = restPosition + pressDirection.normalized * pressDistance;
        try
        {
            yield return MoveButton(restPosition, pressed, pressDuration);
            if (audioSource && clickSound) audioSource.PlayOneShot(clickSound);
            yield return new WaitForSeconds(holdDuration);
            yield return MoveButton(pressed, Vector3.Lerp(restPosition, pressed, latchedDepth), settleDuration);
            IsOn = true;
        }
        finally { IsPlaying = false; }
    }

    IEnumerator MoveButton(Vector3 from, Vector3 to, float duration)
    {
        float elapsed = 0;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            button.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, elapsed / duration));
            Physics.SyncTransforms();
            yield return null;
        }
        button.localPosition = to;
        Physics.SyncTransforms();
    }

    public void CancelActivation()
    {
        if (!IsOn && initialized && button)
        {
            button.localPosition = restPosition;
            Physics.SyncTransforms();
        }
        IsPlaying = false;
    }
}
