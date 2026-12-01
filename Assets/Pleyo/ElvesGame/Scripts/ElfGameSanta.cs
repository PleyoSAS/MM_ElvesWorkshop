using System.Collections;
using UnityEngine;

/// <summary>
/// Santa event (maps whose workshop has an ElfSplineWalker with Role = Santa, e.g. Santa_Event): at _santaTime of play
/// Santa walks his spline to the belt, says "Ho ho ho!" and drops golden gifts on the belt for _santaDuration seconds,
/// as many as fit (each in a gap of the belt), while big soft golden stars fall over the scene; then walks back.
/// A golden gift (ElfToy.IsGolden) is played like a normal toy and counts as 2 gifts once finished.
/// </summary>
public partial class ElfGame
{
    [Header("Santa event (golden gifts)")]
    [SerializeField] bool _santaEvent = true;
    [Tooltip("Play time (seconds after \"Go!\") when Santa comes (waits while another event is on).")]
    [SerializeField] float _santaTime = 70f;
    [Tooltip("Seconds during which he drops golden gifts.")]
    [SerializeField] float _santaDuration = 10f;
    [Tooltip("Golden stars falling over the scene meanwhile (per second).")]
    [SerializeField] float _goldenStarsRate = 45f;

    ElfSplineWalker _santaEventWalker;
    bool _decorLeaving;
    bool _santaStarted, _santaActive;
    float _santaTitle;
    ParticleSystem _goldenStars;

    ElfSplineWalker FindWalker(ElfSplineWalker.WalkerRole role)
    {
        if (_workshop == null) return null;
        foreach (ElfSplineWalker w in _workshop.GetComponentsInChildren<ElfSplineWalker>())
            if (w.Role == role) return w;
        foreach (ElfSplineWalker w in _workshop.GetComponentsInChildren<ElfSplineWalker>(true)) // the waiting Santa may be hidden (not the old disabled characters, found above first)
            if (w.Role == role && w.transform.parent != null && w.transform.parent.gameObject.activeInHierarchy && !w.name.StartsWith("Dark_Santa")) return w;
        return null;
    }

    void UpdateSantaEvent(float elapsed)
    {
        // 1-screen map: the decor Santa walks out of view first (his spline), so he is never seen twice with the event's Santa.
        if (_santaEvent && !_santaStarted && !_decorLeaving && _giftPile == null && elapsed >= _santaTime - DecorLeaveSeconds())
        {
            _decorLeaving = true;
            SetBackgroundSantas(false, true);
        }
        if (_decorWalk != null) return; // the event waits until he is gone
        if (!_santaEvent || _santaStarted || elapsed < _santaTime || _darkSantaActive || _darkSantaLights || MalfunctionActive || _roleSwitching || (_giftPile != null && (_vacuumBusy || _tubes.Count > 0))) return; // ring: waits until the alien's tube has gone
        _santaStarted = true;
        _santaEventWalker = FindWalker(ElfSplineWalker.WalkerRole.Santa);
        if (_santaEventWalker == null) return;
        // Ring map (gift socle): Santa comes out of his chimney over the socle, golden gifts fly from it (no walk).
        if (_giftPile != null) { StartCoroutine(SantaChimneyEvent(_santaEventWalker.gameObject)); return; }
        if (_santaEventWalker.Spline == null) return;
        StartCoroutine(SantaRoutine());
    }

    IEnumerator SantaRoutine()
    {
        _santaActive = true;
        Transform santa = _santaEventWalker.transform;
        SetBackgroundSantas(false, true); // the decor Santa leaves while he is on stage
        _santaEventWalker.StartWalk(false);
        while (_santaEventWalker.IsWalking) yield return null;

        // At the belt: face it, "Ho ho ho!", golden gifts for a while under falling golden stars.
        float s = NearestBeltS(santa.position);
        Pose belt = ElfPath.At(s);
        Vector3 look = belt.position + belt.rotation * new Vector3(0f, _beltY, 0f) - santa.position;
        look.y = 0f;
        Quaternion from = santa.rotation, to = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : santa.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f) { santa.rotation = Quaternion.Slerp(from, to, t); yield return null; }
        PlaySfx(_sounds.SantaLaugh);
        _santaTitle = 2.5f;
        SantaSpot(santa, _santaEventWalker.Height); // lit while he is at the belt
        StartGoldenStars();
        float end = Time.time + _santaDuration;
        while (Time.time < end)
        {
            // Only where the gift will land in a gap (no overlap), near him; else wait a little.
            if (float.IsNaN(FreeBeltS(s, _beltSpeed * _pace * _flow * 1.05f, 2.5f, true, false))) { yield return new WaitForSeconds(0.15f); continue; }
            yield return DropBox(santa, s, true);
        }
        StopGoldenStars();
        yield return new WaitForSeconds(0.5f);
        foreach (Light l in santa.GetComponentsInChildren<Light>()) if (l.name == "SantaSpot" || l.name == "SantaTopLight") Destroy(l.gameObject);
        _santaEventWalker.StartWalk(true);
        while (_santaEventWalker.IsWalking) yield return null;
        _santaActive = false;
        SetBackgroundSantas(true, true);
    }

    /// <summary>Big, soft golden stars falling from above the whole belt (seen from every screen).</summary>
    bool _goldenRain; // Santa at the belt (golden stars falling): every toy spawned is golden

    void StartGoldenStars()
    {
        _goldenRain = true;
        if (_goldenStars == null)
        {
            Bounds b = new Bounds(ElfPath.At(_spawnX).position, Vector3.zero);
            for (float x = _spawnX; x <= _endX; x += 1f) b.Encapsulate(ElfPath.At(x).position);
            b.Expand(new Vector3(10f, 0f, 10f));
            GameObject go = new GameObject("GoldenStars");
            go.transform.SetParent(_world, false);
            go.transform.position = b.center + Vector3.up * 14f;
            _goldenStars = go.AddComponent<ParticleSystem>();
            _goldenStars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = _goldenStars.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.82f, 0.35f, 0.9f), new Color(1f, 0.95f, 0.7f, 0.9f));
            main.gravityModifier = 0.06f;
            main.maxParticles = 600;
            ParticleSystem.ShapeModule shape = _goldenStars.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(b.size.x, 0.5f, b.size.z);
            shape.rotation = new Vector3(0f, 0f, 0f);
            ParticleSystem.VelocityOverLifetimeModule vel = _goldenStars.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.6f, -2.4f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            ParticleSystem.ColorOverLifetimeModule col = _goldenStars.colorOverLifetime;
            col.enabled = true;
            col.color = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) } };
            ParticleSystem.RotationOverLifetimeModule spin = _goldenStars.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            ParticleSystemRenderer sparkle = _assets != null && _assets.SparklePrefab != null ? _assets.SparklePrefab.GetComponentInChildren<ParticleSystemRenderer>() : null;
            if (sparkle != null) go.GetComponent<ParticleSystemRenderer>().sharedMaterial = sparkle.sharedMaterial;
        }
        ParticleSystem.EmissionModule emission = _goldenStars.emission;
        emission.rateOverTime = _goldenStarsRate;
        _goldenStars.Play();
    }

    void StopGoldenStars() { _goldenRain = false; if (_goldenStars != null) _goldenStars.Stop(true, ParticleSystemStopBehavior.StopEmitting); }

    /// <summary>End of the game: Santa's event stops.</summary>
    void StopSantaEvent()
    {
        StopGoldenStars();
        if (_santaEventWalker != null) _santaEventWalker.StopWalk();
        _santaActive = false;
    }
}
