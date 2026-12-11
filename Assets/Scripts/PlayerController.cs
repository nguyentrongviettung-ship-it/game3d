using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [Header("Cài đặt tương tác")]
    public Camera playerCamera;
    public float interactDistance = 3f;
    public KeyCode interactKey = KeyCode.E;
    public KeyCode closeKey = KeyCode.Escape;
    public LayerMask interactLayers = ~0; // mặc định: tất cả layer

    [Header("Tâm ngắm và thông báo cửa")]
    public bool showCrosshair = true;
    [Range(2f, 12f)] public float crosshairSize = 5f;
    public Color crosshairColor = Color.white;
    public Color interactableColor = new Color(0.8f, 0.2f, 0.2f);

    private IInteractable _current;
    private DoorInteraction _nearbyDoor;
    private readonly Collider[] _nearbyColliders = new Collider[64];
    private readonly RaycastHit[] _viewHits = new RaycastHit[32];
    private A10PlayerAvatar _avatar;
    private Vector3 _interactionPoint;
    private float _nextDoorScan;
    private Texture2D _dot;

    void Start()
    {
        if (!GetComponent<PlayerInventory>()) gameObject.AddComponent<PlayerInventory>();
        if (playerCamera == null) playerCamera = Camera.main;
        _avatar = GetComponentInChildren<A10PlayerAvatar>();
    }

    void LateUpdate()
    {
        if (PlayerInventory.InputBlocked || A10QuestManager.ModalOpen || Time.timeScale == 0)
        {
            ClearTarget();
            return;
        }
        // Đang đọc giấy: nhấn E hoặc Esc để đóng
        if (NoteUI.IsOpen)
        {
            ClearTarget();
            if (Input.GetKeyDown(interactKey) || Input.GetKeyDown(closeKey))
            {
                NoteUI.Instance.Hide();
            }
            return;
        }

        Detect();
        if (Time.time >= _nextDoorScan)
        {
            FindNearbyDoor();
            _nextDoorScan = Time.time + 0.15f;
        }

        if (_current != null && Input.GetKeyDown(interactKey) && (!_avatar || !_avatar.IsInteracting))
        {
            if (_avatar) _avatar.PlayInteraction(_interactionPoint);
            _current.Interact();
        }
    }

    private void Detect()
    {
        IInteractable found = null;
        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null) { ClearTarget(); return; }

        // Bắn tia từ giữa màn hình theo hướng nhìn của camera
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        bool thirdPerson = _avatar && _avatar.isActiveAndEnabled;
        Vector3 eye = thirdPerson ? _avatar.EyePosition : playerCamera.transform.position;
        float rayLength = thirdPerson ? interactDistance + Vector3.Distance(ray.origin, eye) : interactDistance;
        if (RaycastBothSides(ray, out RaycastHit hit, rayLength) &&
            (!thirdPerson || IsWithinReach(hit, eye)) &&
            (interactLayers.value & (1 << hit.collider.gameObject.layer)) != 0)
        {
            // Script có thể nằm ở object cha, collider ở mesh con
            found = hit.collider.GetComponentInParent<IInteractable>();
            if (found is Behaviour behaviour && !behaviour.isActiveAndEnabled) found = null;
            if (found is CabinetInteraction cabinet && !cabinet.CanInteract) found = null;
            if (found is DoorInteraction lockedDoor && lockedDoor.interactionLocked) found = null;
            if (found != null) _interactionPoint = hit.point;
        }

        // Chỉ cập nhật khi vật đang nhìn thay đổi
        if (found != _current)
        {
            if (_current is Object previous && previous != null) _current.SetPromptVisible(false);
            _current = found;
            _current?.SetPromptVisible(true);
        }
    }

    private static DoorInteraction GetDoor(IInteractable target)
    {
        if (target is DoorInteraction door) return door.interactionLocked ? null : door;
        if (target is CabinetInteraction cabinet && cabinet.CanInteract) return cabinet.door;
        return null;
    }

    private static DoorInteraction GetDoor(Collider collider)
    {
        var door = collider.GetComponentInParent<DoorInteraction>();
        if (door && door.isActiveAndEnabled && !door.interactionLocked) return door;
        var cabinet = collider.GetComponentInParent<CabinetInteraction>();
        return cabinet && cabinet.CanInteract ? cabinet.door : null;
    }

    private bool IsWithinReach(RaycastHit target, Vector3 eye)
    {
        Vector3 offset = target.point - eye;
        float distance = offset.magnitude;
        if (distance > interactDistance) return false;
        if (distance < 0.001f) return true;

        return !RaycastBothSides(new Ray(eye, offset / distance), out var obstruction, distance)
            || obstruction.collider == target.collider;
    }

    private bool RaycastBothSides(Ray ray, out RaycastHit hit, float distance)
    {
        // Imported door panels can have triangles facing only one side.
        bool previous = Physics.queriesHitBackfaces;
        try
        {
            Physics.queriesHitBackfaces = true;
            int count = Physics.RaycastNonAlloc(ray, _viewHits, distance, ~0, QueryTriggerInteraction.Ignore);
            hit = default;
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = _viewHits[i];
                if (candidate.transform.IsChildOf(transform) || candidate.distance >= closest) continue;

                closest = candidate.distance;
                hit = candidate;
            }
            return hit.collider != null;
        }
        finally { Physics.queriesHitBackfaces = previous; }
    }

    private void FindNearbyDoor()
    {
        _nearbyDoor = null;
        if (playerCamera == null) return;
        Vector3 origin = _avatar && _avatar.isActiveAndEnabled ? _avatar.EyePosition : playerCamera.transform.position;
        float bestDistance = interactDistance;
        int count = Physics.OverlapSphereNonAlloc(origin, interactDistance, _nearbyColliders,
            interactLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider candidate = _nearbyColliders[i];
            var door = GetDoor(candidate);
            if (door == null || !door.isActiveAndEnabled) continue;
            Vector3 point = candidate is MeshCollider mesh && !mesh.convex
                ? candidate.bounds.ClosestPoint(origin)
                : candidate.ClosestPoint(origin);
            float distance = Vector3.Distance(origin, point);
            if (distance > bestDistance) continue;
            Vector3 direction = point - origin;
            // All physical layers block the hint, even layers excluded from interaction.
            if (direction.sqrMagnitude > 0.0001f &&
                RaycastBothSides(new Ray(origin, direction.normalized), out RaycastHit obstruction,
                    distance + 0.03f) &&
                GetDoor(obstruction.collider) != door) continue;
            _nearbyDoor = door;
            bestDistance = distance;
        }
    }

    private void OnGUI()
    {
        if (playerCamera == null || !playerCamera.isActiveAndEnabled ||
            PlayerInventory.InputBlocked || NoteUI.IsOpen || A10QuestManager.ModalOpen || Time.timeScale == 0) return;
        Rect viewport = playerCamera.pixelRect;
        float centerX = viewport.center.x;
        float centerY = Screen.height - viewport.center.y;
        var aimedDoor = GetDoor(_current);
        bool aimingAtDoor = aimedDoor != null && aimedDoor.isActiveAndEnabled;
        if (showCrosshair)
        {
            if (_dot == null)
            {
                _dot = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                _dot.hideFlags = HideFlags.HideAndDontSave;
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                        _dot.SetPixel(x, y, new Color(1, 1, 1,
                            Mathf.Clamp01(8f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8, 8)))));
                _dot.Apply();
            }
            Color previousColor = GUI.color;
            GUI.color = aimingAtDoor ? interactableColor : crosshairColor;
            GUI.DrawTexture(new Rect(centerX - crosshairSize / 2, centerY - crosshairSize / 2,
                crosshairSize, crosshairSize), _dot);
            GUI.color = previousColor;
        }
        var hintDoor = aimingAtDoor ? aimedDoor : _nearbyDoor;
        if (hintDoor == null || !hintDoor.isActiveAndEnabled) return;
        string text = aimingAtDoor
            ? (hintDoor.isOpen ? "Đóng cửa" : "Mở cửa")
            : "Có cửa ở gần · Nhìn vào cửa để tương tác";
        if (aimingAtDoor || _current == null)
            HorrorUI.Hint(aimingAtDoor ? interactKey.ToString() : "", text, centerX, viewport.yMax * 0.76f);
    }

    private void ClearTarget()
    {
        if (_current is Object target && target != null) _current.SetPromptVisible(false);
        _current = null;
        _nearbyDoor = null;
        _nextDoorScan = 0;
    }

    void OnDisable()
    {
        ClearTarget();
    }

    void OnDestroy()
    {
        if (_dot != null) Destroy(_dot);
    }
}
