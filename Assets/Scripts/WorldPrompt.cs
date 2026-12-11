using UnityEngine;

// Gắn vào Canvas (World Space) để chữ "E" luôn quay về phía người chơi
public class WorldPrompt : MonoBehaviour
{
    private Camera _cam;

    void LateUpdate()
    {
        if (_cam == null) _cam = Camera.main;
        if (_cam == null) return;
        Vector3 dir = transform.position - _cam.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(dir);
    }
}
