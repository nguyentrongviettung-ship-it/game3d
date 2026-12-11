using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Di chuyển")]
    public float walkSpeed = 4f;
    public float sprintSpeed = 7f;
    public KeyCode sprintKey = KeyCode.LeftShift;

    [Header("Đi rón rén")]
    [Min(0f)] public float sneakSpeed = 3f;
    public bool IsSneaking { get; private set; }

    [Header("Thể lực")]
    [Min(1f)] public float maxStamina = 100f;
    [Min(0.1f)] public float sprintDuration = 6f;
    [Min(0.1f)] public float staminaRecoveryDuration = 6f;
    [Min(0f)] public float staminaRecoveryDelay = 0.4f;
    [Range(0.05f, 1f)] public float exhaustedRecoveryThreshold = 0.25f;
    public bool showStamina = true;
    public float CurrentStamina { get; private set; }
    public bool IsExhausted { get; private set; }
    public bool IsSprinting { get; private set; }
    float timeSinceSprint;

    [Header("Nhảy & trọng lực")]
    public float jumpHeight = 1.2f;
    public float gravity = -20f;
    public KeyCode jumpKey = KeyCode.Space;

    [Header("Xoay camera")]
    public Transform cameraTransform;
    public float mouseSensitivity = 2f;
    public float maxLookAngle = 85f;

    [Header("An toàn va chạm")]
    [Min(0.05f)] public float maxMoveStep = 0.15f;
    [Min(1f)] public float terminalFallSpeed = 25f;
    [Min(2f)] public float recoverAfterFalling = 5f;
    public bool recoverFromFalls = true;

    private CharacterController _controller;
    private float _verticalVelocity;
    private float _cameraPitch;
    private Vector3 spawnPosition;
    private Quaternion spawnRotation;
    private Vector3 _lastGroundedPosition;
    private bool _hasGroundedPosition;
    private float _groundedTime;
    private readonly RaycastHit[] _groundHits = new RaycastHit[16];

    void Start()
    {
        _controller = GetComponent<CharacterController>();
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
        CurrentStamina = Mathf.Max(1, maxStamina);

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        LockCursor(true);
    }

    void Update()
    {
        IsSprinting = false;
        IsSneaking = false;
        if (!_controller.enabled) return;
        // Đang đọc giấy thì không di chuyển/xoay camera
        if (PlayerInventory.InputBlocked || NoteUI.IsOpen || A10QuestManager.ModalOpen || Time.timeScale == 0) return;

        // Nhấn Esc để thả chuột, click chuột trái để khoá lại
        if (Input.GetKeyDown(KeyCode.Escape)) LockCursor(false);
        if (Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
            LockCursor(true);

        if (Cursor.lockState == CursorLockMode.Locked)
            HandleLook();

        HandleMovement();
    }

    private void HandleLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        // Xoay thân người theo trục ngang
        transform.Rotate(Vector3.up * mouseX);

        // Xoay camera lên/xuống (giới hạn góc để không lộn ngược)
        _cameraPitch = Mathf.Clamp(_cameraPitch - mouseY, -maxLookAngle, maxLookAngle);
        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(_cameraPitch, 0f, 0f);
    }

    private void HandleMovement()
    {
        // W/A/S/D hoặc phím mũi tên
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        Vector3 move = transform.right * h + transform.forward * v;
        move = Vector3.ClampMagnitude(move, 1f); // đi chéo không bị nhanh hơn

        IsSneaking = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        bool wantsSprint = !IsSneaking && Input.GetKey(sprintKey) && move.sqrMagnitude > 0.01f &&
            !IsExhausted && CurrentStamina > 0;
        float speed = IsSneaking ? sneakSpeed : wantsSprint ? sprintSpeed : walkSpeed;
        Vector3 frameStart = transform.position;
        bool recovered = false;

        // Trọng lực và nhảy
        if (_controller.isGrounded && _verticalVelocity < 0f)
            _verticalVelocity = -2f; // giữ nhân vật bám đất

        if (_controller.isGrounded && Input.GetKeyDown(jumpKey))
            _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);

        // Avoid a long physics displacement after a stalled frame.
        float frameTime = Mathf.Min(Time.deltaTime, 0.1f);
        int steps = Mathf.Clamp(Mathf.CeilToInt(
            (Mathf.Abs(speed) + Mathf.Max(Mathf.Abs(_verticalVelocity), terminalFallSpeed)) * frameTime /
            Mathf.Max(0.05f, maxMoveStep)), 1, 64);
        float stepTime = frameTime / steps;
        for (int i = 0; i < steps; i++)
        {
            _verticalVelocity = Mathf.Max(_verticalVelocity + gravity * stepTime, -terminalFallSpeed);
            Vector3 beforeMove = transform.position;
            Vector3 displacement = (move * speed + Vector3.up * _verticalVelocity) * stepTime;
            CollisionFlags flags = _controller.Move(displacement);
            if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0)
                _verticalVelocity = 0;
            if ((flags & CollisionFlags.Below) != 0 && _verticalVelocity < 0)
                _verticalVelocity = -2f;
            // Depenetration from overlapping geometry must not launch the player into another room.
            if (Vector3.Distance(beforeMove, transform.position) > displacement.magnitude +
                Mathf.Max(0.5f, _controller.stepOffset + _controller.skinWidth))
            {
                WarpTo(_hasGroundedPosition ? _lastGroundedPosition : beforeMove);
                recovered = true;
                break;
            }
        }
        UpdateSafeGround(frameTime);
        if (recoverFromFalls && _hasGroundedPosition &&
            transform.position.y < _lastGroundedPosition.y - recoverAfterFalling)
        {
            WarpTo(_lastGroundedPosition + Vector3.up * 0.05f);
            recovered = true;
            Debug.LogWarning("Player recovered after falling below the last supported floor. Check floor colliders near this position.", this);
        }
        // Holding Shift against a wall or standing still must not consume stamina.
        float travelled = Vector3.ProjectOnPlane(transform.position - frameStart, Vector3.up).magnitude;
        IsSprinting = wantsSprint && !recovered && travelled > frameTime * 0.1f;
        UpdateStamina(IsSprinting, frameTime);
    }

    private void UpdateStamina(bool sprinting, float dt)
    {
        float capacity = Mathf.Max(1, maxStamina);
        if (sprinting)
        {
            CurrentStamina -= capacity / Mathf.Max(0.1f, sprintDuration) * dt;
            timeSinceSprint = 0;
            if (CurrentStamina <= 0) IsExhausted = true;
        }
        else
        {
            float previousTime = timeSinceSprint;
            timeSinceSprint += dt;
            float recoveryTime = Mathf.Max(0, timeSinceSprint - Mathf.Max(previousTime, staminaRecoveryDelay));
            CurrentStamina += capacity / Mathf.Max(0.1f, staminaRecoveryDuration) * recoveryTime;
        }
        CurrentStamina = Mathf.Clamp(CurrentStamina, 0, capacity);
        if (IsExhausted && CurrentStamina >= capacity * exhaustedRecoveryThreshold)
            IsExhausted = false;
    }

    private void OnGUI()
    {
        if (!showStamina || !_controller || !_controller.enabled || NoteUI.IsOpen ||
            A10QuestManager.ModalOpen || Time.timeScale == 0) return;
        using (HorrorUI.Begin())
        {
            float fraction = CurrentStamina / Mathf.Max(1, maxStamina);
            bool low = IsExhausted || fraction <= 0.25f;
            HorrorUI.ProgressBar(new Rect(HorrorUI.Width - 226, 124, 202, 8), fraction,
                low ? HorrorUI.Red : HorrorUI.Ivory);
        }
    }

    private void UpdateSafeGround(float deltaTime)
    {
        if (!_controller.isGrounded) { _groundedTime = 0; return; }
        _groundedTime += deltaTime;
        if (_groundedTime < 0.2f) return;
        Bounds bounds = _controller.bounds;
        Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + 0.2f, bounds.center.z);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, _groundHits, 0.5f,
            ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = _groundHits[i];
            if (hit.collider.transform.IsChildOf(transform) ||
                hit.collider.GetComponentInParent<DoorInteraction>() != null ||
                Vector3.Angle(hit.normal, Vector3.up) > _controller.slopeLimit) continue;
            _lastGroundedPosition = transform.position;
            _hasGroundedPosition = true;
            return;
        }
    }

    private void WarpTo(Vector3 position)
    {
        _controller.enabled = false;
        transform.position = position;
        _controller.enabled = true;
        _verticalVelocity = 0;
        _groundedTime = 0;
        Physics.SyncTransforms();
    }

    public void ReturnToStart()
    {
        WarpTo(spawnPosition);
        transform.rotation = spawnRotation;
        _cameraPitch = 0;
        if (cameraTransform) cameraTransform.localRotation = Quaternion.identity;
        _hasGroundedPosition = false;
        _lastGroundedPosition = spawnPosition;
        Physics.SyncTransforms();
    }

    private void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
