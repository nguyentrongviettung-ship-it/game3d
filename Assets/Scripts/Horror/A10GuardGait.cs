using System;
using UnityEngine;

// The imported characters have one continuous trouser mesh and separate shoe meshes.
internal sealed class A10GuardGait
{
    private sealed class Leg
    {
        public Transform Thigh;
        public Transform Shin;
        public Transform Foot;
        public Vector3 Ankle;
        public float SegmentLength;

        public void Pose(float forward, float lift, float bodyDrop)
        {
            float down = Thigh.localPosition.y - Ankle.y - lift - bodyDrop;
            float reach = Mathf.Clamp(Mathf.Sqrt(down * down + forward * forward),
                0.05f, SegmentLength * 2f);
            float centerAngle = Mathf.Atan2(-forward, down) * Mathf.Rad2Deg;
            float bend = Mathf.Acos(reach / (2f * SegmentLength)) * Mathf.Rad2Deg;
            Thigh.localRotation = Quaternion.Euler(centerAngle - bend, 0f, 0f);
            Shin.localRotation = Quaternion.Euler(bend * 2f, 0f, 0f);
            Foot.localRotation = Quaternion.Inverse(Thigh.localRotation * Shin.localRotation);
        }
    }

    private readonly Transform carrier;
    private readonly Leg[] legs;
    private readonly float restHeight;
    private readonly Mesh mesh;
    private float cycle;
    private float blend;
    private float running;
    private float idleTime;

    private A10GuardGait(Transform carrier, Leg[] legs, Mesh mesh)
    {
        this.carrier = carrier;
        this.legs = legs;
        this.mesh = mesh;
        restHeight = carrier.localPosition.y;
    }

    public static A10GuardGait Create(Transform root, Transform model, Transform lamp,
        string shoeName = "Giay da", bool alignSoles = true)
    {
        if (!model) return null;

        MeshRenderer trousers = null;
        var shoes = new MeshRenderer[2];
        var parts = model.GetComponentsInChildren<MeshRenderer>();
        foreach (var part in parts)
        {
            if (part.name.StartsWith("Quan dai", StringComparison.Ordinal)) trousers = part;
            if (part.name == shoeName + ".L") shoes[0] = part;
            if (part.name == shoeName + ".R") shoes[1] = part;
        }

        Mesh source = trousers ? trousers.GetComponent<MeshFilter>()?.sharedMesh : null;
        if (!source || !source.isReadable || !shoes[0] || !shoes[1])
        {
            Debug.LogWarning("A10 gait needs readable trousers and both shoe meshes.", root);
            return null;
        }

        Bounds pantsBounds = LocalBounds(root, trousers);
        var ankles = new Vector3[2];
        var sole = new float[2];
        for (int i = 0; i < shoes.Length; i++)
        {
            Bounds bounds = LocalBounds(root, shoes[i]);
            ankles[i] = new Vector3(bounds.center.x, bounds.max.y - 0.035f,
                Mathf.Lerp(bounds.center.z, bounds.min.z, 0.45f));
            sole[i] = bounds.min.y;
            foreach (var part in parts)
            {
                if (IsShoePart(part.name, shoeName, i == 0 ? ".L" : ".R"))
                    sole[i] = Mathf.Min(sole[i], LocalBounds(root, part).min.y);
            }
        }

        float hipHeight = Mathf.Lerp(Mathf.Max(ankles[0].y, ankles[1].y), pantsBounds.max.y, 0.8f);
        if (hipHeight - Mathf.Max(ankles[0].y, ankles[1].y) < 0.15f ||
            Mathf.Abs(ankles[0].x - ankles[1].x) < 0.06f)
        {
            Debug.LogWarning("A10 gait needs two feet aligned under the trousers.", root);
            return null;
        }

        var carrier = new GameObject("Locomotion rig").transform;
        carrier.SetParent(root, false);
        model.SetParent(carrier, model.parent != root);
        if (lamp) lamp.SetParent(carrier, true);

        var legs = new Leg[2];
        var bones = new Transform[5];
        bones[0] = carrier;
        for (int i = 0; i < legs.Length; i++)
        {
            Vector3 ankle = ankles[i];
            var thigh = new GameObject(i == 0 ? "Left thigh" : "Right thigh").transform;
            var shin = new GameObject(i == 0 ? "Left shin" : "Right shin").transform;
            float length = (hipHeight - ankle.y) * 0.5f;
            thigh.SetParent(carrier, false);
            thigh.localPosition = new Vector3(ankle.x, hipHeight, ankle.z);
            shin.SetParent(thigh, false);
            shin.localPosition = Vector3.down * length;
            // Keep each shoe and its details level while the shin bends.
            var foot = new GameObject(i == 0 ? "Left foot" : "Right foot").transform;
            foot.SetParent(shin, false);
            foot.localPosition = Vector3.down * length;
            foreach (var part in parts)
            {
                if (IsShoePart(part.name, shoeName, i == 0 ? ".L" : ".R"))
                    part.transform.SetParent(foot, true);
            }

            legs[i] = new Leg { Thigh = thigh, Shin = shin, Foot = foot, Ankle = ankle, SegmentLength = length };
            bones[1 + i * 2] = thigh;
            bones[2 + i * 2] = shin;
        }

        Mesh mesh = SkinTrousers(trousers, source, carrier, bones, legs, hipHeight, pantsBounds.max.y);
        // The model's sole can sit slightly below or above its source origin.
        if (alignSoles)
            carrier.localPosition = Vector3.up * -Mathf.Min(sole[0], sole[1]);
        return new A10GuardGait(carrier, legs, mesh);
    }

    public void Release() => UnityEngine.Object.Destroy(mesh);

    public void Update(float distance, float walkSpeed, float runSpeed, float deltaTime)
    {
        float speed = distance / deltaTime;
        float moving = Mathf.Clamp01(speed / Mathf.Max(0.1f, walkSpeed));
        blend = Mathf.MoveTowards(blend, moving, deltaTime * 9f);
        running = Mathf.MoveTowards(running, Mathf.InverseLerp(walkSpeed, runSpeed, speed), deltaTime * 6f);
        cycle = Mathf.Repeat(cycle + distance / Mathf.Lerp(1.05f, 2.1f, running), 1f);

        idleTime += deltaTime;
        float strideDrop = Mathf.Lerp(0.045f, 0.11f, running) * blend;
        float bob = (0.5f - 0.5f * Mathf.Cos(cycle * Mathf.PI * 4f)) * strideDrop * 0.48f;
        float idleDrop = (0.5f + 0.5f * Mathf.Sin(idleTime * 2f)) * 0.012f * (1f - blend);
        float bodyDrop = strideDrop - bob + idleDrop;
        carrier.localPosition = Vector3.up * (restHeight - bodyDrop);

        for (int i = 0; i < legs.Length; i++)
        {
            Leg leg = legs[i];
            float phase = Mathf.Repeat(cycle + i * 0.5f, 1f);
            float stance = Mathf.Lerp(0.62f, 0.49f, running);
            float swing = Mathf.InverseLerp(stance, 1f, phase);
            float reach = leg.SegmentLength * Mathf.Lerp(0.65f, 1.15f, running);
            float travel = phase < stance
                ? Mathf.Lerp(reach, -reach, phase / stance)
                : Mathf.Lerp(-reach, reach, Mathf.SmoothStep(0f, 1f, swing));
            float lift = Mathf.Sin(Mathf.PI * swing) * Mathf.Lerp(0.10f, 0.23f, running);
            leg.Pose(travel * blend, lift * blend, bodyDrop);
        }
    }

    private static bool IsShoePart(string name, string shoeName, string side) =>
        (name.StartsWith(shoeName, StringComparison.Ordinal) ||
         name.StartsWith("De giay", StringComparison.Ordinal) ||
         name.StartsWith("Day giay", StringComparison.Ordinal)) &&
        (name.EndsWith(side, StringComparison.Ordinal) || name.Contains(side + "."));

    private static Bounds LocalBounds(Transform root, MeshRenderer renderer)
    {
        Bounds bounds = renderer.localBounds;
        Matrix4x4 toRoot = root.worldToLocalMatrix * renderer.localToWorldMatrix;
        var result = new Bounds(toRoot.MultiplyPoint3x4(bounds.center), Vector3.zero);
        for (int corner = 0; corner < 8; corner++)
        {
            var offset = new Vector3((corner & 1) == 0 ? -1 : 1,
                (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
            result.Encapsulate(toRoot.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, offset)));
        }
        return result;
    }

    private static Mesh SkinTrousers(MeshRenderer trousers, Mesh source, Transform carrier,
        Transform[] bones, Leg[] legs, float hipHeight, float waistHeight)
    {
        var skinObject = new GameObject("Animated trousers");
        skinObject.transform.SetParent(trousers.transform, false);
        var skin = skinObject.AddComponent<SkinnedMeshRenderer>();
        Mesh mesh = UnityEngine.Object.Instantiate(source);
        mesh.name = "Animated trousers with runtime skin weights";
        var bindPoses = new Matrix4x4[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            bindPoses[i] = bones[i].worldToLocalMatrix * skin.transform.localToWorldMatrix;
        mesh.bindposes = bindPoses;

        Matrix4x4 toRig = carrier.worldToLocalMatrix * skin.transform.localToWorldMatrix;
        Vector3[] vertices = mesh.vertices;
        var weights = new BoneWeight[vertices.Length];
        float legSplit = (legs[0].Ankle.x + legs[1].Ankle.x) * 0.5f;
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 point = toRig.MultiplyPoint3x4(vertices[i]);
            int side = Mathf.Abs(point.x - legs[0].Ankle.x) <= Mathf.Abs(point.x - legs[1].Ankle.x) ? 0 : 1;
            Leg leg = legs[side];
            float knee = hipHeight - leg.SegmentLength;
            float lower = 1f - Mathf.InverseLerp(knee - 0.08f, knee + 0.08f, point.y);
            float hip = Mathf.InverseLerp(hipHeight - 0.1f, waistHeight - 0.02f, point.y);
            float seamWeight = 1f - Mathf.Clamp01(Mathf.Abs(point.x - legSplit) / 0.055f);
            hip = Mathf.Max(hip, seamWeight * Mathf.InverseLerp(knee, hipHeight, point.y));
            var first = (Bone: 0, Weight: hip);
            var second = (Bone: 1 + side * 2, Weight: (1f - hip) * (1f - lower));
            var third = (Bone: 2 + side * 2, Weight: (1f - hip) * lower);
            if (first.Weight < second.Weight) (first, second) = (second, first);
            if (second.Weight < third.Weight) (second, third) = (third, second);
            if (first.Weight < second.Weight) (first, second) = (second, first);
            weights[i] = new BoneWeight
            {
                boneIndex0 = first.Bone, weight0 = first.Weight,
                boneIndex1 = second.Bone, weight1 = second.Weight,
                boneIndex2 = third.Bone, weight2 = third.Weight
            };
        }

        mesh.boneWeights = weights;
        skin.bones = bones;
        skin.rootBone = carrier;
        skin.sharedMesh = mesh;
        skin.sharedMaterials = trousers.sharedMaterials;
        skin.shadowCastingMode = trousers.shadowCastingMode;
        skin.receiveShadows = trousers.receiveShadows;
        // The deforming mesh is small and needs to remain current as it enters the camera.
        skin.updateWhenOffscreen = true;
        trousers.enabled = false;
        skinObject.layer = trousers.gameObject.layer;
        return mesh;
    }
}
