using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class A10GuardPatrol : MonoBehaviour
{
    private enum State { Patrol, Chase, Search }

    private const float AlertFillSeconds = 0.5f;
    private const float AlertDrainSeconds = 1f;

    [SerializeField] private A10GuardNavigation navigation;
    [SerializeField] private Transform model;
    [SerializeField] private Light flashlight;
    [SerializeField] private Collider student;

    [Header("Movement")]
    [SerializeField, Min(0.1f)] private float patrolSpeed = 1.8f;
    [SerializeField, Min(0.1f)] private float chaseSpeed = 5.2f;
    [SerializeField, Min(0f)] private float patrolWait = 0.6f;

    [Header("Flashlight")]
    [SerializeField] private LayerMask sightLayers = ~0;
    [SerializeField, Range(0f, 35f)] private float sweepAngle = 16f;
    [SerializeField] private bool visionWithoutFlashlight;
    [SerializeField, Min(0.5f)] private float visionRange = 10f;
    [SerializeField, Range(10f, 160f)] private float visionAngle = 90f;
    [Header("Hearing")]
    [SerializeField] private bool hearFootsteps;
    [SerializeField] private bool hearingOnly;
    [SerializeField, Min(0.5f)] private float hearingSearchSeconds = 6f;
    private PlayerFootsteps studentFootsteps;
    private float heardSearchUntil;
    private bool soundTargetPending;
    private bool waitingAtSound;
    private A10GuardLookAround lookAround;

    private Transform lampPivot;
    private Quaternion lampRest;
    private Quaternion lightRest;
    private State state;
    private readonly List<int> path = new();
    private readonly HashSet<int> visitedStops = new();
    private int nextStep;
    private int blockedCell = -1;
    private float blockedUntil;
    private int turnsRemaining;
    private float nextTurn;
    private Vector3 avoidanceDestination;
    private bool takingAvoidanceStep;
    private bool ready;
    private float waitRemaining;
    private float alertLevel;
    private float alertLevelAtExit;
    private float alertDrainRemaining;
    private float nextChasePlan;
    private Vector3 chaseDestination;
    private Vector3 lastSeenFloor;
    private Vector3 lastSeenChest;
    private A10GuardGait gait;
    private float distanceThisFrame;
    private A10QuestManager quests;
    private float nextCheckAllowed;
    private readonly RaycastHit[] contactHits = new RaycastHit[16];

    private void OnEnable() => DoorInteraction.NoiseEmitted += ListenForDoor;
    private void OnDisable() => DoorInteraction.NoiseEmitted -= ListenForDoor;

    private void ListenForDoor(Vector3 sound, float radius)
    {
        // Only the hearing-only guard reacts; the floor-two guard keeps its existing behavior.
        if (!ready || !hearingOnly || !hearFootsteps || Time.timeScale <= 0f ||
            NoteUI.IsOpen || A10QuestManager.ModalOpen) return;
        HearSound(sound, radius);
    }

    private void Start()
    {
        quests = FindFirstObjectByType<A10QuestManager>();
        if (!student)
        {
            var player = FindFirstObjectByType<PlayerMovement>();
            if (player) student = player.GetComponent<CharacterController>();
        }
        if (student) studentFootsteps = student.GetComponentInParent<PlayerFootsteps>();
        if (!navigation || (!flashlight && !visionWithoutFlashlight && !hearFootsteps))
        {
            Debug.LogError("A10 guard: missing navigation or flashlight reference.", this);
            return;
        }

        Physics.SyncTransforms();
        if (!navigation.Initialize(transform.position, student, out Vector3 start))
        {
            Debug.LogError("A10 guard: no connected corridor route found on the assigned floor.", this);
            return;
        }

        transform.position = start;
        ready = true;
        if (flashlight) FitFlashlightToModel();
        gait = A10GuardGait.Create(transform, model, lampPivot);
        if (hearingOnly) lookAround = A10GuardLookAround.Create(transform, model);
    }

    private void Update()
    {
        if (!ready || Time.timeScale == 0f || NoteUI.IsOpen || A10QuestManager.ModalOpen)
            return;
        if (TryCheckStudent()) return;

        if (Time.time >= blockedUntil)
            blockedCell = -1;

        AimFlashlight();
        bool visible = CanSeeStudent();
        if (!visible) ListenForFootsteps();
        if (visible)
        {
            Bounds bounds = student.bounds;
            lastSeenChest = bounds.center;
            lastSeenFloor = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }
        UpdateAlert(visible, Time.deltaTime);

        if (turnsRemaining > 0 || takingAvoidanceStep)
        {
            AvoidObstacle();
            return;
        }

        if (state != State.Patrol)
        {
            PursueLastSight();
            return;
        }

        Patrol();
    }

    private void UpdateAlert(bool visible, float elapsed)
    {
        // Do not forget the noise just because its timer expires before we arrive.
        if (hearingOnly && soundTargetPending)
        {
            state = State.Search;
            alertLevel = 0.65f;
            return;
        }
        if (!visible && hearFootsteps && Time.time < heardSearchUntil)
        {
            state = State.Search;
            alertLevel = 0.65f;
            return;
        }
        if (visible)
        {
            alertLevel = Mathf.MoveTowards(alertLevel, 1f, elapsed / AlertFillSeconds);
            if (alertLevel >= 0.99999f)
                alertLevel = 1f;
            alertLevelAtExit = alertLevel;
            alertDrainRemaining = AlertDrainSeconds;

            if (state == State.Patrol)
            {
                if (alertLevel < 1f) return;
                path.Clear();
                nextChasePlan = Time.time;
            }
            state = State.Chase;
            return;
        }

        alertDrainRemaining = Mathf.Max(0f, alertDrainRemaining - elapsed);
        if (alertDrainRemaining < 0.00001f)
            alertDrainRemaining = 0f;
        alertLevel = alertLevelAtExit * (alertDrainRemaining / AlertDrainSeconds);
        if (state == State.Patrol) return;
        if (alertLevel > 0f)
        {
            state = State.Search;
            return;
        }

        state = State.Patrol;
        path.Clear();
        turnsRemaining = 0;
        takingAvoidanceStep = false;
        waitRemaining = 0f;
    }

    private void ListenForFootsteps()
    {
        if (!hearFootsteps || !studentFootsteps) return;
        float radius = studentFootsteps.CurrentNoiseRadius;
        if (radius <= 0) return;
        Vector3 sound = studentFootsteps.NoisePosition;
        HearSound(sound, radius);
    }

    private void HearSound(Vector3 sound, float radius)
    {
        // Hearing crosses rooms on this floor, but never the floors above or below.
        if (Mathf.Abs(sound.y - transform.position.y) > 0.9f) return;
        if (Vector3.ProjectOnPlane(sound - transform.position, Vector3.up).sqrMagnitude > radius * radius) return;
        bool newDestination = state == State.Patrol || (lastSeenFloor - sound).sqrMagnitude > 0.6f * 0.6f;
        lastSeenFloor = sound;
        lastSeenChest = sound + Vector3.up;
        heardSearchUntil = Time.time + hearingSearchSeconds;
        if (hearingOnly)
        {
            soundTargetPending = true;
            waitingAtSound = false;
        }
        if (newDestination)
        {
            path.Clear();
            nextChasePlan = Time.time;
            turnsRemaining = 0;
            takingAvoidanceStep = false;
        }
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || alertLevel <= 0f ||
            NoteUI.IsOpen || A10QuestManager.ModalOpen)
            return;

        using (HorrorUI.Begin())
        {
            float width = Mathf.Min(250f, HorrorUI.Width - 32f);
            float left = (HorrorUI.Width - width) * 0.5f;
            var panel = new Rect(left, left >= 384f ? 25f : 148f, width, 48f);
            HorrorUI.Frame(panel, state != State.Patrol);
            HorrorUI.Text(new Rect(panel.x + 12f, panel.y + 5f, width - 24f, 21f),
                state == State.Patrol ? "Cảnh báo phát hiện" :
                    state == State.Search && (soundTargetPending || Time.time < heardSearchUntil) ? "Bảo vệ đang tìm nguồn tiếng động" : "Bảo vệ đang truy đuổi", 14,
                align: TextAnchor.MiddleCenter, wrap: false);
            var bar = new Rect(panel.x + 12f, panel.y + 29f, width - 24f, 8f);
            HorrorUI.ProgressBar(bar, alertLevel, state == State.Patrol
                ? new Color(0.95f, 0.67f, 0.25f) : new Color(0.90f, 0.28f, 0.24f));
        }
    }

    private void LateUpdate()
    {
        if (gait != null && Time.deltaTime > 0f)
            gait.Update(distanceThisFrame, patrolSpeed, chaseSpeed, Time.deltaTime);
        if (lookAround != null && Time.deltaTime > 0f)
        {
            bool searching = hearingOnly && soundTargetPending && waitingAtSound;
            float progress = 1 - (heardSearchUntil - Time.time) / Mathf.Max(0.5f, hearingSearchSeconds);
            lookAround.Update(searching, progress, Time.deltaTime);
        }
        distanceThisFrame = 0f;
    }

    private void OnDestroy() => gait?.Release();

    private void PursueLastSight()
    {
        if (hearingOnly && soundTargetPending && waitingAtSound)
        {
            if (Time.time >= heardSearchUntil)
            {
                soundTargetPending = false;
                waitingAtSound = false;
                heardSearchUntil = 0;
                state = State.Patrol;
                alertLevel = alertLevelAtExit = alertDrainRemaining = 0;
                path.Clear();
                waitRemaining = 0;
            }
            return;
        }
        float replanDistance = hearingOnly ? 0.1f : 0.35f;
        if (Time.time >= nextChasePlan &&
            (path.Count == 0 || (lastSeenFloor - chaseDestination).sqrMagnitude >= replanDistance * replanDistance))
        {
            path.Clear();
            chaseDestination = lastSeenFloor;
            if (navigation.PlanChase(transform.position, chaseDestination, blockedCell, path))
                BeginPath();
            nextChasePlan = Time.time + 0.3f;
        }

        // Stop close to a visible student. A search can continue to the last known position.
        Vector3 difference = Vector3.ProjectOnPlane(lastSeenFloor - transform.position, Vector3.up);
        float contactDistance = student ? Mathf.Max(student.bounds.extents.x, student.bounds.extents.z) + 0.20f : 0.4f;
        if (state == State.Chase && difference.sqrMagnitude <= contactDistance * contactDistance)
        {
            if (difference.sqrMagnitude > 0.0025f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(difference), 420f * Time.deltaTime);
            return;
        }

        bool arrived = FollowPath(chaseSpeed);
        if (hearingOnly && soundTargetPending && arrived)
        {
            // A newer noise may have moved the target while this path was being followed.
            if ((lastSeenFloor - chaseDestination).sqrMagnitude > 0.1f * 0.1f)
            {
                path.Clear();
                nextChasePlan = Time.time;
                return;
            }
            waitingAtSound = true;
            heardSearchUntil = Time.time + hearingSearchSeconds;
        }
    }

    private bool TryCheckStudent()
    {
        // A hearing-only guard cannot discover a silent player by proximity either.
        if (hearingOnly && (!studentFootsteps || studentFootsteps.CurrentNoiseRadius <= 0)) return false;
        if (!student || !quests || Time.unscaledTime < nextCheckAllowed) return false;
        Vector3 chest = transform.position + Vector3.up * 0.75f;
        if (Vector3.Distance(chest, student.ClosestPoint(chest)) > 0.26f) return false;
        Vector3 direction = student.bounds.center - chest;
        int count = Physics.RaycastNonAlloc(chest, direction.normalized, contactHits, direction.magnitude,
            sightLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = contactHits[i].transform;
            if (hit.IsChildOf(transform) || hit == student.transform || hit.IsChildOf(student.transform)) continue;
            return false;
        }
        return quests.BeginGuardCheck(student.GetComponentInParent<PlayerMovement>(), this);
    }

    public void ResetAfterCheck()
    {
        soundTargetPending = false;
        waitingAtSound = false;
        heardSearchUntil = 0;
        nextCheckAllowed = Time.unscaledTime + 3f;
        state = State.Patrol;
        alertLevel = alertLevelAtExit = alertDrainRemaining = 0;
        path.Clear();
        nextStep = 0;
        turnsRemaining = 0;
        takingAvoidanceStep = false;
        blockedCell = -1;
        waitRemaining = 1f;
        distanceThisFrame = 0;
    }

    private void Patrol()
    {
        if (waitRemaining > 0f)
        {
            waitRemaining -= Time.deltaTime;
            return;
        }

        if (path.Count == 0)
        {
            if (!navigation.PlanPatrol(transform.position, visitedStops, blockedCell, path))
            {
                if (blockedCell >= 0)
                {
                    waitRemaining = 0.35f;
                    return;
                }
                visitedStops.Clear();
                if (!navigation.PlanPatrol(transform.position, visitedStops, -1, path))
                {
                    waitRemaining = 0.35f;
                    return;
                }
            }
            BeginPath();
        }

        if (!FollowPath(patrolSpeed)) return;

        visitedStops.Add(path[path.Count - 1]);
        path.Clear();
        waitRemaining = patrolWait;
    }

    private void BeginPath()
    {
        nextStep = 0;
        // When replanning mid-step, skip the old start only if the shortcut is walkable.
        if (path.Count > 1 && navigation.TryTraverseSegment(transform.position, navigation.PositionOf(path[1])))
            nextStep = 1;
    }

    private bool FollowPath(float speed)
    {
        float remaining = Mathf.Min(speed * Time.deltaTime, 0.24f);
        while (nextStep < path.Count && remaining > 0f)
        {
            int cell = path[nextStep];
            Vector3 target = navigation.PositionOf(cell);
            Vector3 offset = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
            float distance = offset.magnitude;
            if (distance <= 0.015f)
            {
                nextStep++;
                continue;
            }

            Vector3 direction = offset / distance;
            float step = Mathf.Min(remaining, distance);
            Vector3 nextPosition = Vector3.Lerp(transform.position, target, step / distance);
            if (!navigation.TryTraverseSegment(transform.position, nextPosition))
            {
                blockedCell = cell;
                blockedUntil = Time.time + 2f;
                nextChasePlan = Time.time;
                path.Clear();
                turnsRemaining = 8;
                nextTurn = Time.time;
                AvoidObstacle();
                return false;
            }

            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction), 420f * Time.deltaTime);
            transform.position = nextPosition;
            distanceThisFrame += step;
            remaining -= step;
            if (step >= distance)
                nextStep++;
        }
        return path.Count > 0 && nextStep >= path.Count;
    }

    private void AvoidObstacle()
    {
        if (takingAvoidanceStep)
        {
            Vector3 next = Vector3.MoveTowards(transform.position, avoidanceDestination, patrolSpeed * Time.deltaTime);
            if (!navigation.TryTraverseSegment(transform.position, next))
            {
                takingAvoidanceStep = false;
                turnsRemaining = 7;
                return;
            }

            distanceThisFrame += Vector3.ProjectOnPlane(next - transform.position, Vector3.up).magnitude;
            transform.position = next;
            takingAvoidanceStep = (next - avoidanceDestination).sqrMagnitude > 0.0001f;
            return;
        }

        if (Time.time < nextTurn) return;

        transform.Rotate(0f, 45f, 0f, Space.World);
        turnsRemaining--;
        nextTurn = Time.time + 0.12f;
        if (navigation.TryFindForwardStep(transform.position, transform.forward, out avoidanceDestination))
        {
            turnsRemaining = 0;
            takingAvoidanceStep = true;
        }
    }

    private bool CanSeeStudent()
    {
        if (hearingOnly) return false;
        if (!student || !student.enabled || !student.gameObject.activeInHierarchy ||
            (!visionWithoutFlashlight && (!flashlight || !flashlight.isActiveAndEnabled || flashlight.intensity <= 0f)))
            return false;

        Bounds bounds = student.bounds;
        if (Mathf.Abs(bounds.min.y - transform.position.y) > 0.9f) return false;
        Vector3 chest = bounds.center;
        Vector3 top = chest + Vector3.up * bounds.extents.y * 0.75f;
        Vector3 lower = chest - Vector3.up * bounds.extents.y * 0.5f;
        return IsLit(chest) || IsLit(top) || IsLit(lower);
    }

    private bool IsLit(Vector3 point)
    {
        if (visionWithoutFlashlight)
        {
            Vector3 origin = transform.position + Vector3.up * 1.4f;
            Vector3 offset = point - origin;
            if (offset.sqrMagnitude > visionRange * visionRange) return false;
            if (offset.sqrMagnitude < 0.0001f) return true;
            if (Vector3.Dot(transform.forward, offset.normalized) < Mathf.Cos(visionAngle * 0.5f * Mathf.Deg2Rad)) return false;
            int count = Physics.RaycastNonAlloc(origin, offset.normalized, contactHits, offset.magnitude,
                sightLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var obstacle = contactHits[i].transform;
                if (obstacle.IsChildOf(transform) || obstacle == student.transform || obstacle.IsChildOf(student.transform)) continue;
                return false;
            }
            return count < contactHits.Length;
        }
        Vector3 delta = point - flashlight.transform.position;
        if (delta.sqrMagnitude > flashlight.range * flashlight.range)
            return false;
        float distance = delta.magnitude;
        if (distance < 0.001f)
            return true;
        Vector3 direction = delta / distance;
        float minimumDot = Mathf.Cos(flashlight.spotAngle * 0.5f * Mathf.Deg2Rad);
        if (Vector3.Dot(flashlight.transform.forward, direction) < minimumDot)
            return false;

        // The first solid collider in the cone must be the player, or the ray must be clear.
        return !Physics.Raycast(flashlight.transform.position, direction, out var hit,
                distance, sightLayers, QueryTriggerInteraction.Ignore) ||
            hit.collider == student || hit.transform.IsChildOf(student.transform);
    }

    private void FitFlashlightToModel()
    {
        lampPivot = flashlight.transform;
        lightRest = lampPivot.localRotation;
        if (!model) return;

        Renderer head = null;
        Renderer visor = null;
        Transform grip = null;
        Transform lens = null;
        var parts = new List<Transform>();
        foreach (var part in model.GetComponentsInChildren<Transform>())
        {
            string name = part.name;
            if (name.StartsWith("Dau", StringComparison.OrdinalIgnoreCase) && name.Contains("mesh tao hinh"))
                head = part.GetComponent<Renderer>();
            if (name.Contains("luoi trai"))
                visor = part.GetComponent<Renderer>();
            if (!name.StartsWith("Den pin", StringComparison.OrdinalIgnoreCase))
                continue;
            parts.Add(part);
            if (name.Contains("ong boc tay cam")) grip = part;
            if (name.Contains("mat kinh")) lens = part;
        }

        // The source model's forward direction is inferred from the cap's visor.
        if (head && visor)
        {
            Vector3 direction = Vector3.ProjectOnPlane(visor.bounds.center - head.bounds.center, Vector3.up);
            if (direction.sqrMagnitude > 0.0001f)
            {
                float turn = Vector3.SignedAngle(direction, transform.forward, Vector3.up);
                model.Rotate(Vector3.up, turn, Space.World);
            }
        }
        if (!grip || !lens) return;

        lampPivot = new GameObject("Flashlight grip").transform;
        lampPivot.SetParent(transform, false);
        lampPivot.SetPositionAndRotation(grip.position, Quaternion.LookRotation(lens.position - grip.position));
        foreach (var part in parts)
            part.SetParent(lampPivot, true);

        flashlight.transform.SetParent(lampPivot, false);
        flashlight.transform.localPosition = new Vector3(0f, 0f,
            Vector3.Distance(grip.position, lens.position) + 0.025f);
        flashlight.transform.localRotation = Quaternion.identity;
        // Raise the lamp from its resting pose so the beam sweeps the corridor.
        lampRest = Quaternion.Euler(5f, 0f, 0f);
        lampPivot.localRotation = lampRest;
    }

    private void AimFlashlight()
    {
        if (!flashlight) return;
        Quaternion rest = lampPivot == flashlight.transform ? lightRest : lampRest;
        float yaw = Mathf.Sin(Time.time * 2f) * sweepAngle;
        Quaternion aim = rest * Quaternion.Euler(0f, yaw, 0f);
        if (state != State.Patrol)
        {
            // Only steer toward the last observed position. Darkness or cover can't update it.
            Vector3 direction = transform.InverseTransformDirection(lastSeenChest - lampPivot.position);
            if (direction.sqrMagnitude > 0.001f)
            {
                Quaternion toward = Quaternion.LookRotation(direction, Vector3.up);
                aim = Quaternion.RotateTowards(rest, toward, 65f);
                if (state == State.Search)
                    aim *= Quaternion.Euler(0f, yaw, 0f);
            }
        }
        lampPivot.localRotation = Quaternion.RotateTowards(lampPivot.localRotation, aim, 240f * Time.deltaTime);
    }
}
