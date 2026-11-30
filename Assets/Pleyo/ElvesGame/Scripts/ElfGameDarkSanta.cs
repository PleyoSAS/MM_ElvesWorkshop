using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dark Santa event (maps whose workshop has Dark Santa: an ElfSplineWalker): at _darkSantaTime of play he walks his
/// spline to the belt, a box appears in his hands and he drops it on the belt, _darkSantaBoxes times, then walks back.
/// The box (ElfToy.IsHazard) must be avoided: only the Wrap machine may take it (black gift); if a claw loads it, it
/// beeps, then a glass tube comes down from the ceiling over the sleighs, widens above that sleigh, sucks every gift out
/// of it (they no longer count) and goes back up out of view.
/// </summary>
public partial class ElfGame
{
    [Header("Villain event (le méchant: the dark ghost)")]
    [SerializeField] bool _darkSanta = true;
    [Tooltip("Play time (seconds after \"Go!\") when Dark Santa comes.")]
    [SerializeField] float _darkSantaTime = 45f;
    [SerializeField] int _darkSantaBoxes = 2;
    [Tooltip("Seconds between two boxes (4 minimum).")]
    [SerializeField] float _darkSantaInterval = 4f;
    [Tooltip("Test: the scene turns grey while he is on stage; the boxes, their LED and the players' colors stay in color.")]
    [SerializeField] bool _darkSantaDesaturate = true;
    [Tooltip("Renderer features that draw the \"DarkSantaColor\" layer after post-processing (set up by the editor).")]
    [SerializeField] UnityEngine.Rendering.Universal.ScriptableRendererFeature[] _desatFeatures = new UnityEngine.Rendering.Universal.ScriptableRendererFeature[0];
    [Tooltip("Model of the box (Prefabs/HazardBox).")]
    [SerializeField] GameObject _hazardPrefab;

    ElfSplineWalker _santaWalker;
    bool _darkSantaStarted, _darkSantaActive, _darkSantaLights;
    float _darkSantaLightLevel, _darkSantaTitle;
    /// <summary>The event title is up (the HUD shakes it like the malfunction title).</summary>
    public bool DarkSantaTitle => _darkSantaTitle > 0f;
    readonly List<ElfToy> _heldHazards = new List<ElfToy>();
    readonly List<GameObject> _tubes = new List<GameObject>();

    /// <summary>Dark Santa is on stage (the malfunction waits for him).</summary>
    bool DarkSantaBusy => _darkSantaActive || _darkSantaLights || _santaActive || _roleSwitching; // any character event (villain or Santa)

    /// <summary>Once per frame while playing.</summary>
    void UpdateDarkSanta(float elapsed)
    {
        // While he is on stage, the room lights blink red like during the malfunction (lights only, no shaking).
        float target = _darkSantaActive ? 1f : 0f;
        if (target > 0f && !_darkSantaLights) { StartTremor(); _darkSantaLights = true; }
        if (_darkSantaLights)
        {
            _darkSantaLightLevel = Mathf.MoveTowards(_darkSantaLightLevel, target, Time.deltaTime);
            Tremor(_darkSantaLightLevel, 0f);
            if (_darkSantaLightLevel <= 0f) { StopTremor(); _darkSantaLights = false; }
        }
        // Test: grey scene while he is on stage.
        float grey = _darkSantaDesaturate && _darkSantaActive && _darkSantaAnnounced ? 1f : 0f;
        if (grey > 0f || _desat > 0f) SetDesaturation(Mathf.MoveTowards(_desat, grey, Time.deltaTime / 0.8f));
        if (!_darkSanta || _darkSantaStarted || elapsed < _darkSantaTime || _santaActive || MalfunctionActive || _roleSwitching || _sneakActive) return; // waits for the other events
        _darkSantaStarted = true;
        StopAlienWatching(); // he was watching from behind the window: leaves for his own event
        if (_santaWalker == null && _workshop != null) _santaWalker = FindWalker(ElfSplineWalker.WalkerRole.Villain);
        if (_santaWalker == null) return;
        if (_giftPile != null) { StartCoroutine(AlienHoverRoutine()); return; } // ring map: floats over the gift pile
        if (_santaWalker.Spline == null) return;
        StartCoroutine(DarkSantaRoutine());
    }

    IEnumerator DarkSantaRoutine()
    {
        _darkSantaActive = true;
        Transform santa = _santaWalker.transform;
        if (_santaWalker.AppearFade && _santaWalker.AppearByTube)
        {
            // Announced 2 s before his tube comes down ("The villain is here!", the scene turns grey).
            _darkSantaAnnounced = true;
            _darkSantaTitle = 2.8f;
            yield return new WaitForSeconds(2f);
            yield return TubeAppear(_santaWalker);
            PlaySfx(_sounds.VillainHere); // "I'm here!"
        }
        else if (_santaWalker.AppearFade) { yield return _santaWalker.Appear(); PlaySfx(_sounds.VillainHere); } // fades in, "I'm here!"
        _santaWalker.StartWalk(false);
        // Announced at the 3rd point of his path ("Dark Santa is here!", the scene turns grey).
        int points = _santaWalker.Spline.PointCount;
        float announceAt = points > 2 ? 2f / (points - 1) : 0f;
        if (!_darkSantaAnnounced) // (already announced before his tube)
        {
            while (_santaWalker.IsWalking && _santaWalker.Progress < announceAt) yield return null;
            _darkSantaAnnounced = true;
            _darkSantaTitle = 2.8f;
        }
        while (_santaWalker.IsWalking) yield return null;

        // At the belt: face it, laugh, drop the boxes.
        float s = NearestBeltS(santa.position);
        Pose belt = ElfPath.At(s);
        Vector3 drop = belt.position + belt.rotation * new Vector3(0f, _beltY, 0f);
        Vector3 look = drop - santa.position;
        look.y = 0f;
        Quaternion from = santa.rotation, to = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : santa.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f) { santa.rotation = Quaternion.Slerp(from, to, t); yield return null; }
        PlaySfx(_sounds.DarkSantaLaugh);
        for (int k = 0; k < Mathf.Max(1, _darkSantaBoxes); k++)
        {
            if (k > 0) yield return new WaitForSeconds(Mathf.Max(4f, _darkSantaInterval));
            yield return DropBox(santa, s);
        }
        yield return new WaitForSeconds(0.8f);
        _santaWalker.StartWalk(true); // back along the spline
        while (_santaWalker.IsWalking) yield return null;
        if (_santaWalker.AppearFade) yield return _santaWalker.AppearByTube ? TubeVanish(_santaWalker) : _santaWalker.Vanish();
        EndVillain();
    }

    /// <summary>Event over: the boxes still around (belt, claw, sleighs) stop blinking.</summary>
    void EndVillain()
    {
        _darkSantaActive = false;
        _darkSantaAnnounced = false;
        foreach (ElfToy toy in _toys) if (toy.IsHazard) toy.StopBeacon();
        foreach (ElfToy toy in ElfToy.ByRoot.Values) if (toy.IsHazard) toy.StopBeacon();
        foreach (ElfStation station in _stations) if (station.Held != null && station.Held.IsHazard) station.Held.StopBeacon();
    }
    bool _darkSantaAnnounced;

    /// <summary>A box appears in his hands (pop), then flies in an arc onto the belt at s. Golden: Santa's special gift
    /// (faster, golden trail and stars), else the villain's trap box.</summary>
    IEnumerator DropBox(Transform santa, float s, bool golden = false)
    {
        ElfToy toy = new ElfToy();
        toy.Init(_world, s, _beltY, _spawned++ % 2);
        if (golden) toy.MakeGolden(); else toy.MakeHazard(_hazardPrefab);
        Color fx = golden ? new Color(1f, 0.8f, 0.25f) : new Color(0.3f, 0.9f, 0.2f);
        float pop = golden ? 0.25f : 0.5f, hold = golden ? 0.1f : 0.5f, fly = golden ? 0.7f : 0.9f;
        toy.Hold();
        _heldHazards.Add(toy);
        Animator animator = santa.GetComponentInChildren<Animator>();
        Bounds body = ElfArt.GetBounds(santa.gameObject);
        float held = Mathf.Max(1.4f, body.size.y * 0.25f); // bigger in a giant's hands
        // In front of him at hand height, never inside his body: clear of his belly by half the held box.
        float belly = Mathf.Min(Mathf.Max(body.extents.x, body.extents.z) * 0.55f, body.size.y * 0.18f), halfBox = held * ElfToy.BoxSize * 0.55f;
        System.Func<Vector3> hands = () =>
        {
            float y = body.size.y * 0.42f;
            if (animator != null && animator.isHuman)
            {
                Transform l = animator.GetBoneTransform(HumanBodyBones.LeftHand), r = animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (l != null && r != null) y = (l.position.y + r.position.y) * 0.5f - santa.position.y;
            }
            Vector3 forward = santa.forward;
            forward.y = 0f;
            return santa.position + Vector3.up * y + forward.normalized * (belly + halfBox);
        };
        ElfArt.Sparkle(hands(), fx);
        for (float t = 0f; t < 1f; t += Time.deltaTime / pop)
        {
            if (toy.Root == null) yield break;
            toy.Root.position = hands();
            toy.Root.localScale = Vector3.one * held * (1f - Mathf.Pow(1f - t, 3f));
            yield return null;
        }
        for (float t = 0f; t < hold; t += Time.deltaTime) { if (toy.Root == null) yield break; toy.Root.position = hands(); yield return null; }
        Vector3 start = hands();
        // Lands in a gap of the belt (where no toy will be when it lands).
        s = FreeBeltS(s, _beltSpeed * _pace * _flow * fly);
        toy.X = s;
        // Thick dark trail along the throw.
        GameObject trailHolder = new GameObject("ThrowTrail");
        trailHolder.transform.SetParent(toy.Root, false);
        trailHolder.transform.localPosition = new Vector3(0f, ElfToy.SIZE * 0.4f, 0f);
        if (golden) ElfArt.Trail(trailHolder, 1.1f, 0.45f, new Color(1f, 0.85f, 0.3f, 0.85f), new Color(1f, 0.95f, 0.7f, 0f));
        else ElfArt.Trail(trailHolder, 1.1f, 0.45f, new Color(0.35f, 1f, 0.25f, 0.85f), new Color(0.05f, 0.2f, 0.03f, 0f));
        for (float t = 0f; t < 1f; t += Time.deltaTime / fly)
        {
            if (toy.Root == null) yield break;
            Pose belt = ElfPath.At(s);
            Vector3 drop = belt.position + belt.rotation * new Vector3(0f, _beltY, 0f);
            toy.Root.position = Vector3.Lerp(start, drop, t) + Vector3.up * (4f * 2f * t * (1f - t));
            toy.Root.rotation = Quaternion.Euler(0f, t * 540f, 0f) * belt.rotation;
            toy.Root.localScale = Vector3.one * Mathf.Lerp(held, 1f, t);
            yield return null;
        }
        if (toy.Root == null) yield break;
        _heldHazards.Remove(toy);
        trailHolder.GetComponent<TrailRenderer>().emitting = false;
        Destroy(trailHolder, 0.6f);
        toy.Root.localScale = Vector3.one;
        toy.Release(_beltY);
        _toys.Add(toy);
        PlaySfx(golden ? _sounds.GoldenDrop : _sounds.HazardDrop);
        ElfArt.Sparkle(toy.Root.position + Vector3.up * 0.5f, fx);
    }

    /// <summary>Nearest belt distance to s with no toy closer than a box and a half once the toys moved by "ahead".</summary>
    /// <summary>Strict: only within "range" of s, NaN when there is no gap there.</summary>
    float FreeBeltS(float s, float ahead, float range = 6f, bool strict = false, bool reserve = true)
    {
        float gap = ElfToy.BoxSize * 2f;
        float speed = Mathf.Max(0.01f, _beltSpeed * _pace * _flow);
        float landing = Time.time + ahead / speed;
        _dropsInFlight.RemoveAll(d => Time.time > d.y + 3f);
        int steps = Mathf.CeilToInt(range / 0.2f) * 2;
        for (int i = 0; i < steps; i++)
        {
            float c = s + (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 0.2f;
            if (c < _spawnX + gap + 0.6f || c > _endX - 2f) continue; // clear of the spawner (new boxes come out there)
            bool free = true;
            // Every toy on the belt (moving: where it will be when the box lands; held or stopped: where it is) and the
            // boxes still flying to the belt (where they will be by then).
            foreach (ElfToy toy in _toys)
                if (Mathf.Abs(toy.X + (toy.IsMoving ? ahead : 0f) - c) < gap) { free = false; break; }
            if (free)
                foreach (Vector2 d in _dropsInFlight)
                    if (Mathf.Abs(d.x + speed * Mathf.Max(0f, landing - d.y) - c) < gap) { free = false; break; }
            if (free) { if (reserve) _dropsInFlight.Add(new Vector2(c, landing)); return c; }
        }
        if (strict) return float.NaN;
        if (reserve) _dropsInFlight.Add(new Vector2(s, landing));
        return s;
    }

    // Boxes thrown / dropped onto the belt and still in the air: (belt distance, landing time).
    readonly List<Vector2> _dropsInFlight = new List<Vector2>();

    float NearestBeltS(Vector3 p)
    {
        float best = _spawnX + 1f, bestD = float.MaxValue;
        for (float s = _spawnX + 1f; s < _endX - 1f; s += 0.25f)
        {
            Vector3 d = ElfPath.At(s).position - p;
            d.y = 0f;
            if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = s; }
        }
        return best;
    }

    /// <summary>Called when a claw drops the box in a sleigh.</summary>
    void OnHazardLoaded(ElfToy toy, ElfStation claw, Transform sleigh)
    {
        PlaySfx(_sounds.HazardLoaded);
        if (toy.Beacon != null) toy.Beacon.Rate = 8f; // panic blinking
        if (sleigh == null) sleigh = _giftPile; // several screens: gifts go to the pile on the socle
        if (sleigh == null) return;
        // Socle pile (several screens): traps reaching it before the tube sucks make one tube pass, PILE_VACUUM gifts each.
        if (sleigh == _giftPile && _pileTraps++ > 0) return;
        // One tube at a time: a sleigh loaded meanwhile waits for it (it goes there next).
        _vacuumQueue.Add(new KeyValuePair<ElfStation, Transform>(claw, sleigh));
        if (!_vacuumBusy) StartCoroutine(VacuumRoutine());
    }

    readonly List<KeyValuePair<ElfStation, Transform>> _vacuumQueue = new List<KeyValuePair<ElfStation, Transform>>();
    bool _vacuumBusy;
    const int PILE_VACUUM = 10; // gifts sucked from the socle pile per trap (several screens)
    int _pileTraps; // traps on the socle pile waiting for the tube (one pass for all)
    int _pileVacuums; // tube passes over the socle pile this game (from the 2nd one: straight to it, no circling)

    /// <summary>Glass tube: comes down from the ceiling on the left of the sleighs, slides above the loaded sleigh,
    /// widens, sucks every gift of it (cartoon: up, spinning, shrinking), narrows and goes back up out of view.</summary>
    IEnumerator VacuumRoutine()
    {
        _vacuumBusy = true;
        yield return new WaitForSeconds(1f); // the box beeps
        GameObject tube = null;
        Transform t0 = null;
        float roof = 0f, ceiling = 0f, low = 0f;
        while (_vacuumQueue.Count > 0)
        {
            ElfStation claw = _vacuumQueue[0].Key;
            Transform sleigh = _vacuumQueue[0].Value;
            _vacuumQueue.RemoveAt(0);
            if (sleigh == null) continue;
            Bounds sb = ElfArt.GetBounds(sleigh.gameObject);
            Vector3 above = new Vector3(sb.center.x, sb.max.y, sb.center.z);
            // Along the belt as seen by the camera (the sleigh model may be turned): comes from the left of the row.
            Vector3 along = ElfPath.Tangent(NearestBeltS(sleigh.position));
            along.y = 0f;
            along.Normalize();
            Vector3 side = sleigh == _giftPile ? Vector3.zero : along * -6f; // socle: comes straight down above it
            float hover = above.y + 4.5f;
            low = above.y + 1.6f;
            if (tube == null)
            {
                tube = BuildTube();
                _tubes.Add(tube);
                t0 = tube.transform;
                ceiling = above.y + 22f;
                roof = above.y + 13f;
                // It breaks through the roof (debris and dust for a while), comes down on the left of the sleighs.
                RoofBreak(new Vector3(above.x + side.x, roof, above.z + side.z), 2.5f);
                yield return Move(t0, above + side + Vector3.up * (ceiling - above.y), above + side + Vector3.up * (hover - above.y), 1.3f, 1f, 1f);
            }
            else yield return Move(t0, t0.position, new Vector3(t0.position.x, hover, t0.position.z), 0.5f, 1f, 1f); // same tube, next sleigh
            yield return Vacuum(t0, claw, sleigh, side, hover, low);
        }
        if (tube != null)
        {
            // Back up through the roof (debris falls again).
            RoofBreak(new Vector3(t0.position.x, roof, t0.position.z), 2.5f);
            yield return Move(t0, t0.position, t0.position + Vector3.up * (ceiling - low), 1.6f, 1f, 1f);
            _tubes.Remove(tube);
            Destroy(tube);
        }
        _vacuumBusy = false;
        if (_vacuumQueue.Count > 0) StartCoroutine(VacuumRoutine()); // loaded while it was leaving
    }

    /// <summary>The tube hesitates over the row (back and forth, soot falling), settles over the sleigh, low and wide,
    /// sucks every gift of it and narrows again.</summary>
    IEnumerator Vacuum(Transform t0, ElfStation claw, Transform sleigh, Vector3 side, float hover, float low)
    {
        Bounds sb = ElfArt.GetBounds(sleigh.gameObject);
        Vector3 above = new Vector3(sb.center.x, sb.max.y, sb.center.z);
        ParticleSystem soot = Soot(t0);
        bool atPile = sleigh == _giftPile;
        Vector3 target = new Vector3(above.x, hover, above.z);
        if (atPile && _pileVacuums++ > 0)
        {
            // Socle, 2nd pass or more: already seen searching, it comes down straight over the pile (shorter, so it is
            // gone before the next event, e.g. Santa's golden gifts).
        }
        else if (atPile)
        {
            // Socle (several screens), 1st pass: it circles around the pile once, then settles over it.
            float radius = _pileRadius + 1.4f;
            yield return Move(t0, t0.position, target + Vector3.right * radius, 0.35f, 1f, 1f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.9f)
            {
                float a = Mathf.SmoothStep(0f, Mathf.PI * 2f, t);
                t0.position = target + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                yield return null;
            }
            yield return Move(t0, t0.position, target, 0.3f, 1f, 1f);
        }
        else
        {
            Vector3 right = -side.normalized;
            yield return Move(t0, t0.position, target + right * 2.6f, 0.8f, 1f, 1f);
            yield return Move(t0, t0.position, target - right * 1.6f, 0.6f, 1f, 1f);
            yield return Move(t0, t0.position, target + right * 0.6f, 0.4f, 1f, 1f);
            yield return Move(t0, t0.position, target, 0.3f, 1f, 1f);
        }
        // The sleigh may have slid along the row meanwhile: aim at where it is now.
        sb = ElfArt.GetBounds(sleigh.gameObject);
        above = new Vector3(sb.center.x, sb.max.y, sb.center.z);
        yield return Move(t0, t0.position, new Vector3(above.x, hover, above.z), 0.25f, 1f, 1f);
        soot.Stop();
        Destroy(soot.gameObject, 2f);
        yield return Move(t0, t0.position, new Vector3(above.x, low, above.z), 0.5f, 1f, 1.8f);

        // Suck every gift of the sleigh.
        PlaySfx(_sounds.Vacuum);
        Transform pile = sleigh.Find("Pile") ?? sleigh;
        List<Transform> gifts = new List<Transform>();
        foreach (Transform child in pile) if (ElfToy.ByRoot.ContainsKey(child)) gifts.Add(child);
        if (atPile)
        {
            // The last gifts thrown (top of the pile), at most PILE_VACUUM: their spots get filled again.
            int take = PILE_VACUUM * Mathf.Max(1, _pileTraps);
            _pileTraps = 0; // a trap landing from now on brings the tube back
            if (gifts.Count > take) gifts.RemoveRange(0, gifts.Count - take);
            gifts.Reverse();
            _pileCount = Mathf.Max(0, _pileCount - gifts.Count);
        }
        List<Vector3> starts = new List<Vector3>();
        bool[] trails = new bool[gifts.Count];
        foreach (Transform g in gifts)
        {
            starts.Add(g.position);
            ElfToy gift = ElfToy.ByRoot[g];
            if (gift.Finished) Gifts = Mathf.Max(0, Gifts - (gift.IsGolden ? 2 : 1));
            else if (!gift.IsHazard) UnfinishedLoaded = Mathf.Max(0, UnfinishedLoaded - 1);
        }
        if (claw != null) claw.EmptySleigh(sleigh);
        float suck = 1.8f + gifts.Count * 0.18f;
        for (float t = 0f; t < suck; t += Time.deltaTime)
        {
            for (int i = 0; i < gifts.Count; i++)
            {
                if (gifts[i] == null) continue;
                float k = Mathf.Clamp01((t - i * 0.18f) / 1.6f); // slow enough to watch each gift go
                if (k <= 0f) continue;
                if (!trails[i]) { trails[i] = true; AddTrail(gifts[i]); }
                Vector3 mouth = t0.position + Vector3.up * 0.3f;
                Vector3 p = Vector3.Lerp(starts[i], mouth, k * k) + Vector3.up * (k > 0.9f ? (k - 0.9f) * 60f : 0f);
                float a = k * 12f + i;
                gifts[i].position = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (1f - k) * 0.6f;
                gifts[i].Rotate(0f, 900f * Time.deltaTime, 0f, Space.World);
                // Original size (as parked); a trail follows it up the tube.
                if (k >= 1f) { ElfToy.ByRoot.TryGetValue(gifts[i], out ElfToy gone); gone?.Destroy(); gifts[i] = null; }
            }
            yield return null;
        }
        foreach (Transform g in gifts) if (g != null && ElfToy.ByRoot.TryGetValue(g, out ElfToy left)) left.Destroy();

        yield return Move(t0, t0.position, t0.position, 0.4f, 1.8f, 1f); // narrows
    }


    /// <summary>Cartoon plastic vacuum tube: tinted glass body, glossy yellow bands, a fat red nozzle with a ring of
    /// bulbs, bright lights inside so the sucked gifts can be seen. Pivot at the nozzle (bottom).</summary>
    GameObject BuildTube()
    {
        const float LENGTH = 16f;
        GameObject tube = new GameObject("VacuumTube");
        Transform t = tube.transform;
        Material glass = ElfArt.Transparent(ElfArt.Mat(new Color(0.55f, 0.85f, 1f)));
        // Brighter, more opaque glass with a purple inner glow: stands out from the room (and from the grey scene).
        glass.SetColor("_BaseColor", new Color(0.65f, 1f, 0.6f, 0.55f));
        glass.SetFloat("_Smoothness", 0.97f);
        glass.EnableKeyword("_EMISSION");
        glass.SetColor("_EmissionColor", new Color(0.15f, 0.55f, 0.12f));
        GameObject pipe = ElfArt.Prim(PrimitiveType.Cylinder, t, new Vector3(0f, LENGTH * 0.5f, 0f), new Vector3(1.3f, LENGTH * 0.5f, 1.3f), Color.white, "Glass");
        pipe.GetComponent<Renderer>().sharedMaterial = glass;
        Material plastic = new Material(ElfArt.Mat(Color.white));
        plastic.SetFloat("_Smoothness", 0.85f);
        System.Func<Color, Material> glossy = c => { Material m = new Material(plastic); m.color = c; return m; };
        Material yellow = glossy(new Color(0.8f, 0.82f, 0.86f)), red = glossy(new Color(0.72f, 0.74f, 0.78f)); // chrome: the villain tube
        foreach (Material chrome in new[] { yellow, red }) { chrome.SetFloat("_Metallic", 1f); chrome.SetFloat("_Smoothness", 0.92f); }
        // Neon purple rings between the black bands: outline the tube against the room.
        Material neon = glossy(new Color(0.3f, 1f, 0.2f));
        neon.EnableKeyword("_EMISSION");
        neon.SetColor("_EmissionColor", new Color(0.6f, 3.2f, 0.4f));
        for (float y = 2.2f; y < LENGTH; y += 2.4f)
        {
            ElfArt.Prim(PrimitiveType.Cylinder, t, new Vector3(0f, y, 0f), new Vector3(1.42f, 0.12f, 1.42f), Color.white, "Band").GetComponent<Renderer>().sharedMaterial = yellow;
            ElfArt.Prim(PrimitiveType.Cylinder, t, new Vector3(0f, y + 1.2f, 0f), new Vector3(1.36f, 0.04f, 1.36f), Color.white, "Neon").GetComponent<Renderer>().sharedMaterial = neon;
        }
        ElfArt.Prim(PrimitiveType.Cylinder, t, new Vector3(0f, 0.25f, 0f), new Vector3(1.9f, 0.25f, 1.9f), Color.white, "Nozzle").GetComponent<Renderer>().sharedMaterial = red;
        ElfArt.Prim(PrimitiveType.Cylinder, t, new Vector3(0f, 0.02f, 0f), new Vector3(1.5f, 0.03f, 1.5f), new Color(0.08f, 0.08f, 0.1f), "Mouth");
        // Ring of glowing bulbs around the nozzle.
        Material bulb = glossy(new Color(0.9f, 0.05f, 0.03f));
        bulb.EnableKeyword("_EMISSION");
        bulb.SetColor("_EmissionColor", new Color(2.2f, 0.04f, 0.02f)); // red bulbs on the black nozzle (saturated: no white bloom)
        for (int i = 0; i < 10; i++)
        {
            float a = i * Mathf.PI * 2f / 10f;
            ElfArt.Prim(PrimitiveType.Sphere, t, new Vector3(Mathf.Cos(a) * 0.98f, 0.3f, Mathf.Sin(a) * 0.98f), Vector3.one * 0.16f, Color.white, "Bulb").GetComponent<Renderer>().sharedMaterial = bulb;
        }
        // Lights inside and under the nozzle.
        float[] heights = { -0.6f, 1.5f, 4f };
        foreach (float h in heights)
        {
            Light light = new GameObject("TubeLight").AddComponent<Light>();
            light.transform.SetParent(t, false);
            light.transform.localPosition = new Vector3(0f, h, 0f);
            light.type = LightType.Point;
            light.color = h < 0f ? new Color(0.75f, 0.95f, 1f) : new Color(0.45f, 1f, 0.4f); // purple glow inside, white under the nozzle
            light.range = h < 0f ? 5f : 5f;
            light.intensity = h < 0f ? 14f : 12f;
            light.shadows = LightShadows.None;
        }
        return tube;
    }


    /// <summary>Bright trail behind a sucked gift.</summary>
    static void AddTrail(Transform gift)
    {
        TrailRenderer trail = gift.gameObject.AddComponent<TrailRenderer>();
        trail.time = 0.35f;
        trail.startWidth = 0.5f;
        trail.endWidth = 0f;
        trail.minVertexDistance = 0.05f;
        Material m = new Material(ElfArt.TrailMaterial());
        m.SetColor("_BaseColor", new Color(0.7f, 0.95f, 1f, 1f));
        trail.sharedMaterial = m;
        trail.colorGradient = new Gradient
        {
            colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.5f, 0.85f, 1f), 1f) },
            alphaKeys = new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) }
        };
    }

    /// <summary>The tube breaks through the roof at "at": chunks of roof falling (spinning, with gravity) and dust,
    /// for "seconds".</summary>
    void RoofBreak(Vector3 at, float seconds)
    {
        GameObject root = new GameObject("RoofBreak");
        root.transform.position = at;
        // Chunks: small boxes of wood and plaster.
        ParticleSystem chunks = NewParticles(root.transform, "Chunks", seconds);
        ParticleSystem.MainModule main = chunks.main;
        main.startLifetime = 3.5f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.45f);
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 1.1f;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.2f, 0.12f), new Color(0.7f, 0.68f, 0.64f));
        ParticleSystem.EmissionModule emission = chunks.emission;
        emission.rateOverTime = 22f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
        ParticleSystem.ShapeModule shape = chunks.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 1.3f;
        shape.rotation = new Vector3(90f, 0f, 0f);
        ParticleSystem.RotationOverLifetimeModule spin = chunks.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
        ParticleSystemRenderer chunkRenderer = chunks.GetComponent<ParticleSystemRenderer>();
        chunkRenderer.renderMode = ParticleSystemRenderMode.Mesh;
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        chunkRenderer.mesh = cube.GetComponent<MeshFilter>().sharedMesh;
        Destroy(cube);
        chunkRenderer.sharedMaterial = ElfArt.Mat(new Color(0.42f, 0.28f, 0.18f));
        // Dust cloud.
        ParticleSystem dust = NewParticles(root.transform, "Dust", seconds);
        ParticleSystem.MainModule dm = dust.main;
        dm.startLifetime = 2.2f;
        dm.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.2f);
        dm.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
        dm.gravityModifier = 0.15f;
        // Dark, menacing smoke (no stars): black / purple puffs.
        dm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.04f, 0.08f, 0.03f, 0.85f), new Color(0.12f, 0.35f, 0.1f, 0.7f));
        dm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        ParticleSystem.EmissionModule de = dust.emission;
        de.rateOverTime = 18f;
        de.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });
        ParticleSystem.ShapeModule ds = dust.shape;
        ds.shapeType = ParticleSystemShapeType.Sphere;
        ds.radius = 1.2f;
        ParticleSystem.ColorOverLifetimeModule dc = dust.colorOverLifetime;
        dc.enabled = true;
        dc.color = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) } };
        ParticleSystem.SizeOverLifetimeModule dz = dust.sizeOverLifetime;
        dz.enabled = true;
        dz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.6f));
        dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = ElfArt.SmokeMaterial();
        // Red embers falling with the debris.
        ParticleSystem embers = NewParticles(root.transform, "Embers", seconds);
        ParticleSystem.MainModule em = embers.main;
        em.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
        em.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f);
        em.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
        em.gravityModifier = 0.5f;
        em.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.15f, 0.05f, 1f), new Color(1f, 0.45f, 0.1f, 1f));
        ParticleSystem.EmissionModule ee = embers.emission;
        ee.rateOverTime = 25f;
        ee.SetBursts(new[] { new ParticleSystem.Burst(0f, 30) });
        ParticleSystem.ShapeModule es = embers.shape;
        es.shapeType = ParticleSystemShapeType.Sphere;
        es.radius = 1f;
        embers.GetComponent<ParticleSystemRenderer>().sharedMaterial = ElfArt.SmokeMaterial();
        chunks.Play();
        dust.Play();
        embers.Play();
        Destroy(root, seconds + 4f);
    }

    /// <summary>Black soot falling from the tube while it looks for its sleigh.</summary>
    ParticleSystem Soot(Transform tube)
    {
        ParticleSystem soot = NewParticles(tube, "Soot", 0f);
        soot.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        ParticleSystem.MainModule main = soot.main;
        main.loop = true;
        main.startLifetime = 1.4f;
        main.startSpeed = 0.3f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.28f);
        main.gravityModifier = 0.6f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.02f, 0.02f, 0.03f, 1f), new Color(0.15f, 0.12f, 0.18f, 1f));
        ParticleSystem.EmissionModule emission = soot.emission;
        emission.rateOverTime = 45f;
        ParticleSystem.ShapeModule shape = soot.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.9f;
        shape.rotation = new Vector3(90f, 0f, 0f);
        soot.GetComponent<ParticleSystemRenderer>().sharedMaterial = ElfArt.SmokeMaterial();
        soot.Play();
        return soot;
    }

    /// <summary>Particle system under parent, stopped, emitting for "seconds" (0: looping).</summary>
    static ParticleSystem NewParticles(Transform parent, string name, float seconds)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = seconds <= 0f;
        if (seconds > 0f) main.duration = seconds;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        return ps;
    }

    /// <summary>The villain arrives through the glass tube (2-4 screens): the tube breaks through the roof above the first
    /// point of his path, widens, he drops out of it (dark smoke where he lands) and the tube goes back up.</summary>
    IEnumerator TubeAppear(ElfSplineWalker walker, Vector3? at = null)
    {
        Transform g = walker.transform;
        Vector3 spot = at ?? walker.Spline.Evaluate(0f);
        float h = walker.Height, width = TubeWidth(walker);
        float mouth = spot.y + h + 1.2f, ceiling = spot.y + h + 18f;
        GameObject tube = BuildTube();
        _tubes.Add(tube);
        Transform t0 = tube.transform;
        RoofBreak(spot + Vector3.up * (h + 9f), 2.5f);
        yield return Move(t0, new Vector3(spot.x, ceiling, spot.z), new Vector3(spot.x, mouth, spot.z), 1.3f, 1f, width);
        PlaySfx(_sounds.Vacuum);
        // UFO beam (cone of light down to the floor), then he floats down in it.
        GameObject beam = UfoBeam(new Vector3(spot.x, mouth, spot.z), spot, h);
        yield return new WaitForSeconds(0.35f);
        Vector3 scale = g.localScale;
        g.position = new Vector3(spot.x, mouth - h * 0.6f, spot.z);
        walker.ShowNow();
        Vector3 top = g.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.3f)
        {
            g.position = Vector3.Lerp(top, spot, Mathf.SmoothStep(0f, 1f, t));
            g.rotation *= Quaternion.Euler(0f, 220f * Time.deltaTime * (1f - t), 0f); // slow spin, settling
            yield return null;
        }
        g.position = spot;
        walker.DarkBurst();
        StartCoroutine(FadeBeam(beam, 0.8f));
        // Landing squash.
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            float s = Mathf.Sin(t * Mathf.PI) * 0.18f * (1f - t);
            g.localScale = new Vector3(scale.x * (1f + s), scale.y * (1f - s), scale.z * (1f + s));
            yield return null;
        }
        g.localScale = scale;
        StartCoroutine(TubeLeave(tube, t0, ceiling, width));
    }

    /// <summary>He leaves sucked up by the glass tube (back at the first point of his path), then the tube goes up.</summary>
    IEnumerator TubeVanish(ElfSplineWalker walker)
    {
        Transform g = walker.transform;
        Vector3 spot = g.position;
        float h = walker.Height, width = TubeWidth(walker);
        float mouth = spot.y + h + 1.2f, ceiling = spot.y + h + 18f;
        GameObject tube = BuildTube();
        _tubes.Add(tube);
        Transform t0 = tube.transform;
        RoofBreak(spot + Vector3.up * (h + 9f), 2.5f);
        yield return Move(t0, new Vector3(spot.x, ceiling, spot.z), new Vector3(spot.x, mouth, spot.z), 1.3f, 1f, width);
        PlaySfx(_sounds.Vacuum);
        GameObject beam = UfoBeam(new Vector3(spot.x, mouth, spot.z), spot, h); // UFO beam lifts him
        walker.DarkBurst();
        Vector3 scale = g.localScale;
        Quaternion rotation = g.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.1f)
        {
            float k = t * t;
            g.position = Vector3.Lerp(spot, new Vector3(spot.x, mouth + h, spot.z), k);
            g.localScale = scale * Mathf.Lerp(1f, 0.35f, k);
            g.rotation = rotation * Quaternion.Euler(0f, t * 720f, 0f);
            yield return null;
        }
        walker.HideNow();
        StartCoroutine(FadeBeam(beam, 0.6f));
        g.position = spot;
        g.localScale = scale;
        g.rotation = rotation;
        yield return TubeLeave(tube, t0, ceiling, width);
    }

    /// <summary>UFO beam: a see-through glowing cone from the tube mouth to the floor, a spot light inside and a glow
    /// on the floor (green: the alien's theme).</summary>
    GameObject UfoBeam(Vector3 mouth, Vector3 ground, float h)
    {
        GameObject root = new GameObject("UfoBeam");
        root.transform.position = ground;
        float height = Mathf.Max(0.5f, mouth.y - ground.y), bottom = Mathf.Max(1.2f, h * 0.45f), topR = 0.7f;
        const int SEG = 28;
        Vector3[] v = new Vector3[SEG * 2 + 2];
        Color[] c = new Color[v.Length];
        int[] tri = new int[SEG * 6];
        for (int i = 0; i <= SEG; i++)
        {
            float a = i * Mathf.PI * 2f / SEG;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v[i * 2] = d * bottom;
            v[i * 2 + 1] = d * topR + Vector3.up * height;
            c[i * 2] = new Color(1f, 1f, 1f, 0.15f);
            c[i * 2 + 1] = new Color(1f, 1f, 1f, 0.55f);
            if (i == SEG) break;
            int k = i * 6, b = i * 2;
            tri[k] = b; tri[k + 1] = b + 1; tri[k + 2] = b + 2;
            tri[k + 3] = b + 1; tri[k + 4] = b + 3; tri[k + 5] = b + 2;
        }
        Mesh mesh = new Mesh { name = "UfoCone", vertices = v, colors = c, triangles = tri };
        mesh.RecalculateBounds();
        GameObject cone = new GameObject("Cone");
        cone.transform.SetParent(root.transform, false);
        cone.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = cone.AddComponent<MeshRenderer>();
        Material m = new Material(ElfArt.TrailMaterial());
        m.SetColor("_BaseColor", new Color(0.45f, 1f, 0.6f, 1f));
        m.SetFloat("_Cull", 0f); // both sides
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Floor glow.
        GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(glow.GetComponent<Collider>());
        glow.transform.SetParent(root.transform, false);
        glow.transform.localPosition = Vector3.up * 0.04f;
        glow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        glow.transform.localScale = Vector3.one * bottom * 3f;
        Material gm = new Material(ElfArt.SmokeMaterial());
        gm.SetColor("_BaseColor", new Color(0.4f, 1f, 0.55f, 0.6f));
        glow.GetComponent<Renderer>().sharedMaterial = gm;
        // Light cone.
        Light spot = new GameObject("BeamLight").AddComponent<Light>();
        spot.transform.SetParent(root.transform, false);
        spot.transform.position = mouth;
        spot.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        spot.type = LightType.Spot;
        spot.color = new Color(0.45f, 1f, 0.6f);
        spot.range = height + 4f;
        spot.spotAngle = Mathf.Clamp(2f * Mathf.Atan2(bottom * 1.4f, height) * Mathf.Rad2Deg, 20f, 120f);
        spot.intensity = 60f;
        spot.shadows = LightShadows.None;
        // Grey scene: the players' button caps are drawn again in color after it (color layer), which put them over the
        // beam. The beam goes on that layer too, drawn after them (transparent pass), so a cap behind it stays behind.
        // It is then drawn twice (grey, then in color): each draw at about half its opacity.
        int colorLayer = LayerMask.NameToLayer(COLOR_LAYER);
        if (_desat > 0f && colorLayer >= 0)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = colorLayer;
            foreach (Material mat in new[] { m, gm }) { Color col = mat.GetColor("_BaseColor"); col.a *= 0.55f; mat.SetColor("_BaseColor", col); }
        }
        return root;
    }

    IEnumerator FadeBeam(GameObject beam, float seconds)
    {
        if (beam == null) yield break;
        Light light = beam.GetComponentInChildren<Light>();
        Renderer[] renderers = beam.GetComponentsInChildren<Renderer>();
        float intensity = light != null ? light.intensity : 0f;
        Color[] colors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) colors[i] = renderers[i].sharedMaterial.GetColor("_BaseColor");
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            if (beam == null) yield break;
            if (light != null) light.intensity = intensity * (1f - t);
            for (int i = 0; i < renderers.Length; i++) { Color col = colors[i]; col.a *= 1f - t; renderers[i].sharedMaterial.SetColor("_BaseColor", col); }
            yield return null;
        }
        Destroy(beam);
    }

    IEnumerator TubeLeave(GameObject tube, Transform t0, float ceiling, float width)
    {
        yield return Move(t0, t0.position, t0.position, 0.35f, width, 1f);
        RoofBreak(new Vector3(t0.position.x, t0.position.y + 8f, t0.position.z), 2.5f);
        yield return Move(t0, t0.position, new Vector3(t0.position.x, ceiling, t0.position.z), 1.4f, 1f, 1f);
        _tubes.Remove(tube);
        Destroy(tube);
    }

    /// <summary>Tube width (scale) to fit him: the tube is 1.3 m wide at scale 1.</summary>
    static float TubeWidth(ElfSplineWalker walker) { return Mathf.Clamp(walker.Height * 0.4f / 1.3f, 1.8f, 3.2f); }

    /// <summary>Moves (smooth) and scales the tube's width from widthFrom to widthTo.</summary>
    IEnumerator Move(Transform tube, Vector3 from, Vector3 to, float seconds, float widthFrom, float widthTo)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            if (tube == null) yield break;
            float k = Mathf.SmoothStep(0f, 1f, t);
            tube.position = Vector3.Lerp(from, to, k);
            float w = Mathf.Lerp(widthFrom, widthTo, k);
            tube.localScale = new Vector3(w, 1f, w);
            yield return null;
        }
        if (tube == null) yield break;
        tube.position = to;
        tube.localScale = new Vector3(widthTo, 1f, widthTo);
    }

    /// <summary>End of the game: the event stops (boxes in his hands, tubes removed).</summary>
    void StopDarkSanta()
    {
        if (_darkSantaLights) { StopTremor(); _darkSantaLights = false; _darkSantaLightLevel = 0f; }
        StopAllCoroutines();
        if (_santaWalker != null) _santaWalker.StopWalk();
        StopSneak(); // a sneak still on: his bubble and his copies go, the top HUD comes back
        foreach (ElfToy toy in _heldHazards) toy.Destroy();
        _heldHazards.Clear();
        foreach (GameObject tube in _tubes) if (tube != null) Destroy(tube);
        _tubes.Clear();
        _vacuumQueue.Clear();
        _pileTraps = 0;
        _pileVacuums = 0;
        _vacuumBusy = false;
        _darkSantaActive = false;
        _darkSantaAnnounced = false;
        SetDesaturation(0f);
    }
}
