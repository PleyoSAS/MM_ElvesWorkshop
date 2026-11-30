using System.Collections;
using UnityEngine;

/// <summary>
/// Villain event on the ring map (gift socle, 2-4 screens): no walk. Announced, then his glass tube comes down through
/// the roof over the gift pile and its green UFO beam lowers the alien lying flat, face down, like a burglar on a rope;
/// he floats over the gifts, throws one trap box to each screen that has an active player (onto that team's part of the
/// belt, before its first machine), then the beam sucks him back up the tube. Every camera sees him (centre of the
/// ring); they dive and widen like for the golden gifts.
/// </summary>
public partial class ElfGame
{
    [Tooltip("Ring map: height of the floating alien over the gift socle (metres).")]
    [SerializeField] float _alienHover = 11f;

    IEnumerator AlienHoverRoutine()
    {
        _darkSantaActive = true;
        ElfSplineWalker alien = _santaWalker;
        Transform g = alien.transform;
        // Announced (title, grey scene) 2 s before the tube.
        _darkSantaAnnounced = true;
        _darkSantaTitle = 2.8f;
        yield return new WaitForSeconds(2f);

        float h = alien.Height, width = TubeWidth(alien);
        Vector3 pile = _giftPile.position;
        Vector3 centre = pile + Vector3.up * _alienHover;
        float mouth = centre.y + 2.2f, ceiling = mouth + 20f;
        _chimneyFocus = centre; // cameras: slight dive and wider view (ElfGameCameraFocus)

        // Lying flat, face down, his length across screen 1's view.
        Vector3 view = _cameras.Count > 0 ? _cameras[0].transform.position - pile : Vector3.back;
        view.y = 0f;
        Vector3 head = Vector3.Cross(Vector3.up, view.sqrMagnitude > 0.01f ? view.normalized : Vector3.back).normalized;
        Quaternion flat = Quaternion.LookRotation(Vector3.down, head);
        Vector3 scale = g.localScale;

        GameObject tube = BuildTube();
        _tubes.Add(tube);
        Transform t0 = tube.transform;
        RoofBreak(new Vector3(centre.x, mouth + 9f, centre.z), 2.5f);
        yield return Move(t0, new Vector3(centre.x, ceiling, centre.z), new Vector3(centre.x, mouth, centre.z), 1.3f, 1f, width);
        PlaySfx(_sounds.Vacuum);
        GameObject beam = UfoBeam(new Vector3(centre.x, mouth, centre.z), pile, h);
        yield return new WaitForSeconds(0.3f);

        // Lowered out of the tube, flat, slowly turning to his pose.
        Vector3 feet = centre - head * h * 0.5f;
        Vector3 inside = feet + Vector3.up * 2.5f;
        g.SetPositionAndRotation(inside, flat);
        alien.ShowNow();
        ElfSpreadPose spread = g.GetComponent<ElfSpreadPose>();
        if (spread == null) spread = g.gameObject.AddComponent<ElfSpreadPose>(); // arms and legs wide apart while he floats
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.4f)
        {
            g.position = Vector3.Lerp(inside, feet, Mathf.SmoothStep(0f, 1f, t));
            spread.Weight = t;
            yield return null;
        }
        spread.Weight = 1f;
        alien.DarkBurst();
        PlaySfx(_sounds.VillainHere); // "I'm here!", then his laugh
        StartCoroutine(PlayLater(_sounds.DarkSantaLaugh, _sounds.VillainHere != null && _sounds.VillainHere.Clip != null ? _sounds.VillainHere.Clip.length + 0.2f : 0f));

        // Floats (slight bob and sway) and throws one trap per screen with an active player.
        float floatTime = 0f;
        System.Func<Vector3> hands = () => g.position + head * h * 0.55f + Vector3.down * 0.4f;
        for (int s = 0; s < _screens.Count; s++)
        {
            float target = TrapTarget(s);
            if (float.IsNaN(target)) continue; // no active player on that screen: no trap
            float lane = float.NaN;
            for (float wait = 0f; wait < 2.5f && float.IsNaN(lane); wait += 0.15f)
            {
                lane = FreeBeltS(target, _beltSpeed * _pace * _flow * 1.4f, 3f, true);
                if (float.IsNaN(lane)) { yield return Hover(g, feet, 0.15f, floatTime); floatTime += 0.15f; }
            }
            if (float.IsNaN(lane)) continue;
            StartCoroutine(ThrowTrap(hands(), lane));
            yield return Hover(g, feet, 1.6f, floatTime);
            floatTime += 1.6f;
        }
        yield return Hover(g, feet, 1f, floatTime);

        // Stood upright (head up, facing screen 1's camera, around his body centre), then sucked back up the tube.
        alien.DarkBurst();
        PlaySfx(_sounds.Vacuum);
        Quaternion lying = g.rotation;
        Quaternion upright = Quaternion.LookRotation(view.sqrMagnitude > 0.01f ? view.normalized : Vector3.back, Vector3.up);
        Vector3 lyingPos = g.position, standPos = lyingPos + head * h * 0.5f - Vector3.up * h * 0.5f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            g.SetPositionAndRotation(Vector3.Lerp(lyingPos, standPos, k), Quaternion.Slerp(lying, upright, k));
            spread.Weight = 1f - 0.6f * k;
            yield return null;
        }
        g.SetPositionAndRotation(standPos, upright);
        Vector3 from = g.position, into = new Vector3(centre.x, mouth + 1f, centre.z);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.1f)
        {
            float k = t * t;
            g.position = Vector3.Lerp(from, into, k);
            g.localScale = scale * Mathf.Lerp(1f, 0.4f, k);
            spread.Weight = 0.4f * (1f - t);
            yield return null;
        }
        alien.HideNow();
        g.localScale = scale;
        spread.Weight = 0f;
        StartCoroutine(FadeBeam(beam, 0.6f));
        _chimneyFocus = null;
        yield return TubeLeave(tube, t0, ceiling, width);
        EndVillain();
    }

    IEnumerator PlayLater(ElfSound sound, float seconds)
    {
        if (seconds > 0f) yield return new WaitForSeconds(seconds);
        PlaySfx(sound);
    }

    /// <summary>Floating: a slow bob and sway around his place.</summary>
    IEnumerator Hover(Transform g, Vector3 place, float seconds, float start)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = start + t;
            g.position = place + new Vector3(0f, Mathf.Sin(k * 2.2f) * 0.25f, 0f) + g.up * Mathf.Sin(k * 1.3f) * 0.15f;
            yield return null;
        }
    }

    /// <summary>Where screen s's trap lands: on its part of the belt, before its first machine; NaN when no player of
    /// that screen is active (its machines run on their own).</summary>
    float TrapTarget(int screen)
    {
        float first = float.MaxValue;
        bool active = false;
        foreach (ElfStation station in _stations)
        {
            if (ScreenOf(station.MachineX) != screen) continue;
            if (station.HasActiveHuman()) active = true;
            first = Mathf.Min(first, station.MachineX);
        }
        if (!active || first == float.MaxValue) return float.NaN;
        return Mathf.Max(_spawnX + 2f, first - 2.5f);
    }

    /// <summary>A trap box thrown from his hands in an arc with a green trail onto the belt at s.</summary>
    IEnumerator ThrowTrap(Vector3 from, float s)
    {
        ElfToy toy = new ElfToy();
        toy.Init(_world, s, _beltY, _spawned++ % 2);
        toy.MakeHazard(_hazardPrefab);
        toy.Hold();
        _heldHazards.Add(toy);
        GameObject trailHolder = new GameObject("TrapTrail");
        trailHolder.transform.SetParent(toy.Root, false);
        trailHolder.transform.localPosition = new Vector3(0f, ElfToy.SIZE * 0.4f, 0f);
        ElfArt.Trail(trailHolder, 1.2f, 0.5f, new Color(0.35f, 1f, 0.25f, 0.85f), new Color(0.05f, 0.2f, 0.03f, 0f));
        ElfArt.Sparkle(from, new Color(0.3f, 0.9f, 0.2f));
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.4f)
        {
            if (toy.Root == null) yield break;
            Pose belt = ElfPath.At(s);
            Vector3 land = belt.position + belt.rotation * new Vector3(0f, _beltY, 0f);
            toy.Root.position = Vector3.Lerp(from, land, t) + Vector3.up * (4f * 3f * t * (1f - t));
            toy.Root.rotation = Quaternion.Euler(0f, t * 540f, 0f) * belt.rotation;
            toy.Root.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, t);
            yield return null;
        }
        if (toy.Root == null) yield break;
        _heldHazards.Remove(toy);
        trailHolder.GetComponent<TrailRenderer>().emitting = false;
        Destroy(trailHolder, 0.6f);
        toy.Root.localScale = Vector3.one;
        toy.Release(_beltY);
        _toys.Add(toy);
        PlaySfx(_sounds.HazardDrop);
        ElfArt.Sparkle(toy.Root.position + Vector3.up * 0.5f, new Color(0.3f, 0.9f, 0.2f));
    }
}
