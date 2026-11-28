using UnityEngine;

/// <summary>Spread-eagle pose over the humanoid animation (arms and legs wide apart, slowly flapping, hanging a little
/// under gravity), blended by Weight: the alien floating in its UFO beam like a burglar hanging over the gifts.
/// Directions come from the bones themselves (hips to head, left to right shoulder), whatever the model's axes.</summary>
public class ElfSpreadPose : MonoBehaviour
{
    [Range(0f, 1f)] public float Weight;
    public float ArmRaise = 0.45f, LegSpread = 1.1f, Flap = 0.2f, Droop = 0.45f, HeadLift = 60f;
    Animator _anim;

    void Awake() { _anim = GetComponentInChildren<Animator>(); }

    void LateUpdate()
    {
        if (Weight <= 0f || _anim == null || !_anim.isHuman) return;
        Transform hips = B(HumanBodyBones.Hips), head = B(HumanBodyBones.Head) ?? B(HumanBodyBones.Neck);
        Transform la = B(HumanBodyBones.LeftUpperArm), ra = B(HumanBodyBones.RightUpperArm);
        if (hips == null || head == null || la == null || ra == null) return;
        Vector3 up = (head.position - hips.position).normalized;
        Vector3 left = Vector3.ProjectOnPlane(la.position - ra.position, up).normalized;
        Vector3 front = Vector3.Cross(left, up);
        float t = Time.time;
        // Arms out to the sides (a little toward the head), legs apart (toward the feet).
        Spread(la, B(HumanBodyBones.LeftLowerArm), left, up, front, ArmRaise, Mathf.Sin(t * 3.1f));
        Spread(ra, B(HumanBodyBones.RightLowerArm), -left, up, front, ArmRaise, Mathf.Sin(t * 3.1f + 1.3f));
        float legLift = -1f / Mathf.Max(0.1f, LegSpread);
        Spread(B(HumanBodyBones.LeftUpperLeg), B(HumanBodyBones.LeftLowerLeg), left, up, front, legLift, Mathf.Sin(t * 2.3f + 0.6f));
        Spread(B(HumanBodyBones.RightUpperLeg), B(HumanBodyBones.RightLowerLeg), -left, up, front, legLift, Mathf.Sin(t * 2.3f + 2.1f));

        // Head raised: the face (looking at the ground when he lies face down) turns toward where his head points,
        // half on the neck, half on the head.
        Vector3 face = Vector3.Cross(up, left);
        Vector3 axis = Vector3.Cross(face, up);
        if (axis.sqrMagnitude < 1e-6f) return;
        Transform neck = B(HumanBodyBones.Neck);
        float angle = HeadLift * Weight * (neck != null && neck != head ? 0.5f : 1f);
        Quaternion lift = Quaternion.AngleAxis(angle, axis.normalized);
        if (neck != null && neck != head) neck.rotation = lift * neck.rotation;
        head.rotation = lift * head.rotation;
    }

    Transform B(HumanBodyBones bone) => _anim.GetBoneTransform(bone);

    /// <summary>Turns a limb (upper bone toward its child) toward its side: side + toward the head * lift, flapping
    /// front/back, hanging a little.</summary>
    void Spread(Transform upper, Transform lower, Vector3 side, Vector3 up, Vector3 front, float lift, float flap)
    {
        if (upper == null || lower == null) return;
        Vector3 current = lower.position - upper.position;
        if (current.sqrMagnitude < 1e-6f) return;
        Vector3 wanted = (side + up * lift + front * flap * Flap + Vector3.down * Droop).normalized;
        Quaternion turn = Quaternion.FromToRotation(current.normalized, Vector3.Slerp(current.normalized, wanted, Weight));
        upper.rotation = turn * upper.rotation;
    }
}
