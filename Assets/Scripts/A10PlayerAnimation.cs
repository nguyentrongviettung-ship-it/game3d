using System.Collections.Generic;
using UnityEngine;

internal sealed class A10PlayerAnimation
{
    private readonly struct Sole
    {
        private readonly Transform foot;
        private readonly Vector3 heel;
        private readonly Vector3 toe;

        public Sole(Transform foot, Vector3 heel, Vector3 toe)
        {
            this.foot = foot;
            this.heel = foot.InverseTransformPoint(heel);
            this.toe = foot.InverseTransformPoint(toe);
        }

        public bool TryGetContactPoint(out Vector3 point)
        {
            point = default;
            if (!foot) return false;

            Vector3 worldHeel = foot.TransformPoint(heel);
            Vector3 worldToe = foot.TransformPoint(toe);
            point = worldHeel.y <= worldToe.y ? worldHeel : worldToe;
            return true;
        }
    }

    private readonly struct Joint
    {
        private readonly Transform bone;
        private readonly Quaternion restRotation;
        private readonly Vector3 pitchAxis;

        public Joint(Transform bone, Vector3 worldRight)
        {
            this.bone = bone;
            restRotation = bone.localRotation;
            pitchAxis = bone.InverseTransformDirection(worldRight);
        }

        public void Pitch(float degrees) => bone.localRotation = restRotation * Quaternion.AngleAxis(degrees, pitchAxis);
    }

    private static readonly string[] JointNames =
    {
        "spine", "head", "upper_arm.L", "upper_arm.R", "forearm.L", "forearm.R",
        "thigh.L", "thigh.R", "shin.L", "shin.R", "foot.L", "foot.R"
    };

    private readonly Transform model;
    private readonly Vector3 restPosition;
    private readonly Joint spine;
    private readonly Joint head;
    private readonly Joint[] upperArms;
    private readonly Joint[] forearms;
    private readonly Joint[] thighs;
    private readonly Joint[] shins;
    private readonly Joint[] feet;
    private readonly Sole[] soles;
    private readonly RaycastHit[] floorHits = new RaycastHit[16];
    private float cycle;
    private float movement;
    private float running;
    private float airborne;
    private float rise;
    private float landingTime;
    private float breathingTime;
    private float sneaking;
    private bool wasAirborne;

    private A10PlayerAnimation(Transform model, Dictionary<string, Joint> joints, Sole[] soles)
    {
        this.model = model;
        this.soles = soles;
        restPosition = model.localPosition;
        spine = joints["spine"];
        head = joints["head"];
        upperArms = new[] { joints["upper_arm.L"], joints["upper_arm.R"] };
        forearms = new[] { joints["forearm.L"], joints["forearm.R"] };
        thighs = new[] { joints["thigh.L"], joints["thigh.R"] };
        shins = new[] { joints["shin.L"], joints["shin.R"] };
        feet = new[] { joints["foot.L"], joints["foot.R"] };
    }

    public static A10PlayerAnimation Create(Transform avatar, Transform model)
    {
        var joints = new Dictionary<string, Joint>();
        var footBones = new Transform[2];
        foreach (var bone in model.GetComponentsInChildren<Transform>())
        {
            if (System.Array.IndexOf(JointNames, bone.name) >= 0)
                joints[bone.name] = new Joint(bone, avatar.right);

            if (bone.name == "foot.L") footBones[0] = bone;
            if (bone.name == "foot.R") footBones[1] = bone;
        }

        return joints.Count == JointNames.Length
            ? new A10PlayerAnimation(model, joints, ReadSoles(avatar, model, footBones))
            : null;
    }

    private static Sole[] ReadSoles(Transform avatar, Transform model, Transform[] footBones)
    {
        var soles = new Sole[2];
        var baked = new Mesh();
        var vertices = new List<Vector3>();
        foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            int side = renderer.name == "De giay.L" ? 0 : renderer.name == "De giay.R" ? 1 : -1;
            if (side < 0 || !renderer.sharedMesh) continue;

            // Sample the actual sole once. The foot bone carries both points during animation.
            renderer.BakeMesh(baked);
            baked.GetVertices(vertices);
            Transform foot = footBones[side];
            Vector3 heel = new Vector3(0f, float.PositiveInfinity, 0f);
            Vector3 toe = heel;
            foreach (Vector3 vertex in vertices)
            {
                Vector3 world = renderer.transform.TransformPoint(vertex);
                if (Vector3.Dot(world - foot.position, avatar.forward) < 0f)
                {
                    if (world.y < heel.y) heel = world;
                }
                else if (world.y < toe.y) toe = world;
            }

            if (vertices.Count == 0) continue;
            if (float.IsPositiveInfinity(heel.y)) heel = toe;
            if (float.IsPositiveInfinity(toe.y)) toe = heel;
            soles[side] = new Sole(foot, heel, toe);
        }

        Object.Destroy(baked);
        return soles;
    }

    public void Update(float distance, float walkSpeed, float sprintSpeed, CharacterController controller, float dt, bool isSneaking = false)
    {
        bool grounded = controller.isGrounded;
        sneaking = Mathf.MoveTowards(sneaking, isSneaking && grounded ? 1f : 0f, dt * 5f);
        float speed = distance / dt;
        movement = Mathf.MoveTowards(movement, Mathf.Clamp01(speed / Mathf.Max(0.1f, walkSpeed)), dt * 8f);
        running = Mathf.MoveTowards(running, Mathf.InverseLerp(walkSpeed, sprintSpeed, speed), dt * 6f);
        airborne = Mathf.MoveTowards(airborne, grounded ? 0f : 1f, dt * (grounded ? 12f : 9f));
        rise = Mathf.MoveTowards(rise, Mathf.InverseLerp(-1f, 3f, controller.velocity.y), dt * 7f);

        if (grounded)
            cycle = Mathf.Repeat(cycle + distance / Mathf.Lerp(2.15f, 3.15f, running), 1f);

        const float landingDuration = 0.19f;
        if (grounded && wasAirborne && airborne > 0.2f)
            landingTime = landingDuration;
        wasAirborne = !grounded;
        float landing = Mathf.Sin(Mathf.PI * landingTime / landingDuration);
        landingTime = Mathf.Max(0f, landingTime - dt);

        breathingTime = Mathf.Repeat(breathingTime + dt * 2.5f, 2f * Mathf.PI);
        float breath = Mathf.Sin(breathingTime) * (1f - movement) * (1f - airborne);
        float phase = cycle * 2f * Mathf.PI;
        float bob = (0.5f - 0.5f * Mathf.Cos(phase * 2f)) * Mathf.Lerp(0.018f, 0.037f, running);
        bob *= Mathf.Lerp(1f, 0.35f, sneaking);
        model.localPosition = restPosition + Vector3.up * (bob * movement * (1f - airborne) - landing * 0.045f - sneaking * 0.025f);

        float lean = Mathf.Lerp(3f, 12f, running) * movement;
        float spinePitch = Mathf.Lerp(lean, Mathf.Lerp(4f, 11f, rise), airborne) +
            landing * 8f + breath * 1.7f + sneaking * 21f;
        spine.Pitch(spinePitch);
        // Cancel the torso tilt at the head so the eyes stay forward while sneaking.
        float normalHeadPitch = -lean * 0.45f - landing * 4f - breath;
        head.Pitch(Mathf.Lerp(normalHeadPitch, -spinePitch, sneaking));

        for (int side = 0; side < 2; side++)
        {
            float step = phase + side * Mathf.PI;
            float stride = Mathf.Cos(step) * movement;
            float kneeLift = Mathf.Max(0f, -Mathf.Sin(step)) * movement;
            float thigh = Mathf.Lerp(-stride * Mathf.Lerp(23f, 36f, running),
                side == 0 ? Mathf.Lerp(-17f, -38f, rise) : Mathf.Lerp(-8f, -23f, rise), airborne);
            float shin = Mathf.Lerp(kneeLift * Mathf.Lerp(35f, 66f, running),
                side == 0 ? Mathf.Lerp(27f, 56f, rise) : Mathf.Lerp(21f, 43f, rise), airborne);
            thigh -= landing * 13f;
            shin += landing * 25f;
            thigh -= sneaking * 12f;
            shin += sneaking * 24f;
            thighs[side].Pitch(thigh);
            shins[side].Pitch(shin);
            feet[side].Pitch(-(thigh + shin) * Mathf.Lerp(0.85f, 0.35f, airborne));

            upperArms[side].Pitch(Mathf.Lerp(stride * Mathf.Lerp(18f, 32f, running) * Mathf.Lerp(1f, 0.45f, sneaking),
                Mathf.Lerp(-12f, -33f, rise), airborne) - landing * 11f + breath * 1.5f);
            forearms[side].Pitch(-Mathf.Lerp(movement * Mathf.Lerp(9f, 40f, running),
                Mathf.Lerp(20f, 47f, rise), airborne));
        }

        if (grounded) PlantFeet(controller);
    }

    private void PlantFeet(CharacterController controller)
    {
        Bounds capsule = controller.bounds;
        float probeRange = controller.stepOffset + controller.skinWidth;
        float highestOrigin = capsule.min.y + probeRange;
        float minimumNormal = Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad);
        float correction = float.NegativeInfinity;

        foreach (var sole in soles)
        {
            if (!sole.TryGetContactPoint(out Vector3 point)) continue;

            Vector3 origin = new Vector3(point.x, highestOrigin, point.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, floorHits, probeRange * 2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float floor = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = floorHits[i];
                if (hit.normal.y < minimumNormal || hit.transform.IsChildOf(controller.transform)) continue;
                floor = Mathf.Max(floor, hit.point.y);
            }

            correction = Mathf.Max(correction, floor - point.y);
        }

        // Align the lower supporting sole on level ground and keep both soles above steps.
        if (!float.IsNegativeInfinity(correction))
            model.position += Vector3.up * Mathf.Clamp(correction, -probeRange, probeRange);
    }
}
