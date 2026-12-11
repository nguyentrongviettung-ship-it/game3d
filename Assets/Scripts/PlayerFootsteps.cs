using UnityEngine;

[RequireComponent(typeof(PlayerMovement), typeof(CharacterController))]
public sealed class PlayerFootsteps : MonoBehaviour
{
    public AudioClip[] clips;
    [Tooltip("Bản thu có nhiều bước chân; phát liên tục khi di chuyển, không chồng nhiều bản thu.")]
    public AudioClip walkingLoop;
    [Range(0, 1)] public float walkVolume = 0.32f;
    [Range(0, 1)] public float sprintVolume = 0.7f;
    [Min(0.2f)] public float walkStepDistance = 1.4f;
    [Min(0.2f)] public float sprintStepDistance = 1.7f;
    [Header("Phạm vi tiếng bước chân")]
    [Min(0)] public float walkHearingRadius = 5f;
    [Min(0)] public float sprintHearingRadius = 11f;
    float noiseRadius;
    float noiseTime = float.NegativeInfinity;
    public Vector3 NoisePosition { get; private set; }
    public float CurrentNoiseRadius => isActiveAndEnabled && movement && movement.isActiveAndEnabled &&
        !movement.IsSneaking && !Input.GetKey(KeyCode.LeftControl) && !Input.GetKey(KeyCode.RightControl) &&
        controller && controller.enabled && controller.isGrounded && Time.timeScale > 0 &&
        !PlayerInventory.InputBlocked && !NoteUI.IsOpen && !A10QuestManager.ModalOpen &&
        Time.time - noiseTime <= Mathf.Max(0.12f, Time.deltaTime * 2) ? noiseRadius : 0;
    PlayerMovement movement;
    CharacterController controller;
    AudioSource source;
    Vector3 previousPosition;
    float travelled;
    int lastClip = -1;

    void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        controller = GetComponent<CharacterController>();
        var audio = new GameObject("Player Footsteps Audio");
        audio.transform.SetParent(transform, false);
        source = audio.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0;
        source.dopplerLevel = 0;
        previousPosition = transform.position;
    }
    void LateUpdate()
    {
        noiseRadius = 0;
        Vector3 delta = transform.position - previousPosition;
        previousPosition = transform.position;
        if (Time.timeScale == 0)
        {
            source.Pause();
            return;
        }
        source.UnPause();
        float distance = Vector3.ProjectOnPlane(delta, Vector3.up).magnitude;
        bool blocked = !controller.enabled || !movement.isActiveAndEnabled || !controller.isGrounded ||
            movement.IsSneaking || PlayerInventory.InputBlocked || NoteUI.IsOpen || A10QuestManager.ModalOpen;
        bool teleport = delta.magnitude > Mathf.Max(movement.walkSpeed, movement.sprintSpeed) * Time.deltaTime + 0.35f;
        if (blocked || teleport || distance < Time.deltaTime * 0.1f)
        {
            travelled = 0;
            if (walkingLoop || blocked || teleport) source.Stop();
            return;
        }
        noiseRadius = movement.IsSprinting ? sprintHearingRadius : walkHearingRadius;
        noiseTime = Time.time;
        Bounds body = controller.bounds;
        NoisePosition = new Vector3(body.center.x, body.min.y, body.center.z);
        if (walkingLoop)
        {
            source.clip = walkingLoop;
            source.loop = true;
            source.volume = movement.IsSprinting ? sprintVolume : walkVolume;
            source.pitch = movement.IsSprinting ? 1.25f : 1f;
            if (!source.isPlaying) source.Play();
            return;
        }
        travelled += distance;
        float step = Mathf.Max(0.2f, movement.IsSprinting ? sprintStepDistance : walkStepDistance);
        if (travelled < step) return;
        travelled %= step;
        if (clips == null || clips.Length == 0) return;
        int index = Random.Range(0, clips.Length);
        if (clips.Length > 1 && index == lastClip) index = (index + 1) % clips.Length;
        if (!clips[index]) return;
        lastClip = index;
        source.pitch = Random.Range(0.95f, 1.05f);
        source.PlayOneShot(clips[index], movement.IsSprinting ? sprintVolume : walkVolume);
    }
    void OnEnable() { previousPosition = transform.position; travelled = 0; }
    void OnDisable() { if (source) source.Stop(); travelled = 0; noiseRadius = 0; }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        // Scene-only visualization; no trigger, mesh or renderer is added to the game.
        if (UnityEditor.SceneView.currentDrawingSceneView == null) return;
        float radius = Application.isPlaying ? CurrentNoiseRadius : walkHearingRadius;
        if (radius <= 0) return;
        Vector3 center = Application.isPlaying ? NoisePosition : transform.position;
        UnityEditor.Handles.color = Application.isPlaying && movement && movement.IsSprinting
            ? new Color(1, 0.25f, 0.15f) : new Color(1, 0.75f, 0.2f);
        UnityEditor.Handles.DrawWireDisc(center + Vector3.up * 0.03f, Vector3.up, radius);
    }
#endif
}
