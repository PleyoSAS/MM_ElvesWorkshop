using UnityEngine;

/// <summary>
/// 2-4 screens (ring, gift socle): while Santa's intro, the villain (alien), the golden Santa or the vacuum tube over the
/// socle is on stage, every screen camera smoothly rises and turns / dives toward it (clear view over the machines),
/// then goes back to its game pose.
/// </summary>
public partial class ElfGame
{
    [Header("Camera focus (2-4 screens)")]
    [SerializeField] bool _cameraFocus = true;
    [Tooltip("Metres the camera rises while it looks at the event (steeper dive over the machines).")]
    [SerializeField] float _focusRise = 5f;
    [Tooltip("Seconds to turn toward the event (and back).")]
    [SerializeField] float _focusSeconds = 1.2f;
    [Tooltip("0: keeps its own direction, 1: looks right at the event.")]
    [SerializeField, Range(0f, 1f)] float _focusAim = 0.85f;
    [Tooltip("Most degrees the camera turns away from its game direction (the line stays in view).")]
    [SerializeField] float _focusMaxTurn = 35f;
    [Tooltip("Metres the cameras step back during the golden gifts (chimney) event, so the belt is not cropped.")]
    [SerializeField] float _chimneyPullBack = 0f;
    [Tooltip("Degrees the cameras widen their view during the golden gifts (chimney) event (the whole belt in the picture, without stepping back through the walls).")]
    [SerializeField] float _chimneyWiden = 10f;
    readonly System.Collections.Generic.Dictionary<Camera, float> _baseFov = new System.Collections.Generic.Dictionary<Camera, float>();
    bool _fovWidened;

    /// <summary>Wider view while the golden gifts fly (eased like the focus); the cameras' own field of view otherwise.</summary>
    void ApplyFocusFov()
    {
        foreach (Camera cam in _cameras)
        {
            if (cam == null) continue;
            if (!_baseFov.TryGetValue(cam, out float fov)) _baseFov[cam] = fov = cam.fieldOfView;
            if (_pullK > 0f) cam.fieldOfView = fov + _chimneyWiden * Mathf.SmoothStep(0f, 1f, _pullK);
            else if (_fovWidened) cam.fieldOfView = fov; // back once (never touches the ceremony view)
        }
        _fovWidened = _pullK > 0f;
    }

    float _focusK, _pullK;
    Vector3 _focusPoint;
    Vector3? _introFocus;

    /// <summary>Santa's intro with 2-3 screens: a camera whose neighbour quarter of the ring is free (no screen, so no
    /// machines in front of the socle) watches from there, then travels sideways along the ring to its own view.
    /// 0: no free neighbour (it turns toward the socle instead, FocusPose).</summary>
    float IntroCamOffset(int screen)
    {
        if (!_cameraFocus || _giftPile == null || _screens.Count < 2 || _screens.Count > 3) return 0f;
        float quarter = (4f * ElfPath.SCREEN + 6f) / 4f;
        int n = _screens.Count, q = Quarter(screen);
        System.Func<int, bool> used = k => { for (int i = 0; i < n; i++) if (Quarter(i) == ((k % 4) + 4) % 4) return true; return false; };
        if (!used(q + 1)) return quarter;  // the quarter after it is free
        if (!used(q - 1)) return -quarter; // the quarter before it is free
        return 0f;
    }
    float _introCamK;
    float IntroCamBlend => Mathf.SmoothStep(0f, 1f, _introCamK);

    /// <summary>Travels the intro cameras to (on) or back from (off) their free quarter.</summary>
    System.Collections.IEnumerator IntroCamTravel(bool on, float seconds)
    {
        float from = _introCamK, to = on ? 1f : 0f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, seconds)) { _introCamK = Mathf.Lerp(from, to, t); yield return null; }
        _introCamK = to;
    }

    bool FocusAllowed => _cameraFocus && _screens.Count > 1 && _giftPile != null;

    void UpdateCameraFocus(float dt)
    {
        Vector3? target = null;
        if (FocusAllowed)
        {
            if (_introFocus.HasValue) target = _introFocus;
            else if (_chimneyFocus.HasValue) target = Vector3.Lerp(_giftPile.position, _chimneyFocus.Value, 0.35f); // golden gifts: between the socle and the chimney (line and chimney both in view)
            // No focus on the Santa walker: on the ring map Santa only comes through his chimney (the walker waits outside;
            // looking at him while the chimney goes back up turned the cameras away for nothing).
            else if (_darkSantaActive && _santaWalker != null && _santaWalker.gameObject.activeInHierarchy && _santaWalker.Shown) target = _santaWalker.transform.position + Vector3.up * _santaWalker.Height * 0.5f;
            else if (_vacuumBusy && _tubes.Count > 0) target = _giftPile.position + Vector3.up * 2f;
        }
        if (target.HasValue) _focusPoint = Vector3.Lerp(_focusK <= 0f ? target.Value : _focusPoint, target.Value, Mathf.Clamp01(dt * 4f));
        _focusK = Mathf.MoveTowards(_focusK, target.HasValue ? 1f : 0f, dt / Mathf.Max(0.05f, _focusSeconds));
        _pullK = Mathf.MoveTowards(_pullK, FocusAllowed && _chimneyFocus.HasValue ? 1f : 0f, dt / Mathf.Max(0.05f, _focusSeconds));
        ApplyFocusFov();
    }

    /// <summary>The game pose, moved toward the focus pose (higher, looking at the event) by the current blend.</summary>
    Pose FocusPose(Pose game)
    {
        if (_focusK <= 0f) return game;
        float k = Mathf.SmoothStep(0f, 1f, _focusK);
        Vector3 position = game.position + Vector3.up * _focusRise * k;
        // Golden gifts event: also steps back, so the whole belt stays in the picture.
        Vector3 back = game.rotation * Vector3.forward;
        back.y = 0f;
        if (back.sqrMagnitude > 0.001f) position -= back.normalized * _chimneyPullBack * Mathf.SmoothStep(0f, 1f, _pullK); // eased in and out (no jump)
        Vector3 toEvent = _focusPoint - position;
        Quaternion look = toEvent.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toEvent) : game.rotation;
        // Never turned away from the line: at most _focusMaxTurn degrees from the game direction.
        Quaternion aimed = Quaternion.RotateTowards(game.rotation, Quaternion.Slerp(game.rotation, look, _focusAim), _focusMaxTurn);
        Quaternion rotation = Quaternion.Slerp(game.rotation, aimed, k);
        // A slerp mixing yaw and pitch tilts the horizon: keep only the direction, with the game pose's own roll.
        float roll = Mathf.DeltaAngle(0f, game.rotation.eulerAngles.z);
        rotation = Quaternion.LookRotation(rotation * Vector3.forward, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
        return new Pose(position, rotation);
    }
}
