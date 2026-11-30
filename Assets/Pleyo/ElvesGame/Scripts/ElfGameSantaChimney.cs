using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Golden gifts event on the ring map: the chimney comes down over the socle, Santa leans out of it upside down down to
/// his chest (one per screen, facing its camera, seen only by it), waves, goes back in; then golden gifts fly out of
/// the chimney (it bulges at each one) in an arc with a golden trail to the start of the belt, for _santaDuration
/// seconds, while golden stars fall. The cameras of several screens turn toward the chimney meanwhile.
/// </summary>
public partial class ElfGame
{
    [Tooltip("Ring map: seconds a golden gift flies from the chimney to the belt.")]
    [SerializeField] float _goldenFlight = 1.8f;
    [Tooltip("Ring map: size of a golden gift while it flies (x its size on the belt).")]
    [SerializeField] float _goldenFlightScale = 1.8f;

    [Tooltip("Ring map: extra height of the golden gifts chimney over the socle (metres).")]
    [SerializeField] float _chimneyRaise = 1f;
    [Tooltip("Size of Santa's chimney (intro, golden gifts, ceremony), x the default width.")]
    [SerializeField] float _chimneySize = 1.6f;
    Vector3? _chimneyFocus;

    IEnumerator SantaChimneyEvent(GameObject source)
    {
        _santaActive = true;
        // Title first ("Ho ho ho! Golden gifts!"), alone, so the chimney and Santa do not hide it.
        _santaTitle = 2.5f;
        yield return new WaitForSeconds(2.3f);
        Vector3 top = _giftPile.position;
        // One Santa per screen, upside down, facing its camera.
        float h = 2f;
        for (int i = 0; i < _cameras.Count; i++)
        {
            GameObject santa = Instantiate(source, _world, true);
            santa.name = "ChimneySanta " + (i + 1);
            foreach (ElfSplineWalker w in santa.GetComponentsInChildren<ElfSplineWalker>()) Destroy(w);
            Animator animator = santa.GetComponentInChildren<Animator>();
            if (animator != null && _santaIntroController != null) animator.runtimeAnimatorController = _santaIntroController;
            santa.SetActive(true);
            if (i == 0) h = Mathf.Max(1f, ElfArt.GetBounds(santa).size.y);
            Vector3 look = _cameras[i].transform.position - top;
            look.y = 0f;
            santa.transform.rotation = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.back) * Quaternion.Euler(0f, 0f, 180f);
            santa.SetActive(false);
            _introSantas.Add(santa.transform);
            _introRenderers.Add(santa.GetComponentsInChildren<Renderer>(true));
        }
        RenderPipelineManager.beginCameraRendering += ShowOwnSanta;
        float mouthY = top.y + h * 1.25f + _chimneyRaise, ceiling = mouthY + 20f; // higher: less hidden by the middle player
        Vector3 down = new Vector3(top.x, mouthY, top.z), up = new Vector3(top.x, ceiling, top.z);
        _chimneyFocus = down;

        // The chimney comes down through the roof over the socle.
        Transform chimney = new GameObject("GoldenChimney").transform;
        chimney.SetParent(_world, false);
        if (_chimneyPrefab != null)
        {
            GameObject model = ElfArt.Fit(_chimneyPrefab, chimney, Mathf.Max(2.2f, h * 0.55f) * _chimneySize, true);
            model.transform.localRotation = Quaternion.Euler(180f, 0f, 0f) * model.transform.localRotation;
            Bounds mb = ElfArt.GetBounds(model);
            model.transform.position += Vector3.up * (chimney.position.y - mb.min.y);
        }
        RoofBreak(down + Vector3.up * 8f, 2f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.4f) { chimney.position = Vector3.Lerp(up, down, Mathf.SmoothStep(0f, 1f, t)); yield return null; }
        chimney.position = down;

        // Santa leans out upside down to his chest ("Ho ho ho!"), waves, and goes back in.
        ElfSound laugh = _sounds.SantaLaugh != null && _sounds.SantaLaugh.Clip != null ? _sounds.SantaLaugh
            : new ElfSound { Clip = _sounds.DarkSantaLaugh.Clip, Volume = _sounds.DarkSantaLaugh.Volume, Pitch = 1f, PitchVariation = 0f };
        PlaySfx(laugh);
        StartCoroutine(ChimneyBulge(chimney));
        Vector3 hidden = down + Vector3.up * h, shown = down + Vector3.up * (h * 0.5f); // root = feet, up in the chimney
        foreach (Transform s in _introSantas) { s.position = hidden; s.gameObject.SetActive(true); SantaSpot(s, h); }
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f)
        {
            float k = 1f - Mathf.Pow(1f - t, 3f) + Mathf.Sin(t * Mathf.PI) * 0.08f; // springy
            foreach (Transform s in _introSantas) s.position = Vector3.LerpUnclamped(hidden, shown, k);
            yield return null;
        }
        foreach (Transform s in _introSantas) s.position = shown;
        yield return new WaitForSeconds(2.6f); // waving
        StartCoroutine(ChimneyBulge(chimney));
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
        {
            foreach (Transform s in _introSantas) s.position = Vector3.Lerp(shown, hidden, t * t);
            yield return null;
        }
        RenderPipelineManager.beginCameraRendering -= ShowOwnSanta;
        foreach (Transform s in _introSantas) if (s != null) Destroy(s.gameObject);
        _introSantas.Clear();
        _introRenderers.Clear();

        // Golden gifts fly out of the chimney to the start of the belt.
        StartGoldenStars();
        float end = Time.time + _santaDuration;
        float startS = _spawnX + 3f;
        while (Time.time < end)
        {
            float s = FreeBeltS(startS, _beltSpeed * _pace * _flow * _goldenFlight, 3f, true);
            if (float.IsNaN(s)) { yield return new WaitForSeconds(0.15f); continue; }
            StartCoroutine(ChimneyBulge(chimney));
            ChimneySmoke(down, 1.2f);
            yield return FlyGolden(down, s);
            yield return new WaitForSeconds(0.25f);
        }
        StopGoldenStars();
        _chimneyFocus = null;
        yield return new WaitForSeconds(0.4f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f) { chimney.position = Vector3.Lerp(down, up, Mathf.SmoothStep(0f, 1f, t)); yield return null; }
        Destroy(chimney.gameObject);
        _santaActive = false;
    }

    /// <summary>A golden gift flies from the chimney in a high arc (big, spinning, golden trail) and lands on the belt
    /// at s (where the belt will be free when it lands).</summary>
    IEnumerator FlyGolden(Vector3 from, float s)
    {
        ElfToy toy = new ElfToy();
        toy.Init(_world, s, _beltY, _spawned++ % 2);
        toy.MakeGolden();
        toy.Hold();
        _heldHazards.Add(toy); // cleaned up with the event at the end of the game
        GameObject trailHolder = new GameObject("GoldenTrail");
        trailHolder.transform.SetParent(toy.Root, false);
        trailHolder.transform.localPosition = new Vector3(0f, ElfToy.SIZE * 0.4f, 0f);
        ElfArt.Trail(trailHolder, 1.4f, 0.6f, new Color(1f, 0.85f, 0.3f, 0.9f), new Color(1f, 0.97f, 0.75f, 0f));
        // Out of the chimney first: from inside its mouth, small, it drops out growing to its flight size.
        Vector3 inside = from + Vector3.up * 1.2f, outPoint = from + Vector3.down * 1.4f;
        TrailRenderer trailR = trailHolder.GetComponent<TrailRenderer>();
        trailR.emitting = false;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
        {
            if (toy.Root == null) yield break;
            toy.Root.position = Vector3.Lerp(inside, outPoint, t * t);
            toy.Root.localScale = Vector3.one * Mathf.Lerp(0.35f, _goldenFlightScale, Mathf.Sqrt(t));
            yield return null;
        }
        trailR.emitting = true;
        from = outPoint;
        float height = Mathf.Max(3f, from.y - _giftPile.position.y + 2f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.3f, _goldenFlight))
        {
            if (toy.Root == null) yield break;
            Pose belt = ElfPath.At(s);
            Vector3 land = belt.position + belt.rotation * new Vector3(0f, _beltY, 0f);
            toy.Root.position = Vector3.Lerp(from, land, t) + Vector3.up * (height * 4f * t * (1f - t) * 0.6f);
            toy.Root.rotation = Quaternion.Euler(0f, t * 720f, 0f) * belt.rotation;
            toy.Root.localScale = Vector3.one * Mathf.Lerp(_goldenFlightScale, 1f, t * t);
            yield return null;
        }
        if (toy.Root == null) yield break;
        _heldHazards.Remove(toy);
        trailHolder.GetComponent<TrailRenderer>().emitting = false;
        Destroy(trailHolder, 0.8f);
        toy.Root.localScale = Vector3.one;
        toy.Release(_beltY);
        _toys.Add(toy);
        PlaySfx(_sounds.GoldenDrop);
        ElfArt.Sparkle(toy.Root.position + Vector3.up * 0.5f, new Color(1f, 0.8f, 0.25f));
    }
}
