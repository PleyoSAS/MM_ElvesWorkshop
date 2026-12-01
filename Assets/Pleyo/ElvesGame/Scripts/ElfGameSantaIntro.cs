using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 2-4 screens (gift socle), between the tutorial and the countdown: a chimney (Fireplace_pipe_001) comes down from the
/// ceiling over the socle, Santa drops out of it onto the socle ("Ho ho ho!"), waves, and a speech bubble over the
/// belt asks the elves for help. After _santaIntroSpeech seconds he goes back up the chimney, the bubble sucked away
/// with him. One Santa per screen, each facing its camera and seen only by it.
/// </summary>
public partial class ElfGame
{
    [Header("Santa intro (2-4 screens)")]
    [SerializeField] bool _santaIntro = true;
    [Tooltip("Seconds the bubble stays (the intro lasts about 4.5 s more).")]
    [SerializeField] float _santaIntroSpeech = 5f;
    [SerializeField] GameObject _chimneyPrefab;
    [Tooltip("Wave then idle (Animation/SantaIntro.controller).")]
    [SerializeField] RuntimeAnimatorController _santaIntroController;

    bool _santaIntroStarted;
    readonly List<Transform> _introSantas = new List<Transform>();
    readonly List<Renderer[]> _introRenderers = new List<Renderer[]>();

    float SantaIntroSeconds => _santaIntro && (_giftPile != null || SantaPoint("Santa Intro Spot") != null) ? _santaIntroSpeech + 6.4f : 0f;

    /// <summary>Scene point under the workshop (1-screen map: where Santa lands for the intro / the ceremony).</summary>
    Transform SantaPoint(string name) { return _workshop != null ? _workshop.transform.Find(name) : null; }

    void StartSantaIntro()
    {
        if (_santaIntroStarted) return;
        _santaIntroStarted = true;
        ElfSplineWalker source = FindWalker(ElfSplineWalker.WalkerRole.Santa);
        if (source != null) StartCoroutine(SantaIntroRoutine(source.gameObject));
    }

    IEnumerator SantaIntroRoutine(GameObject source)
    {
        Transform introPoint = SantaPoint("Santa Intro Spot");
        Vector3 top = _giftPile != null ? _giftPile.position : introPoint.position; // socle, else the 1-screen point
        _dimCentre = top;
        _introFocus = top + Vector3.up * 2.5f; // 2-4 screens: the cameras turn toward the socle (ElfGameCameraFocus)
        StartCoroutine(IntroCamTravel(true, 1.6f)); // 2-3 screens: cameras travel to a free quarter of the ring
        float introHeight = 2f;
        // One Santa per screen, facing its camera.
        for (int i = 0; i < _cameras.Count; i++)
        {
            GameObject santa = Instantiate(source, _world, true);
            santa.name = "IntroSanta " + (i + 1);
            foreach (ElfSplineWalker w in santa.GetComponentsInChildren<ElfSplineWalker>()) Destroy(w);
            Animator animator = santa.GetComponentInChildren<Animator>();
            if (animator != null && _santaIntroController != null) animator.runtimeAnimatorController = _santaIntroController;
            Vector3 eyeI = i < _viewS.Count ? GamePose(_viewS[i] + IntroCamOffset(i)).position : _cameras[i].transform.position; // where its camera watches the intro from
            Vector3 look = eyeI - top;
            look.y = 0f;
            santa.transform.rotation = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.back);
            santa.SetActive(true); // measured active (the source may be hidden)
            if (i == 0) introHeight = Mathf.Max(1f, ElfArt.GetBounds(santa).size.y);
            santa.SetActive(false);
            _introSantas.Add(santa.transform);
            _introRenderers.Add(santa.GetComponentsInChildren<Renderer>(true));
        }
        if (_introSantas.Count == 0) yield break;
        SetBackgroundSantas(false); // the background Santa leaves while this one talks
        RenderPipelineManager.beginCameraRendering += ShowOwnSanta;
        foreach (Transform s in _introSantas) s.localScale *= SANTA_INTRO_SCALE; // a little bigger than the ring's Santa
        Vector3 baseScale = _introSantas[0].localScale;
        float h = introHeight * SANTA_INTRO_SCALE;
        float mouth = top.y + h + 1f, ceiling = top.y + h + 20f;
        DimLightsForSanta(true);

        // The chimney comes down through the roof, white end down.
        Transform chimney = new GameObject("SantaChimney").transform;
        chimney.SetParent(_world, false);
        if (_chimneyPrefab != null)
        {
            GameObject model = ElfArt.Fit(_chimneyPrefab, chimney, Mathf.Max(2.2f, h * 0.55f) * _chimneySize, true);
            model.transform.localRotation = Quaternion.Euler(180f, 0f, 0f) * model.transform.localRotation;
            Bounds mb = ElfArt.GetBounds(model);
            model.transform.position += Vector3.up * (chimney.position.y - mb.min.y); // its bottom back on the pivot
        }
        RoofBreak(new Vector3(top.x, top.y + h + 9f, top.z), 2f);
        Vector3 up = new Vector3(top.x, ceiling, top.z), down = new Vector3(top.x, mouth, top.z);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.4f) { chimney.position = Vector3.Lerp(up, down, Mathf.SmoothStep(0f, 1f, t)); yield return null; }
        chimney.position = down;

        // Santa drops out of it (the chimney bulges, cartoon, smoke puffs): "Ho ho ho!", then waves.
        ElfSound laugh = _sounds.SantaLaugh != null && _sounds.SantaLaugh.Clip != null ? _sounds.SantaLaugh
            : new ElfSound { Clip = _sounds.DarkSantaLaugh.Clip, Volume = _sounds.DarkSantaLaugh.Volume, Pitch = 1f, PitchVariation = 0f };
        PlaySfx(laugh);
        StartCoroutine(ChimneyBulge(chimney));
        ChimneySmoke(down, h);
        foreach (Transform s in _introSantas) s.gameObject.SetActive(true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
        {
            float k = t * t;
            foreach (Transform s in _introSantas) { s.position = Vector3.Lerp(down, top, k); s.localScale = baseScale * Mathf.Lerp(0.6f, 1f, Mathf.Sqrt(t)); }
            yield return null;
        }
        foreach (Transform s in _introSantas) { s.position = top; s.localScale = baseScale; }
        foreach (Transform s in _introSantas) SantaSpot(s, h);
        ElfArt.Sparkle(top + Vector3.up * 0.5f, ElfArt.Gold);

        // Speech bubble while he waves.
        Sprite gift = ElfArt.Assets != null ? ElfArt.Assets.GiftIcon : null; // transparent gift render (no background)
        Sprite[] steps = ElfIcons.ToySteps();
        if (gift == null && steps.Length > 3) gift = steps[3];
        string text = ElfLoc.Get("SANTA_HELP");
        PlaySfx(_sounds.SantaHelpVoice);
        for (float t = 0f; t < _santaIntroSpeech; t += Time.deltaTime)
        {
            for (int i = 0; i < _huds.Count; i++) _huds[i].SetSpeech(text, gift, Mathf.Clamp01(t / 0.45f), 0f, Vector2.zero);
            yield return null;
        }

        // Back up the chimney in a cloud of smoke (hides him), the bubble sucked away with him; the chimney bulges.
        StartCoroutine(IntroCamTravel(false, 2.8f)); // travelling back to their own views while he leaves
        ChimneySmoke(top + Vector3.up * (h * 0.4f), h);
        bool bulged = false;
        Vector3 inside = down + Vector3.up * (h * 0.8f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.8f)
        {
            float k = t * t;
            if (!bulged && t > 0.55f) { bulged = true; StartCoroutine(ChimneyBulge(chimney)); }
            foreach (Transform s in _introSantas) { s.position = Vector3.Lerp(top, inside, k); s.localScale = baseScale * Mathf.Lerp(1f, 0.5f, k); }
            for (int i = 0; i < _huds.Count; i++)
            {
                Camera cam = _cameras[Mathf.Min(i, _cameras.Count - 1)];
                Vector3 vp = cam.WorldToViewportPoint(down);
                _huds[i].SetSpeech(text, gift, 1f, t, new Vector2(vp.x, vp.y));
            }
            yield return null;
        }
        for (int i = 0; i < _huds.Count; i++) _huds[i].SetSpeech(text, gift, 0f, 1f, Vector2.zero);
        RenderPipelineManager.beginCameraRendering -= ShowOwnSanta;
        foreach (Transform s in _introSantas) if (s != null) Destroy(s.gameObject);
        _introSantas.Clear();
        _introRenderers.Clear();
        _introFocus = null; // cameras back to their game pose
        yield return new WaitForSeconds(0.3f);
        DimLightsForSanta(false);
        SetBackgroundSantas(true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f) { chimney.position = Vector3.Lerp(down, up, Mathf.SmoothStep(0f, 1f, t)); yield return null; }
        Destroy(chimney.gameObject);
    }

    const float SANTA_INTRO_SCALE = 1.3f;

    /// <summary>The Santas standing in the background (decor Santa with its idle; the event Santa while waiting) leave in
    /// a puff of smoke while another Santa is on stage (intro, ceremony, golden event), and come back after.
    /// keepWalker: the event Santa himself is the one on stage.</summary>
    /// <summary>Warm spot light on Santa (lit like on the socle: the 1-screen spot is in the dark), from the front.</summary>
    void SantaSpot(Transform santa, float h)
    {
        Light l = new GameObject("SantaSpot").AddComponent<Light>();
        l.transform.SetParent(santa, true);
        l.transform.position = santa.position + Vector3.up * (h + 3.5f) + santa.forward * 3f;
        l.transform.LookAt(santa.position + Vector3.up * h * 0.55f);
        l.type = LightType.Spot;
        l.color = new Color(1f, 0.93f, 0.82f);
        l.range = h + 12f;
        l.spotAngle = 45f;
        l.innerSpotAngle = 25f;
        l.intensity = 22f; // (45 burnt his face white)
        l.shadows = LightShadows.None;
        // And one straight above him (top light, like the socle spot).
        Light top = new GameObject("SantaTopLight").AddComponent<Light>();
        top.transform.SetParent(santa, true);
        // Under the chimney mouth and a little in front (the chimney above must not be lit).
        top.transform.position = santa.position + Vector3.up * (h + 0.4f) + santa.forward * 1.3f;
        top.transform.LookAt(santa.position + Vector3.up * h * 0.25f); // his body, not his face right under it
        top.type = LightType.Spot;
        top.color = new Color(1f, 0.95f, 0.85f);
        top.range = h + 10f;
        top.spotAngle = 40f;
        top.innerSpotAngle = 20f;
        top.intensity = 16f;
        top.shadows = LightShadows.None;
    }

    void SetBackgroundSantas(bool visible, bool keepWalker = false)
    {
        if (_workshop == null) return;
        foreach (Animator an in _workshop.GetComponentsInChildren<Animator>(true))
        {
            ElfSplineWalker walker = an.GetComponent<ElfSplineWalker>();
            bool decor = an.runtimeAnimatorController != null && an.runtimeAnimatorController.name == "SantaIdle";
            bool waitingSanta = walker != null && walker.Role == ElfSplineWalker.WalkerRole.Santa && !keepWalker;
            if (waitingSanta && visible && _giftPile != null) continue; // ring map: Santa only comes through his chimney (no waiting Santa)
            if (!decor && !waitingSanta) continue;
            if (decor && keepWalker && DecorLeavePath(an) != null && an.gameObject.activeSelf != visible)
            {
                // Santa's event: the decor Santa walks out of view along his spline (and back in afterwards).
                if (_decorWalk != null) StopCoroutine(_decorWalk);
                _decorWalk = StartCoroutine(DecorSantaWalk(an, DecorLeavePath(an), !visible));
                continue;
            }
            if (an.gameObject.activeSelf == visible) continue;
            // The decor Santa (seen through the window) just shows / hides: smoke there would distract.
            Bounds b = ElfArt.GetBounds(an.gameObject);
            if (!visible && !decor) ChimneySmoke(b.center, Mathf.Max(1f, b.size.y));
            an.gameObject.SetActive(visible);
            if (visible && !decor) ChimneySmoke(ElfArt.GetBounds(an.gameObject).center, Mathf.Max(1f, ElfArt.GetBounds(an.gameObject).size.y));
        }
    }

    Coroutine _decorWalk;
    Vector3? _decorHome;
    Quaternion _decorHomeRot;
    RuntimeAnimatorController _decorIdle;

    /// <summary>The spline "SantaLeavePath" next to the decor Santa (same parent): first point where he stands, last
    /// out of view.</summary>
    static ElfSpline DecorLeavePath(Animator decor)
    {
        Transform parent = decor.transform.parent;
        if (parent == null) return null;
        foreach (ElfSpline s in parent.GetComponentsInChildren<ElfSpline>(true)) if (s.name == "SantaLeavePath" && s.PointCount >= 2) return s;
        return null;
    }

    /// <summary>Seconds the decor Santa takes to walk out along his spline (0: none).</summary>
    float _decorLeaveSeconds = -1f;
    float DecorLeaveSeconds()
    {
        if (_decorLeaveSeconds >= 0f) return _decorLeaveSeconds;
        if (_workshop == null) return 0f;
        _decorLeaveSeconds = 0f;
        foreach (Animator an in _workshop.GetComponentsInChildren<Animator>(true))
        {
            if (an.runtimeAnimatorController == null || an.runtimeAnimatorController.name != "SantaIdle") continue;
            ElfSpline path = DecorLeavePath(an);
            if (path != null) return _decorLeaveSeconds = path.Length() / (1.4f * Mathf.Max(0.2f, an.transform.lossyScale.y)) + 0.3f;
        }
        return 0f;
    }

    /// <summary>The decor Santa walks along his spline out of view (leave) or back to his place, with the walk of the
    /// Santa event's walker (its controller, bool "Walking").</summary>
    IEnumerator DecorSantaWalk(Animator an, ElfSpline path, bool leave)
    {
        Transform s = an.transform;
        if (_decorHome == null) { _decorHome = s.position; _decorHomeRot = s.rotation; _decorIdle = an.runtimeAnimatorController; }
        ElfSplineWalker walker = FindWalker(ElfSplineWalker.WalkerRole.Santa);
        Animator walkerAnimator = walker != null ? walker.GetComponentInChildren<Animator>(true) : null;
        RuntimeAnimatorController walk = walkerAnimator != null ? walkerAnimator.runtimeAnimatorController : null;
        bool rootMotion = an.applyRootMotion;
        an.gameObject.SetActive(true);
        an.applyRootMotion = false;
        if (walk != null) { an.runtimeAnimatorController = walk; an.SetBool("Walking", true); }
        float length = Mathf.Max(0.01f, path.Length());
        float speed = 1.4f * Mathf.Max(0.2f, s.lossyScale.y);
        for (float u = 0f; u < 1f; u += speed * Time.deltaTime / length)
        {
            float t = leave ? u : 1f - u;
            Vector3 p = path.Evaluate(t);
            Vector3 ahead = Flat(path.Evaluate(Mathf.Clamp01(t + (leave ? 0.02f : -0.02f))) - p);
            s.position = p;
            s.rotation = Quaternion.Slerp(s.rotation, Quaternion.LookRotation(ahead), Time.deltaTime * 6f);
            yield return null;
        }
        if (!leave)
        {
            // Back at his place: turns as he was and idles.
            Quaternion from = s.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f) { s.rotation = Quaternion.Slerp(from, _decorHomeRot, t); yield return null; }
        }
        an.runtimeAnimatorController = _decorIdle;
        an.applyRootMotion = rootMotion;
        s.SetPositionAndRotation(_decorHome.Value, _decorHomeRot);
        if (leave) an.gameObject.SetActive(false);
        _decorWalk = null;
    }

    [Tooltip("Santa's dance at the ceremony (Animation/SantaCelebrate.controller).")]
    [SerializeField] RuntimeAnimatorController _santaCelebrateController;

    /// <summary>Ceremony (2-4 screens): Santa comes down his chimney again next to the socle (lights dimmed, smoke),
    /// the lights come back, a bubble thanks the elves and he dances until the end of the game (seen by every screen:
    /// the ceremony view is the same everywhere).</summary>
    IEnumerator CeremonySanta()
    {
        ElfSplineWalker source = FindWalker(ElfSplineWalker.WalkerRole.Santa);
        Transform point = SantaPoint("Santa Ceremony Spot");
        if (source == null || (_giftPile == null && point == null) || _cameras.Count == 0) yield break;
        Vector3 eye = _cameras[0].transform.position, centre = _giftPile != null ? _giftPile.position : point.position;
        Vector3 dir = eye - centre;
        dir.y = 0f;
        dir.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
        Vector3 spot = centre + right * (_pileRadius + 2.4f) - dir * 0.5f; // beside the socle, a little behind its front
        spot.y = ElfPath.At(0f).position.y;
        if (point != null) spot = point.position; // placed in the scene (1-screen map)
        else if (_giftPile != null) spot = _ceremonySantaSpot; // end of the elves' arc (no overlap)
        _dimCentre = spot;
        GameObject santa = Instantiate(source.gameObject, _world, true);
        santa.name = "CeremonySanta";
        foreach (ElfSplineWalker w in santa.GetComponentsInChildren<ElfSplineWalker>()) Destroy(w);
        Animator animator = santa.GetComponentInChildren<Animator>();
        if (animator != null && _santaCelebrateController != null) animator.runtimeAnimatorController = _santaCelebrateController;
        Transform s = santa.transform;
        s.localScale *= SANTA_INTRO_SCALE * (_giftPile != null ? _ceremonyScale : 1f); // same shrink as the elves' row
        Vector3 baseScale = s.localScale;
        Vector3 look = eye - spot;
        look.y = 0f;
        s.rotation = Quaternion.LookRotation(look);
        santa.SetActive(false);
        float h = Mathf.Max(1f, ElfArt.GetBounds(source.gameObject).size.y) * SANTA_INTRO_SCALE;
        float mouth = spot.y + h + 1f, ceiling = spot.y + h + 20f;
        SetBackgroundSantas(false); // ceremony: he stays until the end, the background one is gone

        DimLightsForSanta(true);
        Transform chimney = new GameObject("SantaChimney").transform;
        chimney.SetParent(_world, false);
        if (_chimneyPrefab != null)
        {
            GameObject model = ElfArt.Fit(_chimneyPrefab, chimney, Mathf.Max(2.2f, h * 0.55f) * _chimneySize, true);
            model.transform.localRotation = Quaternion.Euler(180f, 0f, 0f) * model.transform.localRotation;
            Bounds mb = ElfArt.GetBounds(model);
            model.transform.position += Vector3.up * (chimney.position.y - mb.min.y);
        }
        Vector3 up = new Vector3(spot.x, ceiling, spot.z), down = new Vector3(spot.x, mouth, spot.z);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.4f) { chimney.position = Vector3.Lerp(up, down, Mathf.SmoothStep(0f, 1f, t)); yield return null; }
        chimney.position = down;
        ElfSound laugh = _sounds.SantaLaugh != null && _sounds.SantaLaugh.Clip != null ? _sounds.SantaLaugh
            : new ElfSound { Clip = _sounds.DarkSantaLaugh.Clip, Volume = _sounds.DarkSantaLaugh.Volume, Pitch = 1f, PitchVariation = 0f };
        PlaySfx(laugh);
        StartCoroutine(ChimneyBulge(chimney));
        ChimneySmoke(down, h);
        santa.SetActive(true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
        {
            s.position = Vector3.Lerp(down, spot, t * t);
            s.localScale = baseScale * Mathf.Lerp(0.6f, 1f, Mathf.Sqrt(t));
            yield return null;
        }
        s.position = spot;
        s.localScale = baseScale;
        SantaSpot(s, h);
        ElfArt.Sparkle(spot + Vector3.up * 0.5f, ElfArt.Gold);
        DimLightsForSanta(false);
        StartCoroutine(ChimneyAway(chimney, down, up));

        // Thanks bubble (pops in, stays a few seconds, pops out); he keeps dancing.
        Sprite gift = ElfArt.Assets != null ? ElfArt.Assets.GiftIcon : null; // transparent gift render (no background)
        Sprite[] steps = ElfIcons.ToySteps();
        if (gift == null && steps.Length > 3) gift = steps[3];
        string text = ElfLoc.Get("SANTA_THANKS");
        PlaySfx(_sounds.SantaThanksVoice);
        for (float t = 0f; t < 6f; t += Time.deltaTime)
        {
            float appear = Mathf.Min(Mathf.Clamp01(t / 0.45f), Mathf.Clamp01((6f - t) / 0.35f));
            for (int i = 0; i < _huds.Count; i++) _huds[i].SetSpeech(text, gift, appear, 0f, Vector2.zero);
            yield return null;
        }
        for (int i = 0; i < _huds.Count; i++) _huds[i].SetSpeech(text, gift, 0f, 0f, Vector2.zero);
    }

    IEnumerator ChimneyAway(Transform chimney, Vector3 down, Vector3 up)
    {
        yield return new WaitForSeconds(0.6f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f) { chimney.position = Vector3.Lerp(down, up, Mathf.SmoothStep(0f, 1f, t)); yield return null; }
        Destroy(chimney.gameObject);
    }

    /// <summary>Cartoon bulge of the chimney (Santa going through it).</summary>
    IEnumerator ChimneyBulge(Transform chimney)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
        {
            if (chimney == null) yield break;
            float b = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.4f);
            chimney.localScale = new Vector3(1f + 0.35f * b, 1f - 0.12f * b, 1f + 0.35f * b);
            yield return null;
        }
        if (chimney != null) chimney.localScale = Vector3.one;
    }

    /// <summary>Thick white-grey smoke puffing around Santa (hides him going in / out of the chimney).</summary>
    void ChimneySmoke(Vector3 at, float h)
    {
        GameObject go = new GameObject("ChimneySmoke");
        go.transform.position = at;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.duration = 1.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f * h, 0.6f * h);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.95f, 0.97f, 0.95f), new Color(0.7f, 0.7f, 0.75f, 0.9f));
        main.gravityModifier = -0.05f;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 30f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 26) });
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = h * 0.3f;
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) } };
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.5f));
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = ElfArt.SmokeMaterial();
        ps.Play();
        Destroy(go, 4f);
    }

    /// <summary>While Santa is there, every light but the socle ones (above / around it) dims, player lights too.</summary>
    readonly List<KeyValuePair<Light, float>> _dimmed = new List<KeyValuePair<Light, float>>();
    float _lightDim = 1f;
    Vector3 _dimCentre;
    void DimLightsForSanta(bool on) { StartCoroutine(DimRoutine(on)); }

    IEnumerator DimRoutine(bool on)
    {
        if (on)
        {
            _dimmed.Clear();
            Vector3 c = _dimCentre;
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!l.enabled || l.name == "PlayerLight") continue;
                Vector3 d = l.transform.position - c;
                bool socle = l.type != LightType.Directional && new Vector2(d.x, d.z).magnitude < _pileRadius + 3f && d.y > 0f;
                if (!socle) _dimmed.Add(new KeyValuePair<Light, float>(l, l.intensity));
            }
        }
        float from = on ? 1f : 0.25f, to = on ? 0.25f : 1f;
        for (float t = 0f; t <= 1f; t += Time.deltaTime / 0.6f)
        {
            _lightDim = Mathf.Lerp(from, to, Mathf.Clamp01(t));
            foreach (KeyValuePair<Light, float> l in _dimmed) if (l.Key != null) l.Key.intensity = l.Value * _lightDim;
            yield return null;
        }
        _lightDim = to;
        foreach (KeyValuePair<Light, float> l in _dimmed) if (l.Key != null) l.Key.intensity = l.Value * _lightDim;
        if (!on) _dimmed.Clear();
    }

    /// <summary>Each screen camera sees only its own Santa.</summary>
    void ShowOwnSanta(ScriptableRenderContext context, Camera cam)
    {
        for (int i = 0; i < _introRenderers.Count; i++)
        {
            bool mine = i < _cameras.Count && _cameras[i] == cam;
            foreach (Renderer r in _introRenderers[i]) if (r != null) r.enabled = mine;
        }
    }
}
