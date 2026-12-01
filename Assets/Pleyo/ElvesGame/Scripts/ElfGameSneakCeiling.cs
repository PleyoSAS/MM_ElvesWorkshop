using System.Collections;
using UnityEngine;

/// <summary>
/// Villain sneak intervention on the ring map (gift socle, 2-4 screens): no walk. His glass tube comes down from the
/// ceiling over the gift pile and its UFO beam lowers him, upright, floating. One copy of him per camera, each facing its own
/// camera and drawn only by it: he points at the players ("Pointing") then schemes ("Plotting"), with his comic bubble "These gifts will be mine!" on every screen
/// that sees him, then the beam sucks him back up the tube. His own event waits until he has gone.
/// </summary>
public partial class ElfGame
{
    [Header("Event: villain sneak, ring map (from the ceiling)")]
    [Tooltip("Ring map: height of his feet over the gift socle while he floats (metres).")]
    [SerializeField] float _sneakCeilingHeight = 7f;
    [Tooltip("Ring map: his bubble is moved left by this much (part of the screen width): its tail ends on his left, a little away from him.")]
    [SerializeField] float _sneakBubbleShift = -0.06f;

    IEnumerator SneakCeilingRoutine()
    {
        _sneakActive = true;
        ElfSplineWalker alien = _santaWalker;
        Transform g = alien.transform;
        Vector3 savedPos = g.position, scale = g.localScale;
        Quaternion savedRot = g.rotation;
        float h = alien.Height, width = TubeWidth(alien);
        Vector3 pile = _giftPile.position;
        Vector3 feet = pile + Vector3.up * _sneakCeilingHeight;
        float mouth = feet.y + h + 1.6f, ceiling = mouth + 20f;

        // Tube through the roof, beam, he comes down out of it upright, slowly spinning.
        _sneakOnStage = true;
        _chimneyFocus = feet + Vector3.up * h * 0.5f; // cameras: slight dive and wider view, so he is seen (ElfGameCameraFocus)
        GameObject tube = BuildTube();
        _tubes.Add(tube);
        Transform t0 = tube.transform;
        RoofBreak(new Vector3(feet.x, mouth + 9f, feet.z), 2.5f);
        yield return Move(t0, new Vector3(feet.x, ceiling, feet.z), new Vector3(feet.x, mouth, feet.z), 1.3f, 1f, width);
        PlaySfx(_sounds.Vacuum);
        GameObject beam = UfoBeam(new Vector3(feet.x, mouth, feet.z), pile, h);
        yield return new WaitForSeconds(0.3f);
        Vector3 inside = new Vector3(feet.x, mouth - h * 0.6f, feet.z);
        g.SetPositionAndRotation(inside, Quaternion.LookRotation(Flat(CameraEye(0) - feet)));
        alien.ShowNow();
        alien.PlayState("Idle", 0f);
        // One alien per camera, at the same place, each facing its own camera and drawn only by it (no turning around
        // from one camera to the next): copies of him for screens 2 to 4.
        ElfFloatLegs relaxed = g.GetComponent<ElfFloatLegs>(); // legs relaxed while he floats (not standing straight); copied with him
        if (relaxed == null) relaxed = g.gameObject.AddComponent<ElfFloatLegs>();
        relaxed.Weight = 0f;
        int cams = Mathf.Max(1, _cameras.Count);
        Transform[] aliens = new Transform[cams];
        Animator[] animators = new Animator[cams];
        Quaternion[] faces = new Quaternion[cams];
        aliens[0] = g;
        animators[0] = g.GetComponentInChildren<Animator>();
        for (int i = 0; i < cams; i++)
        {
            faces[i] = Quaternion.LookRotation(Flat(CameraEye(i) - feet));
            if (i == 0) continue;
            GameObject copy = Instantiate(g.gameObject, g.parent);
            copy.name = g.name + " (camera " + (i + 1) + ")";
            foreach (ElfSplineWalker w in copy.GetComponentsInChildren<ElfSplineWalker>(true)) Destroy(w);
            aliens[i] = copy.transform;
            animators[i] = copy.GetComponentInChildren<Animator>();
        }
        Renderer[][] renderers = new Renderer[cams][];
        for (int i = 0; i < cams; i++) renderers[i] = aliens[i].GetComponentsInChildren<Renderer>(true);
        System.Action<UnityEngine.Rendering.ScriptableRenderContext, Camera> onlyOwn = (ctx, cam) =>
        {
            int own = _cameras.IndexOf(cam);
            for (int i = 0; i < cams; i++)
                foreach (Renderer r in renderers[i]) if (r != null) r.forceRenderingOff = own >= 0 && own != i;
        };
        if (cams > 1) UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += onlyOwn;
        _sneakOnlyOwn = onlyOwn;
        for (int i = 1; i < cams; i++) _sneakCopies.Add(aliens[i].gameObject);
        System.Action<string, float> play = (state, fade) =>
        {
            alien.PlayState(state, fade);
            for (int i = 1; i < cams; i++) if (animators[i] != null && animators[i].runtimeAnimatorController != null) animators[i].CrossFadeInFixedTime(state, fade);
        };
        System.Action<float> legs = w => { for (int i = 0; i < cams; i++) if (aliens[i] != null) { ElfFloatLegs l = aliens[i].GetComponent<ElfFloatLegs>(); if (l != null) l.Weight = w; } };
        System.Action<Vector3, Vector3, float> place = (pos, s, spin) =>
        {
            for (int i = 0; i < cams; i++) if (aliens[i] != null) { aliens[i].position = pos; aliens[i].localScale = s; aliens[i].rotation = faces[i] * Quaternion.Euler(0f, spin, 0f); }
        };
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.3f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            place(Vector3.Lerp(inside, feet, k), scale, (1f - k) * 180f); // slow spin, settling facing his camera
            legs(k);
            yield return null;
        }
        place(feet, scale, 0f);
        legs(1f);
        alien.DarkBurst();
        StartCoroutine(FadeBeam(beam, 0.5f)); // seen in his own colors while he talks (the beam comes back to lift him)
        beam = null;

        // Points at the players, then schemes; bubble on every screen.
        Sprite gift = ElfArt.Assets != null ? ElfArt.Assets.GiftIcon : null;
        string text = ElfLoc.Get("VILLAIN_SNEAK");
        play("Pointing", 0.3f);
        bool plotting = false, laughed = false, spoke = false;
        for (float t = 0f; t < _sneakTalk; t += Time.deltaTime)
        {
            if (!spoke && t > 0.3f) { spoke = true; PlaySfx(_sounds.SneakVoice); } // "These gifts will be mine!" as his bubble pops in
            if (!laughed && t > SneakLaughAt) { laughed = true; PlaySfx(SneakLaugh()); } // then his evil laugh (once, higher)
            if (!plotting && t > 2.6f) { plotting = true; play("Plotting", 0.4f); }
            Vector3 p = feet + Vector3.up * Mathf.Sin(t * 2.2f) * 0.2f; // floating bob
            place(p, scale, 0f);
            float appear = Mathf.Min(Mathf.Clamp01((t - 0.3f) / 0.35f), Mathf.Clamp01((_sneakTalk - t) / 0.3f));
            ShowSneakBubble(text, gift, appear, p + Vector3.up * h * 0.8f, _sneakBubbleShift);
            yield return null;
        }
        ShowSneakBubble(text, gift, 0f, g.position);

        // Sucked back up the tube (spinning, shrinking), then the tube leaves.
        alien.DarkBurst();
        PlaySfx(_sounds.Vacuum);
        beam = UfoBeam(new Vector3(feet.x, mouth, feet.z), pile, h);
        play("Idle", 0.2f);
        Vector3 start = g.position, into = new Vector3(feet.x, mouth + 1f, feet.z);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.1f)
        {
            float k = t * t;
            place(Vector3.Lerp(start, into, k), scale * Mathf.Lerp(1f, 0.35f, k), t * 720f);
            legs(1f - t);
            yield return null;
        }
        if (cams > 1) UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= onlyOwn;
        _sneakOnlyOwn = null;
        _sneakCopies.Clear();
        foreach (Renderer r in renderers[0]) if (r != null) r.forceRenderingOff = false;
        for (int i = 1; i < cams; i++) if (aliens[i] != null) Destroy(aliens[i].gameObject);
        alien.HideNow();
        g.localScale = scale;
        relaxed.Weight = 0f;
        _sneakOnStage = false;
        g.SetPositionAndRotation(savedPos, savedRot);
        StartCoroutine(FadeBeam(beam, 0.6f));
        _chimneyFocus = null;
        yield return TubeLeave(tube, t0, ceiling, width);
        _sneakActive = false; // his own event waits until the tube has gone
    }

    System.Action<UnityEngine.Rendering.ScriptableRenderContext, Camera> _sneakOnlyOwn;
    readonly System.Collections.Generic.List<GameObject> _sneakCopies = new System.Collections.Generic.List<GameObject>();

    /// <summary>End of the game during a sneak (its coroutine stopped): bubble hidden, copies removed, the villain hidden,
    /// the top HUD back.</summary>
    void StopSneak()
    {
        if (!_sneakOnStage) return;
        _sneakOnStage = false;
        _chimneyFocus = null;
        if (_sneakOnlyOwn != null) UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= _sneakOnlyOwn;
        _sneakOnlyOwn = null;
        foreach (GameObject copy in _sneakCopies) if (copy != null) Destroy(copy);
        _sneakCopies.Clear();
        if (_santaWalker != null)
        {
            foreach (Renderer r in _santaWalker.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
            ElfFloatLegs legs = _santaWalker.GetComponent<ElfFloatLegs>();
            if (legs != null) legs.Weight = 0f;
            _santaWalker.HideNow();
        }
        ShowSneakBubble("", null, 0f, Vector3.zero);
    }

    /// <summary>Position of screen i's camera (screen 1's when there is none).</summary>
    Vector3 CameraEye(int i)
    {
        if (i < _cameras.Count && _cameras[i] != null) return _cameras[i].transform.position;
        return _cameras.Count > 0 && _cameras[0] != null ? _cameras[0].transform.position : _giftPile.position + Vector3.back * 10f;
    }
}
