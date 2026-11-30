using System.Collections;
using UnityEngine;

/// <summary>
/// Villain sneak intervention, a few seconds before the first machine malfunction: the villain sneaks in from the right
/// edge of screen 1 (Mixamo "Sneak Walk", no tube), stops in the corner, points at the gifts and schemes ("Pointing",
/// then "Plotting") with a comic bubble "These gifts will be mine!" and a gift, then sneaks back out. The other events do
/// not wait for him; his own villain event waits until he has left. Then his tube takes him behind the inner window on
/// the left, behind the players: he watches from there until his own event (he vanishes in a puff when it starts).
/// </summary>
public partial class ElfGame
{
    [Header("Event: villain sneak intervention (before the 1st malfunction)")]
    [SerializeField] bool _villainSneak = true;
    [Tooltip("Seconds before the 1st malfunction at which he sneaks in.")]
    [SerializeField] float _sneakLead = 11f;
    [Tooltip("Where he stops: viewport of screen 1 (x, y of his feet), between the Christmas tree and the belt.")]
    [SerializeField] Vector2 _sneakSpot = new Vector2(0.92f, 0.45f);
    [Tooltip("Sneak walk speed (metres per second, at his scale 1).")]
    [SerializeField] float _sneakSpeed = 1.1f;
    [SerializeField] float _sneakTalk = 7f;

    bool _sneakStarted, _sneakActive;
    bool _sneakOnStage; // the villain is seen sneaking (the top HUD fades out meanwhile)
    float _topAlpha = 1f;

    void UpdateSneak(float elapsed)
    {
        if (!_villainSneak || _sneakStarted || !_malfunctions || _malfunctionTimes == null || _malfunctionTimes.Length == 0) return;
        if (elapsed < _malfunctionTimes[0] - _sneakLead || DarkSantaBusy || MalfunctionActive || _darkSantaActive) return;
        _sneakStarted = true;
        if (_santaWalker == null && _workshop != null) _santaWalker = FindWalker(ElfSplineWalker.WalkerRole.Villain);
        if (_santaWalker == null || _cameras.Count == 0 || _cameras[0] == null) return;
        StartCoroutine(_giftPile != null ? SneakCeilingRoutine() : SneakRoutine()); // ring map: from the ceiling, over the gifts
    }

    IEnumerator SneakRoutine()
    {
        _sneakActive = true;
        ElfSplineWalker walker = _santaWalker;
        Transform g = walker.transform;
        Camera cam = _cameras[0];
        Vector3 savedPos = g.position;
        Quaternion savedRot = g.rotation;
        float floor = walker.Spline != null && walker.Spline.PointCount > 0 ? walker.Spline.Evaluate(0f).y : savedPos.y;
        // His path: the spline "SneakPath" next to his own path in the map (first point: off screen, last: where he
        // stops; editable in the scene), else from screen 1's viewport (_sneakSpot).
        ElfSpline path = SneakPath(walker);
        Vector3 spot = path != null ? path.Evaluate(1f) : OnFloor(cam, _sneakSpot, floor, savedPos);
        Vector3 outside = path != null ? path.Evaluate(0f) : OnFloor(cam, new Vector2(1.2f, _sneakSpot.y), floor, spot + cam.transform.right * 4f);
        float speed = _sneakSpeed * Mathf.Max(0.2f, g.lossyScale.y);

        // Sneaks in from the right edge.
        _sneakOnStage = true;
        g.position = outside;
        g.rotation = Quaternion.LookRotation(Flat(spot - outside));
        walker.ShowNow();
        walker.PlayState("SneakWalk", 0.1f);
        yield return path != null ? SneakAlong(g, path, false, speed) : SneakTo(g, outside, spot, speed);

        // Turns to the sleighs and points at them, then to the players and schemes; his bubble pops in.
        Quaternion face = Quaternion.LookRotation(Flat(cam.transform.position - spot));
        Vector3 sleighs = _giftPile != null ? _giftPile.position : spot - cam.transform.up;
        foreach (ElfStation st in _stations) if (st.Sleigh != null) { sleighs = st.Sleigh.position; break; }
        Quaternion point = Quaternion.LookRotation(Flat(sleighs - spot));
        walker.PlayState("Pointing", 0.3f);
        Sprite gift = ElfArt.Assets != null ? ElfArt.Assets.GiftIcon : null; // transparent gift (HUD tags)
        string text = ElfLoc.Get("VILLAIN_SNEAK");
        Quaternion from = g.rotation;
        bool plotting = false, laughed = false, spoke = false;
        for (float t = 0f; t < _sneakTalk; t += Time.deltaTime)
        {
            if (!spoke && t > 0.3f) { spoke = true; PlaySfx(_sounds.SneakVoice); } // "These gifts will be mine!" as his bubble pops in
            if (!laughed && t > SneakLaughAt) { laughed = true; PlaySfx(SneakLaugh()); } // then his evil laugh (once, higher)
            if (!plotting && t > 2.6f) { plotting = true; walker.PlayState("Plotting", 0.4f); from = g.rotation; }
            g.rotation = plotting ? Quaternion.Slerp(from, face, Mathf.SmoothStep(0f, 1f, (t - 2.6f) / 0.5f)) : Quaternion.Slerp(from, point, Mathf.SmoothStep(0f, 1f, t / 0.4f));
            float appear = Mathf.Min(Mathf.Clamp01((t - 0.3f) / 0.35f), Mathf.Clamp01((_sneakTalk - t) / 0.3f));
            ShowSneakBubble(text, gift, appear, g.position + Vector3.up * walker.Height);
            yield return null;
        }
        ShowSneakBubble(text, gift, 0f, g.position);

        // Sneaks back out.
        walker.PlayState("SneakWalk", 0.3f);
        from = g.rotation;
        Quaternion away = Quaternion.LookRotation(Flat(path != null ? path.Evaluate(0.95f) - spot : outside - spot));
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f) { g.rotation = Quaternion.Slerp(from, away, t); yield return null; }
        yield return path != null ? SneakAlong(g, path, true, speed) : SneakTo(g, spot, outside, speed);
        walker.HideNow();
        walker.PlayState("Idle", 0f);
        g.SetPositionAndRotation(savedPos, savedRot);
        _sneakOnStage = false;

        // His tube takes him behind the inner window on the left (behind the players): he watches, scheming.
        // (His own event waits until he is there: _sneakActive until then.)
        if (!WatchSpot(cam, floor, out Vector3 watch) || _darkSantaStarted) { _sneakActive = false; yield break; }
        yield return new WaitForSeconds(1.5f);
        _alienWatching = true;
        g.rotation = Quaternion.LookRotation(Flat(cam.transform.position - watch));
        yield return TubeAppear(walker, watch);
        _sneakActive = false;
        if (!_alienWatching) yield break;
        g.rotation = Quaternion.LookRotation(Flat(cam.transform.position - watch));
        walker.PlayState("Plotting", 0.4f);
    }

    /// <summary>Seconds into his talk when he laughs: after his voice line.</summary>
    float SneakLaughAt => 0.3f + (_sounds.SneakVoice != null && _sounds.SneakVoice.Clip != null ? _sounds.SneakVoice.Clip.length + 0.15f : 0f);

    /// <summary>Sounds > Sneak Laugh; without its own clip, the villain laugh at its volume and pitch.</summary>
    ElfSound SneakLaugh()
    {
        ElfSound s = _sounds.SneakLaugh;
        if (s == null) return _sounds.DarkSantaLaugh;
        if (s.Clip != null || _sounds.DarkSantaLaugh == null) return s;
        return new ElfSound { Clip = _sounds.DarkSantaLaugh.Clip, Volume = s.Volume, Pitch = s.Pitch, PitchVariation = s.PitchVariation };
    }

    bool _alienWatching;

    /// <summary>His own event starts: he leaves the window in a puff (the event brings him back its own way).</summary>
    void StopAlienWatching()
    {
        if (!_alienWatching || _santaWalker == null) return;
        _alienWatching = false;
        _santaWalker.DarkBurst();
        _santaWalker.HideNow();
        _santaWalker.PlayState("Idle", 0f);
    }

    /// <summary>Behind the inner window on the left of screen 1 (wall on the left of the room, behind the players): on
    /// the floor, where the camera ray through the window (_watchWindow, viewport) passes at his chest height, then a
    /// little further (_watchBehind), so he is seen through it.</summary>
    bool WatchSpot(Camera cam, float floor, out Vector3 spot)
    {
        spot = Vector3.zero;
        if (_santaWalker == null && _workshop != null) _santaWalker = FindWalker(ElfSplineWalker.WalkerRole.Villain);
        if (cam == null || _santaWalker == null) return false;
        Ray ray = cam.ViewportPointToRay(new Vector3(_watchWindow.x, _watchWindow.y, 0f));
        if (ray.direction.y > -1e-3f) return false;
        float chest = floor + _santaWalker.Height * 0.6f;
        float d = (chest - ray.origin.y) / ray.direction.y;
        if (d <= 0f) return false;
        spot = ray.origin + ray.direction * d + Flat(ray.direction) * _watchBehind;
        spot.y = floor;
        return true;
    }

    [Tooltip("Alien watching through the inner window on the left: the window centre (viewport of screen 1).")]
    [SerializeField] Vector2 _watchWindow = new Vector2(0.17f, 0.63f);
    [Tooltip("How far behind the point seen through the window (metres).")]
    [SerializeField] float _watchBehind = 1.5f;

    /// <summary>The spline "SneakPath" of his map: next to his own path (same parent), else anywhere in the workshop.</summary>
    ElfSpline SneakPath(ElfSplineWalker walker)
    {
        Transform parent = walker.Spline != null ? walker.Spline.transform.parent : walker.transform.parent;
        if (parent != null) foreach (ElfSpline s in parent.GetComponentsInChildren<ElfSpline>(true)) if (s.name == "SneakPath" && s.PointCount >= 2) return s;
        if (_workshop != null) foreach (ElfSpline s in _workshop.GetComponentsInChildren<ElfSpline>(true)) if (s.name == "SneakPath" && s.PointCount >= 2) return s;
        return null;
    }

    /// <summary>Along the spline (back: from its end to its start) at speed, facing the way he goes.</summary>
    IEnumerator SneakAlong(Transform g, ElfSpline path, bool back, float speed)
    {
        float length = Mathf.Max(0.01f, path.Length());
        for (float u = 0f; u < 1f; u += speed * Time.deltaTime / length)
        {
            float t = back ? 1f - u : u;
            Vector3 p = path.Evaluate(t);
            Vector3 ahead = Flat(path.Evaluate(Mathf.Clamp01(t + (back ? -0.02f : 0.02f))) - p);
            g.position = p;
            if (u < 0.98f) g.rotation = Quaternion.Slerp(g.rotation, Quaternion.LookRotation(ahead), Time.deltaTime * 8f);
            yield return null;
        }
        g.position = path.Evaluate(back ? 0f : 1f);
    }

    IEnumerator SneakTo(Transform g, Vector3 from, Vector3 to, float speed)
    {
        float seconds = Mathf.Max(0.3f, Vector3.Distance(from, to) / Mathf.Max(0.1f, speed));
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            g.position = Vector3.Lerp(from, to, t);
            yield return null;
        }
        g.position = to;
    }

    /// <summary>Bubble above his head on every screen whose camera sees him.</summary>
    void ShowSneakBubble(string text, Sprite icon, float appear, Vector3 head, float shiftX = 0f)
    {
        for (int i = 0; i < _huds.Count && i < _cameras.Count; i++)
        {
            Vector3 vp = _cameras[i] != null ? _cameras[i].WorldToViewportPoint(head) : new Vector3(-1f, -1f, -1f);
            bool seen = vp.z > 0f && vp.x > -0.05f && vp.x < 1.05f && vp.y > -0.05f && vp.y < 1.1f;
            _huds[i].SetVillainBubble(text, icon, seen ? appear : 0f, new Vector2(vp.x + shiftX, vp.y));
        }
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward; }

    /// <summary>Point of the floor (height y) under a viewport point of the camera (fallback when the ray misses it).</summary>
    static Vector3 OnFloor(Camera cam, Vector2 viewport, float y, Vector3 fallback)
    {
        Ray ray = cam.ViewportPointToRay(new Vector3(viewport.x, viewport.y, 0f));
        if (Mathf.Abs(ray.direction.y) < 1e-4f) return fallback;
        float d = (y - ray.origin.y) / ray.direction.y;
        return d > 0f ? ray.origin + ray.direction * d : fallback;
    }
}
