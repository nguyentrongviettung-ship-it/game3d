using UnityEngine;

// Blend a directional, right-arm reach over the existing walk/idle/jump pose.
internal sealed class A10PlayerReach
{
    readonly Transform upper, forearm, hand, avatar;
    float elapsed = 1;
    Vector3 target;
    public bool IsActive => elapsed < 0.65f;
    public Vector3 Target => target;
    public Transform RightHand => hand;

    A10PlayerReach(Transform avatar, Transform upper, Transform forearm, Transform hand)
    {
        this.avatar = avatar;
        this.upper = upper;
        this.forearm = forearm;
        this.hand = hand;
    }

    public static A10PlayerReach Create(Transform avatar, Transform model)
    {
        Transform upper = null, forearm = null, hand = null;
        foreach (var bone in model.GetComponentsInChildren<Transform>(true))
        {
            if (bone.name == "upper_arm.R") upper = bone;
            else if (bone.name == "forearm.R") forearm = bone;
            else if (bone.name == "hand.R" || bone.name == "wrist.R") hand = bone;
        }
        if (!hand && forearm && forearm.childCount > 0) hand = forearm.GetChild(0);
        return upper && forearm && hand ? new A10PlayerReach(avatar, upper, forearm, hand) : null;
    }

    public void Play(Vector3 worldPoint)
    {
        if (IsActive) return;
        target = worldPoint;
        elapsed = 0;
    }

    public void Apply(float dt)
    {
        if (!IsActive || !upper || !forearm || !hand) return;
        elapsed += dt;
        float weight = elapsed < 0.18f ? Mathf.SmoothStep(0, 1, elapsed / 0.18f)
            : 1 - Mathf.SmoothStep(0, 1, (elapsed - 0.36f) / 0.29f);
        if (weight <= 0) return;
        AimArm(target, weight);
    }

    public void AimArm(Vector3 point, float weight)
    {
        if (!upper || !forearm || !hand || weight <= 0) return;
        Vector3 shoulder = upper.position;
        float upperLength = Vector3.Distance(shoulder, forearm.position);
        float lowerLength = Vector3.Distance(forearm.position, hand.position);
        if (upperLength < 0.001f || lowerLength < 0.001f) return;
        Vector3 delta = point - shoulder;
        if (delta.sqrMagnitude < 0.0001f) return;
        Vector3 direction = delta.normalized;
        float minReach = Mathf.Abs(upperLength - lowerLength) + 0.002f;
        float maxReach = Mathf.Max(minReach, (upperLength + lowerLength) * 0.96f);
        float distance = Mathf.Clamp(delta.magnitude, minReach, maxReach);
        Vector3 endpoint = shoulder + direction * distance;
        Vector3 bend = Vector3.ProjectOnPlane(avatar.right * 0.4f - avatar.up, direction).normalized;
        if (bend.sqrMagnitude < 0.001f) bend = Vector3.ProjectOnPlane(avatar.forward, direction).normalized;
        float along = (upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2 * distance);
        float outward = Mathf.Sqrt(Mathf.Max(0, upperLength * upperLength - along * along));
        Vector3 elbow = shoulder + direction * along + bend * outward;

        Quaternion restUpper = upper.rotation;
        Quaternion desiredUpper = Quaternion.FromToRotation(forearm.position - shoulder, elbow - shoulder) * restUpper;
        upper.rotation = Quaternion.Slerp(restUpper, desiredUpper, weight);
        Quaternion restForearm = forearm.rotation;
        Quaternion desiredForearm = Quaternion.FromToRotation(hand.position - forearm.position,
            endpoint - forearm.position) * restForearm;
        forearm.rotation = Quaternion.Slerp(restForearm, desiredForearm, weight);
    }
}
