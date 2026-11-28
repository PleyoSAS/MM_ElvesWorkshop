using UnityEngine;

/// <summary>Landing crouch over the humanoid animation: knees bent forward, hips lowered (feet stay on the button), back
/// kept straight (leaning it bowed the head and seemed to move the ears), then back up. Started by Land(); quick down, slower springy rise.</summary>
public class ElfLandBend : MonoBehaviour
{
    public float KneeAngle = 50f, Down = 0.07f, Up = 0.38f;
    Animator _anim;
    float _t = -1f;

    void Awake() { _anim = GetComponentInChildren<Animator>(); }

    public void Land(float strength = 1f) { _t = 0f; _strength = strength; }
    float _strength = 1f;

    void LateUpdate()
    {
        if (_t < 0f || _anim == null || !_anim.isHuman) return;
        _t += Time.deltaTime;
        float w = _t < Down ? Mathf.SmoothStep(0f, 1f, _t / Down) : 1f - Mathf.SmoothStep(0f, 1f, (_t - Down) / Up);
        if (_t > Down + Up) { _t = -1f; return; }
        float a = KneeAngle * w * _strength * Mathf.Deg2Rad;
        Transform hips = B(HumanBodyBones.Hips), head = B(HumanBodyBones.Head);
        Transform lUp = B(HumanBodyBones.LeftUpperLeg), rUp = B(HumanBodyBones.RightUpperLeg);
        Transform lLow = B(HumanBodyBones.LeftLowerLeg), rLow = B(HumanBodyBones.RightLowerLeg);
        Transform lFoot = B(HumanBodyBones.LeftFoot), rFoot = B(HumanBodyBones.RightFoot);
        if (hips == null || head == null || lUp == null || rUp == null || lLow == null || rLow == null || lFoot == null || rFoot == null) return;
        Vector3 up = transform.up;
        Vector3 left = Vector3.ProjectOnPlane(lUp.position - rUp.position, up).normalized;
        Vector3 front = Vector3.Cross(up, left);
        // Hips down by what the bent legs lose in height, so the feet stay where they were.
        float legs = Vector3.Distance(lUp.position, lLow.position) + Vector3.Distance(lLow.position, lFoot.position);
        hips.position -= up * legs * (1f - Mathf.Cos(a));
        // Thighs turn the knees forward, shins back by twice as much (feet under the hips), feet flat again.
        Quaternion knee = Quaternion.FromToRotation(-up, -up * Mathf.Cos(a) + front * Mathf.Sin(a));
        Quaternion back = Quaternion.Inverse(knee);
        foreach (Transform t in new[] { lUp, rUp }) t.rotation = knee * t.rotation;
        foreach (Transform t in new[] { lLow, rLow }) t.rotation = back * back * t.rotation;
        foreach (Transform t in new[] { lFoot, rFoot }) t.rotation = knee * t.rotation;
    }

    Transform B(HumanBodyBones bone) => _anim.GetBoneTransform(bone);
}
