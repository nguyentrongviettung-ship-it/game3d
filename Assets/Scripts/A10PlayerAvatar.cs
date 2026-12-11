using System;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-10)]
public sealed class A10PlayerAvatar : MonoBehaviour
{
    [SerializeField] private Transform sizeReferenceModel;
    [SerializeField, Min(0.1f)] private float modelSizeMultiplier = 1.08f;
    [Header("Camera qua vai")]
    [SerializeField, Min(0.5f)] private float cameraDistance = 1.9f;
    [SerializeField, Min(0f)] private float shoulderOffset = 0.72f;
    [SerializeField, Range(0.5f, 1f)] private float framingHeight = 0.84f;
    [SerializeField] private float cameraHeightOffset = 0.08f;
    [SerializeField, Min(0f)] private float cameraRadius = 0.14f;

    private readonly RaycastHit[] cameraHits = new RaycastHit[32];
    private PlayerMovement player;
    private CharacterController controller;
    private Camera playerCamera;
    private A10PlayerAnimation animationPose;
    private A10PlayerReach interactionPose;
    private A10GuardGait gait;
    private Vector3 previousPosition;
    private Vector3 eyeOffset;
    private Vector3 cameraPivotOffset;
    private float cameraReach;
    private int avatarMask;
    private int originalAvatarVisibility;
    private bool cameraReady;

    public Vector3 EyePosition => player.transform.TransformPoint(eyeOffset);
    public bool IsInteracting => interactionPose != null && interactionPose.IsActive;
    public Transform RightHand => interactionPose?.RightHand;

    public void AimFlashlightArm(Vector3 point, float weight)
    {
        if (!IsInteracting) interactionPose?.AimArm(point, weight);
    }

    public void PlayInteraction(Vector3 point)
    {
        if (isActiveAndEnabled) interactionPose?.Play(point);
    }

    private void Awake()
    {
        player = GetComponentInParent<PlayerMovement>();
        controller = player ? player.GetComponent<CharacterController>() : null;
        var renderers = GetComponentsInChildren<Renderer>();
        if (!controller) return;

        eyeOffset = player.cameraTransform
            ? player.transform.InverseTransformPoint(player.cameraTransform.position)
            : controller.center + Vector3.up * (controller.height * 0.26f);
        cameraPivotOffset = eyeOffset;
        previousPosition = player.transform.position;
        if (renderers.Length == 0 || transform.childCount == 0) return;

        Transform model = transform.GetChild(0);
        AlignForward(renderers, model);
        FitToController(renderers, controller);
        // Frame the upper body rather than aiming the screen center at the avatar's waist.
        Bounds fittedBounds = BoundsInPlayerSpace(renderers, player.transform);
        cameraPivotOffset = new Vector3(controller.center.x,
            Mathf.Lerp(fittedBounds.min.y, fittedBounds.max.y, framingHeight), controller.center.z);
        animationPose = A10PlayerAnimation.Create(transform, model);
        if (animationPose != null) interactionPose = A10PlayerReach.Create(transform, model);
        if (animationPose == null)
            gait = A10GuardGait.Create(transform, model, null, "Giay the thao", alignSoles: false);

        int avatarLayer = LayerMask.NameToLayer("LocalPlayerAvatar");
        if (avatarLayer < 0) return;
        avatarMask = 1 << avatarLayer;
        foreach (var renderer in GetComponentsInChildren<Renderer>())
            renderer.gameObject.layer = avatarLayer;
    }

    private void LateUpdate()
    {
        if (!controller) return;

        UpdateCamera();
        Vector3 position = player.transform.position;
        Vector3 motion = Vector3.ProjectOnPlane(position - previousPosition, Vector3.up);
        previousPosition = position;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float distance = motion.magnitude;
        // A position reset or fall recovery should not produce a stride.
        if (distance > Mathf.Max(player.walkSpeed, player.sprintSpeed) * dt + 0.3f)
            distance = 0f;

        if (IsInteracting)
        {
            Vector3 direction = Vector3.ProjectOnPlane(interactionPose.Target - transform.position, Vector3.up);
            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 540f * dt);
        }
        else if (distance > dt * 0.1f)
        {
            Vector3 localDirection = player.transform.InverseTransformDirection(motion);
            localDirection.y = 0f;
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation,
                Quaternion.LookRotation(localDirection), 720f * dt);
        }

        if (animationPose != null)
        {
            animationPose.Update(distance, player.walkSpeed, player.sprintSpeed, controller, dt, player.IsSneaking);
        }
        else if (gait != null)
        {
            float unitScale = Mathf.Max(0.01f, transform.lossyScale.y);
            gait.Update(controller.isGrounded ? distance / unitScale : 0f,
                player.walkSpeed / unitScale, player.sprintSpeed / unitScale, dt);
        }
        interactionPose?.Apply(dt);
        if (PlayerInventory.Instance && PlayerInventory.Instance.transform == player.transform)
            PlayerInventory.Instance.UpdateHeldFlashlight(dt);
    }

    private void OnDestroy() => gait?.Release();

    private void OnDisable()
    {
        if (!cameraReady || !player || !player.cameraTransform) return;
        player.cameraTransform.position = EyePosition;
        if (playerCamera)
            playerCamera.cullingMask = (playerCamera.cullingMask & ~avatarMask) | originalAvatarVisibility;
        cameraReady = false;
    }

    private void UpdateCamera()
    {
        Transform view = player.cameraTransform;
        if (!view) return;
        if (!cameraReady)
        {
            playerCamera = view.GetComponent<Camera>();
            if (playerCamera) originalAvatarVisibility = playerCamera.cullingMask & avatarMask;
        }


        Vector3 pivot = player.transform.TransformPoint(cameraPivotOffset);
        Quaternion rotation = view.rotation;
        Vector3 offset = rotation * new Vector3(shoulderOffset, cameraHeightOffset, -cameraDistance);
        float length = offset.magnitude;
        Vector3 direction = offset / length;
        float clearDistance = length;
        bool previousBackfaces = Physics.queriesHitBackfaces;
        int count;
        try
        {
            Physics.queriesHitBackfaces = true;
            count = Physics.SphereCastNonAlloc(pivot, cameraRadius, direction,
                cameraHits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }
        finally { Physics.queriesHitBackfaces = previousBackfaces; }

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = cameraHits[i];
            if (hit.transform.IsChildOf(player.transform)) continue;
            clearDistance = Mathf.Min(clearDistance, Mathf.Max(0f, hit.distance - 0.04f));
        }
        cameraReach = !cameraReady || clearDistance < cameraReach ? clearDistance :
            Mathf.MoveTowards(cameraReach, clearDistance, 12f * Time.unscaledDeltaTime);
        cameraReady = true;
        view.position = pivot + direction * cameraReach;
        if (playerCamera && avatarMask != 0)
        {
            // When a wall pushes the camera into the player, hide the model from this camera.
            float visibleDistance = playerCamera.nearClipPlane + controller.radius;
            int visibleMask = cameraReach > visibleDistance ? avatarMask : 0;
            playerCamera.cullingMask = (playerCamera.cullingMask & ~avatarMask) | visibleMask;
        }
    }

    private void AlignForward(Renderer[] renderers, Transform model)
    {
        Renderer head = null;
        Renderer nose = null;
        foreach (var renderer in renderers)
        {
            if (renderer.name.StartsWith("Dau", StringComparison.Ordinal) &&
                renderer.name.Contains("mesh tao hinh")) head = renderer;
            if (renderer.name.StartsWith("Lo mui", StringComparison.Ordinal)) nose = renderer;
        }
        if (!head || !nose) return;

        Vector3 forward = transform.InverseTransformPoint(nose.bounds.center) -
            transform.InverseTransformPoint(head.bounds.center);
        forward.y = 0f;
        if (forward.sqrMagnitude > 0.0001f)
            model.localRotation = Quaternion.AngleAxis(
                Vector3.SignedAngle(forward, Vector3.forward, Vector3.up), Vector3.up) * model.localRotation;
    }

    private void FitToController(Renderer[] renderers, CharacterController controller)
    {
        Bounds bounds = BoundsInPlayerSpace(renderers, controller.transform);
        if (bounds.size.y < 0.001f) return;

        float referenceHeight = controller.height;
        if (sizeReferenceModel)
        {
            var referenceRenderers = sizeReferenceModel.GetComponentsInChildren<Renderer>();
            if (referenceRenderers.Length > 0)
            {
                float modelHeight = BoundsInPlayerSpace(referenceRenderers, controller.transform).size.y;
                if (modelHeight >= 0.001f) referenceHeight = modelHeight;
            }
        }

        float targetHeight = referenceHeight * modelSizeMultiplier;
        transform.localScale *= targetHeight / bounds.size.y;
        bounds = BoundsInPlayerSpace(renderers, controller.transform);
        Vector3 avatarFeet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        Vector3 desiredFeet = controller.center + Vector3.down * (controller.height * 0.5f);
        transform.localPosition += desiredFeet - avatarFeet;
    }

    private static Bounds BoundsInPlayerSpace(Renderer[] renderers, Transform player)
    {
        Matrix4x4 worldToPlayer = player.worldToLocalMatrix;
        Bounds result = new Bounds(player.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
        foreach (var renderer in renderers)
        {
            Bounds local = renderer.localBounds;
            Matrix4x4 toPlayer = worldToPlayer * renderer.localToWorldMatrix;
            for (int corner = 0; corner < 8; corner++)
            {
                var signs = new Vector3((corner & 1) == 0 ? -1f : 1f,
                    (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                result.Encapsulate(toPlayer.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, signs)));
            }
        }
        return result;
    }
}
