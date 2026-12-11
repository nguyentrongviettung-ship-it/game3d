using System.Collections;
using UnityEngine;

public class DoorInteraction : MonoBehaviour, IInteractable
{
    [Header("Cài đặt cửa")]
    public float openAngle = 90f;
    [Tooltip("Tốc độ xoay (độ/giây)")]
    public float openSpeed = 120f;
    public bool isOpen = false;
    public bool interactionLocked;

    [Header("Âm thanh đóng/mở cửa")]
    public AudioClip doorSound;
    [Range(0f, 1f)] public float doorSoundVolume = 0.65f;
    [Min(0f)] public float doorHearingRadius = 8f;
    public static event System.Action<Vector3, float> NoiseEmitted;
    private AudioSource _doorAudio;
    private static AudioClip _defaultDoorSound;

    [Header("Nút gợi ý (World Space)")]
    [Tooltip("Object con của cửa, chứa Canvas World Space hiển thị chữ E")]
    public GameObject promptObject;

    private Quaternion _closedRotation;
    private Quaternion _openRotation;
    private Coroutine _currentCoroutine;
    private bool _initialized;
    private Collider[] _doorColliders;
    private CharacterController _player;

    [Tooltip("Xoay quanh phương thẳng đứng của thế giới, kể cả model Blender có trục khác Unity.")]
    public bool useWorldUpAxis = true;

    void Start()
    {
        Initialize();
    }

    private void Initialize()
    {
        if (_initialized) return;
        _initialized = true;
        // Dùng localRotation để cửa vẫn đúng nếu object cha bị xoay/di chuyển
        _closedRotation = transform.localRotation;
        Vector3 axis = useWorldUpAxis ? transform.InverseTransformDirection(Vector3.up).normalized : Vector3.up;
        _openRotation = _closedRotation * Quaternion.AngleAxis(openAngle, axis);
        _doorColliders = GetComponentsInChildren<Collider>(true);

        // Nếu bắt đầu ở trạng thái mở thì đặt cửa ở vị trí mở
        if (isOpen) transform.localRotation = _openRotation;
        Physics.SyncTransforms();

        SetPromptVisible(false);
    }

    // Được gọi từ PlayerInteraction khi nhìn vào / rời mắt khỏi cửa
    public void SetPromptVisible(bool visible)
    {
        // A mistaken Inspector reference must never disable the door or its parent.
        if (promptObject != null && !transform.IsChildOf(promptObject.transform))
            promptObject.SetActive(false); // The shared screen HUD now draws the interaction hint.
    }

    public void Interact() { if (!interactionLocked && isActiveAndEnabled) Toggle(); }

    // Đóng/mở cửa
    public void Toggle()
    {
        Initialize();
        if (_currentCoroutine != null) StopCoroutine(_currentCoroutine);
        _currentCoroutine = StartCoroutine(ToggleDoor());
    }

    private IEnumerator ToggleDoor()
    {
        isOpen = !isOpen;
        PlayDoorSound();
        Quaternion target = isOpen ? _openRotation : _closedRotation;

        while (Quaternion.Angle(transform.localRotation, target) > 0.01f)
        {
            Quaternion next = Quaternion.RotateTowards(
                transform.localRotation, target, Mathf.Max(1, openSpeed) * Mathf.Min(Time.deltaTime, 0.05f));
            if (!WouldHitPlayer(next))
            {
                transform.localRotation = next;
                Physics.SyncTransforms();
            }
            yield return null;
        }

        transform.localRotation = target;
        _currentCoroutine = null;
    }

    private void PlayDoorSound()
    {
        if (!doorSound)
        {
            if (!_defaultDoorSound)
                _defaultDoorSound = Resources.Load<AudioClip>("Audio/DoorOpenClose");
            if (!_defaultDoorSound) return;
        }

        if (!_doorAudio)
        {
            _doorAudio = gameObject.AddComponent<AudioSource>();
            _doorAudio.playOnAwake = false;
            _doorAudio.loop = false;
            _doorAudio.spatialBlend = 1f;
            _doorAudio.rolloffMode = AudioRolloffMode.Linear;
            _doorAudio.minDistance = 1f;
            _doorAudio.maxDistance = 12f;
            _doorAudio.dopplerLevel = 0f;
        }

        // Restart the sound when the player reverses the door; avoid overlapping clips.
        _doorAudio.Stop();
        _doorAudio.clip = doorSound ? doorSound : _defaultDoorSound;
        _doorAudio.volume = doorSoundVolume;
        _doorAudio.Play();
        if (doorSoundVolume > 0f && doorHearingRadius > 0f)
        {
            Vector3 soundPosition = transform.position;
            float bottom = float.PositiveInfinity;
            foreach (var col in _doorColliders)
                if (col && col.enabled && !col.isTrigger && col.gameObject.activeInHierarchy)
                    bottom = Mathf.Min(bottom, col.bounds.min.y);
            if (!float.IsPositiveInfinity(bottom)) soundPosition.y = bottom;
            NoiseEmitted?.Invoke(soundPosition, doorHearingRadius);
        }
    }

    private bool WouldHitPlayer(Quaternion nextRotation)
    {
        if (_player == null)
        {
            var movement = FindFirstObjectByType<PlayerMovement>();
            if (movement) _player = movement.GetComponent<CharacterController>();
        }
        if (_player == null || !_player.enabled) return false;
        Matrix4x4 parent = transform.parent ? transform.parent.localToWorldMatrix : Matrix4x4.identity;
        Matrix4x4 nextWorld = parent * Matrix4x4.TRS(transform.localPosition, nextRotation, transform.localScale);
        foreach (var col in _doorColliders)
        {
            if (!col || !col.enabled || col.isTrigger || !col.gameObject.activeInHierarchy) continue;
            Bounds localBounds;
            if (col is MeshCollider mesh && mesh.sharedMesh) localBounds = mesh.sharedMesh.bounds;
            else if (col is BoxCollider box) localBounds = new Bounds(box.center, box.size);
            else continue;
            Matrix4x4 toWorld = nextWorld * transform.worldToLocalMatrix * col.transform.localToWorldMatrix;
            Bounds nextBounds = new Bounds(toWorld.MultiplyPoint3x4(localBounds.center), Vector3.zero);
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 sign = new Vector3((corner & 1) == 0 ? -1 : 1,
                    (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                nextBounds.Encapsulate(toWorld.MultiplyPoint3x4(localBounds.center + Vector3.Scale(sign, localBounds.extents)));
            }
            if (nextBounds.Intersects(_player.bounds)) return true;
        }
        return false;
    }
}
