using UnityEngine;

/// <summary>Relaxed floating legs over the humanoid animation (the alien floating during his sneak on the ring map):
/// thighs a little forward, knees bent, one leg more than the other, slowly swaying, instead of standing straight.
/// Blended by Weight. Directions come from the character's upright axis and facing.</summary>
public class ElfFloatLegs : MonoBehaviour
{
    [Range(0f, 1f)] public float Weight;
    [Tooltip("Thigh forward (degrees): left, right.")]
    public Vector2 HipFlex = new Vector2(55f, 25f);
    [Tooltip("Knee bend (degrees): left, right.")]
    public Vector2 KneeBend = new Vector2(80f, 45f);
    [Tooltip("Thigh out to its side (degrees): left, right. Seen from the front, the knee goes out.")]
    public Vector2 Splay = new Vector2(20f, 7f);
    [Tooltip("Shin turned in toward the other leg (0: straight back, 1: as much in as back): left, right.")]
    public Vector2 ShinIn = new Vector2(0.9f, 0.35f);
    [Tooltip("Slow sway of the legs (degrees).")]
    public float Sway = 6f;
    Animator _anim;

    void Awake() { _anim = GetComponentInChildren<Animator>(); }

    void LateUpdate()
    {
        if (Weight <= 0f || _anim == null || !_anim.isHuman) return;
        Transform hips = B(HumanBodyBones.Hips), head = B(HumanBodyBones.Head) ?? B(HumanBodyBones.Neck);
        Transform lu = B(HumanBodyBones.LeftUpperLeg), ru = B(HumanBodyBones.RightUpperLeg);
        if (hips == null || head == null || lu == null || ru == null) return;
        Vector3 up = transform.up; // his upright axis (not hips to head: "Plotting" leans his body forward)
        Vector3 front = Vector3.ProjectOnPlane(transform.forward, up).normalized;
        if (front.sqrMagnitude < 1e-4f) return;
        Vector3 left = Vector3.ProjectOnPlane(lu.position - ru.position, up).normalized;
        float t = Time.time;
        Leg(lu, B(HumanBodyBones.LeftLowerLeg), B(HumanBodyBones.LeftFoot), up, front, left, HipFlex.x + Mathf.Sin(t * 1.7f) * Sway, KneeBend.x + Mathf.Sin(t * 1.7f + 0.8f) * Sway, Splay.x, ShinIn.x);
        Leg(ru, B(HumanBodyBones.RightLowerLeg), B(HumanBodyBones.RightFoot), up, front, -left, HipFlex.y + Mathf.Sin(t * 1.7f + 2.2f) * Sway, KneeBend.y + Mathf.Sin(t * 1.7f + 3f) * Sway, Splay.y, ShinIn.y);
    }

    Transform B(HumanBodyBones bone) => _anim.GetBoneTransform(bone);

    /// <summary>Thigh turned forward and to its side, then the shin bent back from the knee.</summary>
    void Leg(Transform upper, Transform lower, Transform foot, Vector3 up, Vector3 front, Vector3 side, float hip, float knee, float splay, float shinIn)
    {
        if (upper == null || lower == null) return;
        Vector3 thigh = lower.position - upper.position;
        if (thigh.sqrMagnitude < 1e-6f) return;
        Vector3 down = -up;
        Vector3 wantedThigh = (down * Mathf.Cos(hip * Mathf.Deg2Rad) + front * Mathf.Sin(hip * Mathf.Deg2Rad) + side * Mathf.Tan(splay * Mathf.Deg2Rad)).normalized;
        upper.rotation = Quaternion.FromToRotation(thigh.normalized, Vector3.Slerp(thigh.normalized, wantedThigh, Weight)) * upper.rotation;

        if (foot == null) return;
        Vector3 shin = foot.position - lower.position;
        if (shin.sqrMagnitude < 1e-6f) return;
        Vector3 d = (lower.position - upper.position).normalized; // the thigh as turned above
        Vector3 back = Vector3.ProjectOnPlane(-front - side * shinIn, d).normalized; // back, and in toward the other leg
        Vector3 wantedShin = (d * Mathf.Cos(knee * Mathf.Deg2Rad) + back * Mathf.Sin(knee * Mathf.Deg2Rad)).normalized;
        lower.rotation = Quaternion.FromToRotation(shin.normalized, Vector3.Slerp(shin.normalized, wantedShin, Weight)) * lower.rotation;
    }
}
