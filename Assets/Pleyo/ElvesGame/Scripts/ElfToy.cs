using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>A toy on the conveyor: raw wooden block (from the spawner machine) -> carved toy (unpainted wood: Toy_05 or
/// Toy_03, alternately) -> painted (the toy's own colors; a player alone on Paint: its main color becomes the player
/// color) -> wrapped gift (Christmas present; same rule on Wrap) -> loaded on the sleigh by the claw. Glows with the jump
/// buttons when a machine transforms it. A toy that passes a station without being processed is "unfinished" for good
/// (grey + red "?"); toys nobody loads fall into the bin at the end of the line (physics, they pile up).</summary>
public class ElfToy
{
    public const int CARVE = 1, PAINT = 2, WRAP = 4, LOAD = 8;
    public const float SIZE = 1.1f;

    public Transform Root;
    public float X;
    public int Done;
    /// <summary>Spawn rank modulo KINDS; the machine owning it is the one of lane Kind % machines (ElfStation.OwnsKind).</summary>
    public int Kind;
    /// <summary>60 = lcm(1..5): teams of 1 to 5 machines get an even share of the toys.</summary>
    public const int KINDS = 60;
    public bool Unfinished;
    public int HandledStations;
    /// <summary>Number of the toy (logs).</summary>
    public int Id { get; private set; }
    static int _nextId;
    /// <summary>6-player screens: stations (bit = station index) that did their part on this toy.</summary>
    public int ChainHits;
    // 6-player screens: parts done / needed of each step (Carve, Paint, Wrap) before it counts as done.
    readonly int[] _parts = new int[3], _partsNeeded = new int[3];
    Vector3 _rawBase;
    GameObject[] _pips;
    int _pipsKey = -1;
    public bool IsMoving => _state == 0;
    /// <summary>0 to 1: the toys on the belt hop and wobble (machine malfunction shaking the belt).</summary>
    public static float Jolt;
    /// <summary>Size of the raw box (largest side, m) and scale of each stage relative to it (ElfGame > Toys).</summary>
    public static float BoxSize = SIZE * 0.8f, CarvedScale = 1f, PaintedScale = 1f, GiftScale = 1f;
    Vector3 _carvedBase, _giftBase;

    static readonly List<ElfToy> Glowing = new List<ElfToy>();
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    static MaterialPropertyBlock _block;

    int _state; // 0 on the belt, 1 held / parked (moved by others), 2 in the bin (physics)
    GameObject _raw, _carved, _gift;
    Renderer[] _carvedRenderers, _giftRenderers, _all, _rawRenderers;
    Material[][] _rawOpaque;
    Material[][] _carvedSource, _giftSource;
    TextMeshPro _mark;
    Color? _paintColor, _wrapColor;
    Color _carvedMain = Color.white, _giftMain = Color.white, _glowColor;
    float _glow;
    Light _glowLight;
    GameObject _ownerRing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Glowing.Clear(); GhostMaterials.Clear(); ByRoot.Clear(); _block = null; Jolt = 0f; _nextId = 0; }

    public void Init(Transform parent, float x, float beltY, int kind)
    {
        X = x;
        Kind = kind;
        Id = ++_nextId;
        Root = new GameObject("Toy").transform;
        Root.SetParent(parent, false);
        PlaceOnBelt(beltY);
        ElfAssets a = ElfArt.Assets;

        Quaternion facing = Root.rotation;
        Root.rotation = Quaternion.identity; // models measured upright (the ring turns the belt)
        _raw = Model(a != null ? a.RawBlock : null, "Raw", BoxSize, false, new Color(0.75f, 0.55f, 0.35f));
        int carvedIndex = a != null && a.CarvedToys != null && a.CarvedToys.Length > 0 ? kind % a.CarvedToys.Length : -1;
        _carved = Model(carvedIndex >= 0 ? a.CarvedToys[carvedIndex] : null, "Carved", SIZE, true, new Color(0.86f, 0.68f, 0.46f));
        int giftIndex = a != null && a.Presents != null && a.Presents.Length > 0 ? Random.Range(0, a.Presents.Length) : -1;
        _gift = Model(giftIndex >= 0 ? a.Presents[giftIndex] : null, "Gift", SIZE * 1.05f, false, new Color(0.85f, 0.1f, 0.2f));
        // Every stage as big as the raw wooden box (largest side).
        float boxSize = MaxSide(_raw);
        Match(_carved, boxSize);
        Match(_gift, boxSize);
        _carvedBase = _carved.transform.localScale;
        _giftBase = _gift.transform.localScale;
        _rawBase = _raw.transform.localScale;
        Root.rotation = facing;
        if (carvedIndex >= 0 && a.CarvedMainColors != null && carvedIndex < a.CarvedMainColors.Length) _carvedMain = a.CarvedMainColors[carvedIndex];
        if (giftIndex >= 0 && a.PresentMainColors != null && giftIndex < a.PresentMainColors.Length) _giftMain = a.PresentMainColors[giftIndex];

        _carvedRenderers = _carved.GetComponentsInChildren<Renderer>(true);
        _giftRenderers = _gift.GetComponentsInChildren<Renderer>(true);
        _carvedSource = Sources(_carvedRenderers);
        _giftSource = Sources(_giftRenderers);
        // Glow-capable copies of the raw block materials (the others are set by Refresh).
        _rawRenderers = _raw.GetComponentsInChildren<Renderer>(true);
        _rawOpaque = new Material[_rawRenderers.Length][];
        for (int i = 0; i < _rawRenderers.Length; i++) { SetMaterials(_rawRenderers[i], _rawRenderers[i].sharedMaterials, null, null, null); _rawOpaque[i] = _rawRenderers[i].sharedMaterials; }
        _mark = ElfArt.Label(Root, new Vector3(0f, SIZE + 0.7f, -0.3f), "?", 9f, new Color(1f, 0.2f, 0.2f));
        List<Renderer> all = new List<Renderer>();
        foreach (Renderer r in Root.GetComponentsInChildren<Renderer>(true))
            if (r.GetComponent<TMP_Text>() == null) all.Add(r);
        _all = all.ToArray();
        ByRoot[Root] = this;
        Refresh();
    }

    GameObject Model(GameObject prefab, string name, float size, bool byWidth, Color fallback)
    {
        Transform holder = new GameObject(name).transform;
        holder.SetParent(Root, false);
        if (prefab != null) ElfArt.Fit(prefab, holder, size, byWidth);
        else ElfArt.Prim(PrimitiveType.Cube, holder, new Vector3(0f, size * 0.5f, 0f), Vector3.one * size, fallback);
        foreach (Collider c in holder.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
        return holder.gameObject;
    }

    static float MaxSide(GameObject model)
    {
        Vector3 size = ElfArt.GetBounds(model).size;
        return Mathf.Max(size.x, Mathf.Max(size.y, size.z));
    }

    /// <summary>Scales a model holder (pivot at its bottom centre) so its largest side is size.</summary>
    static void Match(GameObject model, float size)
    {
        float current = MaxSide(model);
        if (current > 0.001f && size > 0.001f) model.transform.localScale *= size / current;
    }

    static Material[][] Sources(Renderer[] renderers)
    {
        Material[][] sources = new Material[renderers.Length][];
        for (int i = 0; i < renderers.Length; i++) sources[i] = renderers[i].sharedMaterials;
        return sources;
    }

    /// <summary>Glow-capable copies of the source materials; override replaces them all (unpainted wood); main + player
    /// recolor the model's main color.</summary>
    void SetMaterials(Renderer r, Material[] source, Material replace, Color? main, Color? player)
    {
        Material[] mats = new Material[source.Length];
        // Golden toy in a player's color (Santa's event): its other colors (ribbon, details) turn gold.
        bool goldRest = IsGolden && player != null && player.Value != Gold;
        for (int m = 0; m < mats.Length; m++) mats[m] = ElfArt.ToyMaterial(replace != null ? replace : source[m], main, player, goldRest);
        r.sharedMaterials = mats;
    }

    /// <summary>Machine step(s) done; playerColor (a player alone on the station): the main color of the painted toy /
    /// gift becomes the player color.</summary>
    public void Apply(int steps, Color? playerColor = null)
    {
        int added = steps & ~LOAD & ~Done;
        Done |= steps & ~LOAD;
        if (playerColor != null)
        {
            if ((added & PAINT) != 0) _paintColor = playerColor;
            if ((added & WRAP) != 0 && !IsHazard) _wrapColor = playerColor; // the hazard stays black
        }
        Refresh();
        if (added != 0 && !Ghost) ElfArt.Sparkle(Root.position + Vector3.up * SIZE * 0.6f, ElfArt.StepColors[ElfStation.FirstStep(added)]);
    }

    /// <summary>6-player screens: one part of a step (Carve, Paint or Wrap) by one machine; the step is done (Apply) at
    /// the needed-th part. In between, the toy shows how far it is: raw block cut down (carve), colors coming in (paint),
    /// paper rising around the toy (wrap). Once done, an extra part (another screen's machine) only recolors it.</summary>
    public void ApplyPart(int steps, int needed, Color color)
    {
        int s = Mathf.Clamp(ElfStation.FirstStep(steps & ~LOAD), 0, 2);
        int bit = 1 << s;
        if ((Done & bit) != 0 || needed <= 1)
        {
            _parts[s]++;
            if ((Done & bit) != 0)
            {
                // Step already done: this player's touch recolors it (paint / wrap) and sparkles.
                if (s == 1) _paintColor = color;
                if (s == 2 && !IsHazard && !IsGolden) _wrapColor = color;
                Refresh();
                if (!Ghost) ElfArt.Sparkle(Root.position + Vector3.up * SIZE * 0.6f, ElfArt.StepColors[s]);
                return;
            }
            Apply(steps, color);
            return;
        }
        _partsNeeded[s] = needed;
        _parts[s]++;
        if (s == 1) _paintColor = color;
        if (s == 2 && !IsHazard && !IsGolden) _wrapColor = color;
        if (_parts[s] >= needed) { Apply(steps, color); return; }
        Refresh();
        if (!Ghost) ElfArt.Sparkle(Root.position + Vector3.up * SIZE * 0.6f, ElfArt.StepColors[s]);
    }

    /// <summary>Parts of this step done on the toy (6-player screens).</summary>
    public int PartsDone(int steps) { return _parts[Mathf.Clamp(ElfStation.FirstStep(steps & ~LOAD), 0, 2)]; }

    /// <summary>Progress (0..1) of a step not done yet, by parts (6-player screens); 0 when no part.</summary>
    float Partial(int s) { return (Done & (1 << s)) != 0 || _partsNeeded[s] <= 1 ? 0f : Mathf.Clamp01((float)_parts[s] / _partsNeeded[s]); }

    /// <summary>6-player screens: one dot per machine of the screen, on the belt in front of the toy, in the player's color once his
    /// part is done (grey before). count 0 hides them. key: cheap change test (no update when the same).</summary>
    public void SetPips(int count, Color[] colors, bool[] done, int key)
    {
        if (key == _pipsKey) return;
        _pipsKey = key;
        if (count <= 0) { if (_pips != null) foreach (GameObject p in _pips) if (p != null) p.SetActive(false); return; }
        if (_pips == null || _pips.Length < count)
        {
            GameObject[] old = _pips;
            _pips = new GameObject[count];
            for (int i = 0; i < count; i++)
                _pips[i] = old != null && i < old.Length ? old[i] : ElfArt.Prim(PrimitiveType.Sphere, Root, Vector3.zero, Vector3.one * 0.2f, Color.grey, "Pip");
        }
        // In a row on the belt in front of the toy (camera side: not hidden by the machine heads).
        for (int i = 0; i < _pips.Length; i++)
        {
            bool on = i < count;
            _pips[i].SetActive(on);
            if (!on) continue;
            _pips[i].transform.localPosition = new Vector3((i - (count - 1) * 0.5f) * 0.36f, 0.16f, -0.8f);
            _pips[i].transform.localScale = Vector3.one * (done[i] ? 0.32f : 0.2f);
            ElfArt.SetColor(_pips[i], done[i] ? colors[i] : new Color(0.25f, 0.25f, 0.28f));
        }
    }

    /// <summary>Ghost toy (countdown): 75% transparent, transformed automatically by the machines it passes, not
    /// playable; becomes a normal toy at the start.</summary>
    public bool Ghost { get; private set; }

    public void SetGhost(bool ghost)
    {
        if (Ghost == ghost) return;
        Ghost = ghost;
        Refresh();
    }

    static readonly Dictionary<Material, Material> GhostMaterials = new Dictionary<Material, Material>();

    void ApplyGhostMaterials()
    {
        foreach (Renderer r in _all)
        {
            if (r == null) continue;
            Material[] mats = r.sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
            {
                if (mats[m] == null) continue;
                if (!GhostMaterials.TryGetValue(mats[m], out Material ghost) || ghost == null)
                {
                    GhostMaterials[mats[m]] = ghost = ElfArt.Transparent(mats[m]);
                    Color c = mats[m].HasProperty(BaseColorId) ? mats[m].GetColor(BaseColorId) : Color.white;
                    c.a *= 0.25f; // 75% transparent
                    ghost.SetColor(BaseColorId, c);
                }
                mats[m] = ghost;
            }
            r.sharedMaterials = mats;
        }
    }

    /// <summary>Lights the toy up like the jump buttons of the station that just transformed it (fades in 0.5 s).</summary>
    public void Glow(Color color)
    {
        _glowColor = color;
        _glow = 1f;
        if (_glowLight == null)
        {
            _glowLight = new GameObject("Glow").AddComponent<Light>();
            _glowLight.transform.SetParent(Root, false);
            _glowLight.transform.localPosition = new Vector3(0f, SIZE * 0.6f, -1f);
            _glowLight.type = LightType.Point;
            _glowLight.range = 3.5f;
            _glowLight.shadows = LightShadows.None;
        }
        _glowLight.color = color;
        if (!Glowing.Contains(this)) Glowing.Add(this);
        UpdateBlocks();
    }

    /// <summary>Fades the glowing toys (on the belt, in the claw or in the sleigh). Called once per frame by ElfGame.</summary>
    public static void TickGlows(float deltaTime)
    {
        for (int i = Glowing.Count - 1; i >= 0; i--)
        {
            ElfToy toy = Glowing[i];
            if (toy.Root == null) { Glowing.RemoveAt(i); continue; }
            toy._glow = Mathf.MoveTowards(toy._glow, 0f, deltaTime * 2f);
            toy.UpdateBlocks();
            if (toy._glow <= 0f) Glowing.RemoveAt(i);
        }
    }

    public void MarkUnfinished()
    {
        if (Unfinished)
            return;
        Unfinished = true;
        Refresh();
    }

    /// <summary>Colored ring under the toy: the player whose machine owns it at its next step (2+ machines on that
    /// step); null hides it.</summary>
    public void SetOwner(Color? color)
    {
        if (color == null) { if (_ownerRing != null) _ownerRing.SetActive(false); return; }
        if (_ownerRing == null) _ownerRing = ElfArt.Prim(PrimitiveType.Cylinder, Root, new Vector3(0f, 0.03f, 0f), new Vector3(1.5f, 0.03f, 1.5f), color.Value, "OwnerRing");
        _ownerRing.SetActive(true);
        ElfArt.SetColor(_ownerRing, color.Value);
    }

    /// <summary>Taken off the belt (claw); its position is then driven by the claw.</summary>

    /// <summary>Toy of a root (parked gifts in a sleigh: the vacuum finds them).</summary>
    public static readonly Dictionary<Transform, ElfToy> ByRoot = new Dictionary<Transform, ElfToy>();

    /// <summary>Dark Santa's box: the players avoid loading it. Every machine may work on it; a bot claw
    /// loads it with 25% risk per step done on it (BotRoll < BotLoadChance). Carved = a black sitting robot toy with a red
    /// light, painted = the robot in the player color, wrapped = black gift; a dark aura marks it at every stage.</summary>
    public bool IsHazard { get; private set; }
    public float BotRoll;
    public float BotLoadChance { get { int n = 0; for (int b = CARVE; b <= WRAP; b <<= 1) if ((Done & b) != 0) n++; return 0.25f * n; } }
    GameObject _robot;
    Renderer[] _robotBody;
    public bool Finished => !IsHazard && !Unfinished && (Done & (CARVE | PAINT | WRAP)) == (CARVE | PAINT | WRAP);

    /// <summary>Turns this toy into the hazard box: the raw block becomes the box model, the gift is wrapped in black.</summary>
    public void MakeHazard(GameObject boxPrefab)
    {
        IsHazard = true;
        BotRoll = Random.value;
        _wrapColor = new Color(0.07f, 0.07f, 0.09f);
        if (boxPrefab != null)
        {
            Quaternion facing = Root.rotation;
            Root.rotation = Quaternion.identity;
            for (int i = _raw.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(_raw.transform.GetChild(i).gameObject);
            ElfArt.Fit(boxPrefab, _raw.transform, BoxSize, true); // as wide as the raw boxes
            Root.rotation = facing;
            // The box's own LED is replaced by the beacon (same one on every stage).
            foreach (Transform part in _raw.GetComponentsInChildren<Transform>(true))
                if (part.name == "Led" || part.name == "LedBase" || part.name == "Antenna" || part.name == "LedLight") part.gameObject.SetActive(false);
            foreach (ElfBlinkLed old in _raw.GetComponentsInChildren<ElfBlinkLed>(true)) old.enabled = false;
        }
        BuildRobot();
        BuildBeacon();
        AddAura();
        _rawRenderers = _raw.GetComponentsInChildren<Renderer>(true);
        _rawOpaque = new Material[_rawRenderers.Length][];
        for (int i = 0; i < _rawRenderers.Length; i++) _rawOpaque[i] = _rawRenderers[i].sharedMaterials;
        List<Renderer> all = new List<Renderer>();
        foreach (Renderer r in Root.GetComponentsInChildren<Renderer>(true))
            if (r.GetComponent<TMP_Text>() == null) all.Add(r);
        _all = all.ToArray();
        Refresh();
    }

    /// <summary>Santa's special gift: a golden box with a halo of light and golden stars, kept at every stage and in the
    /// sleigh; wrapped in gold; counts as 2 gifts once finished.</summary>
    public bool IsGolden { get; private set; }
    static readonly Color Gold = new Color(0.78f, 0.55f, 0.14f); // deep gold: the station / player lights already make it shine

    public void MakeGolden()
    {
        IsGolden = true;
        _wrapColor = Gold;
        Material gold = new Material(ElfArt.Mat(Gold)) { name = "Golden" };
        gold.SetFloat("_Metallic", 0.45f);
        gold.SetFloat("_Smoothness", 0.45f);
        for (int i = 0; i < _rawRenderers.Length; i++)
        {
            Material[] mats = new Material[_rawOpaque[i].Length];
            for (int m = 0; m < mats.Length; m++) mats[m] = gold;
            _rawOpaque[i] = mats;
        }
        // Halo: warm light around it.
        Light halo = new GameObject("GoldHalo").AddComponent<Light>();
        halo.transform.SetParent(Root, false);
        halo.transform.localPosition = new Vector3(0f, SIZE * 0.6f, -0.4f);
        halo.type = LightType.Point;
        halo.color = new Color(1f, 0.82f, 0.4f);
        halo.range = 2.6f;
        halo.intensity = 3.5f;
        halo.shadows = LightShadows.None;
        // Golden stars twinkling around it (local: they stay with it in the claw and in the sleigh).
        GameObject go = new GameObject("GoldStars");
        go.transform.SetParent(Root, false);
        go.transform.localPosition = new Vector3(0f, SIZE * 0.5f, 0f);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.97f, 0.75f));
        main.gravityModifier = -0.05f;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 12f;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = SIZE * 0.6f;
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) } };
        ParticleSystemRenderer sparkle = ElfArt.Assets != null && ElfArt.Assets.SparklePrefab != null ? ElfArt.Assets.SparklePrefab.GetComponentInChildren<ParticleSystemRenderer>() : null;
        if (sparkle != null) go.GetComponent<ParticleSystemRenderer>().sharedMaterial = sparkle.sharedMaterial;
        ps.Play();
        List<Renderer> all = new List<Renderer>();
        foreach (Renderer r in Root.GetComponentsInChildren<Renderer>(true))
            if (r.GetComponent<TMP_Text>() == null && !(r is ParticleSystemRenderer)) all.Add(r);
        _all = all.ToArray();
        Refresh();
    }

    /// <summary>Carved stage of the hazard: a sitting robot toy (black, red eyes and antenna light), as big as a box.</summary>
    void BuildRobot()
    {
        float k = BoxSize / 0.9f;
        _robot = new GameObject("Robot");
        _robot.transform.SetParent(Root, false);
        _robot.transform.localRotation = Quaternion.identity;
        Color black = new Color(0.08f, 0.08f, 0.1f), joint = new Color(0.25f, 0.26f, 0.3f);
        Material red = new Material(ElfArt.Mat(new Color(0.8f, 0.05f, 0.05f)));
        red.EnableKeyword("_EMISSION");
        red.SetColor("_EmissionColor", new Color(3f, 0.1f, 0.05f));
        Transform t = _robot.transform;
        List<Renderer> body = new List<Renderer>();
        System.Func<PrimitiveType, Vector3, Vector3, Color, string, Renderer> part = (type, pos, scale, c, n) =>
            ElfArt.Prim(type, t, pos * k, scale * k, c, n).GetComponent<Renderer>();
        body.Add(part(PrimitiveType.Cube, new Vector3(0f, 0.36f, 0.05f), new Vector3(0.46f, 0.42f, 0.34f), black, "Body"));
        body.Add(part(PrimitiveType.Cube, new Vector3(0f, 0.74f, 0.04f), new Vector3(0.42f, 0.32f, 0.34f), black, "Head"));
        body.Add(part(PrimitiveType.Cube, new Vector3(-0.13f, 0.1f, -0.2f), new Vector3(0.14f, 0.13f, 0.42f), black, "LegL"));
        body.Add(part(PrimitiveType.Cube, new Vector3(0.13f, 0.1f, -0.2f), new Vector3(0.14f, 0.13f, 0.42f), black, "LegR"));
        body.Add(part(PrimitiveType.Cube, new Vector3(-0.29f, 0.36f, -0.04f), new Vector3(0.1f, 0.34f, 0.12f), black, "ArmL"));
        body.Add(part(PrimitiveType.Cube, new Vector3(0.29f, 0.36f, -0.04f), new Vector3(0.1f, 0.34f, 0.12f), black, "ArmR"));
        foreach (float x in new[] { -0.09f, 0.09f })
            part(PrimitiveType.Cube, new Vector3(x, 0.76f, -0.13f), new Vector3(0.08f, 0.06f, 0.02f), Color.white, "Eye").sharedMaterial = red;
        _robotBody = body.ToArray();
        _robot.SetActive(false);
    }

    /// <summary>Antenna with a big red LED and a strong blinking light, on top of the hazard at every stage.</summary>
    public ElfBlinkLed Beacon { get; private set; }
    Transform _beacon;

    void BuildBeacon()
    {
        _beacon = new GameObject("Beacon").transform;
        _beacon.SetParent(Root, false);
        float k = BoxSize;
        ElfArt.Prim(PrimitiveType.Cylinder, _beacon, new Vector3(0f, 0.2f * k, 0f), new Vector3(0.05f, 0.2f, 0.05f) * k, new Color(0.2f, 0.2f, 0.24f), "Antenna");
        ElfArt.Prim(PrimitiveType.Cylinder, _beacon, new Vector3(0f, 0.02f * k, 0f), new Vector3(0.22f, 0.02f, 0.22f) * k, new Color(0.12f, 0.12f, 0.15f), "AntennaBase");
        Material red = new Material(ElfArt.Mat(new Color(0.9f, 0.05f, 0.04f)));
        red.EnableKeyword("_EMISSION");
        Renderer led = ElfArt.Prim(PrimitiveType.Sphere, _beacon, new Vector3(0f, 0.55f * k, 0f), Vector3.one * 0.42f * k, Color.white, "BigLed").GetComponent<Renderer>();
        led.sharedMaterial = red;
        Light light = new GameObject("BeaconLight").AddComponent<Light>();
        light.transform.SetParent(_beacon, false);
        light.transform.localPosition = new Vector3(0f, 0.75f * k, 0f);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.08f, 0.04f);
        light.range = 8f;
        light.intensity = 60f;
        light.shadows = LightShadows.None;
        Beacon = _beacon.gameObject.AddComponent<ElfBlinkLed>();
        Beacon.Led = led;
        Beacon.Light = light;
        Beacon.Color = new Color(10f, 0.3f, 0.15f);
        Beacon.Rate = 2.5f;
        // ElfBlinkLed reads the light intensity in Awake (already run): set it again.
        Beacon.SetIntensity(light.intensity);
    }

    /// <summary>LED and light off for good (Dark Santa's event is over).</summary>
    public void StopBeacon()
    {
        if (Beacon == null) return;
        Beacon.enabled = false;
        if (Beacon.Light != null) Beacon.Light.enabled = false;
        if (Beacon.Led != null) Beacon.Led.SetPropertyBlock(null);
        if (Beacon.Led != null) Beacon.Led.sharedMaterial = ElfArt.Mat(new Color(0.35f, 0.05f, 0.05f));
    }

    /// <summary>The beacon sits on top of the stage shown (box, robot or gift).</summary>
    void PlaceBeacon()
    {
        if (_beacon == null) return;
        GameObject stage = (Done & WRAP) != 0 ? _gift : (Done & CARVE) != 0 ? _robot : _raw;
        if (stage == null) return;
        Bounds b = ElfArt.GetBounds(stage);
        Vector3 top = Root.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z));
        _beacon.localPosition = new Vector3(0f, top.y - 0.02f, 0f);
    }

    /// <summary>Dark aura around the hazard at every stage (purple / black motes): tells it from the other toys.</summary>
    void AddAura()
    {
        GameObject go = new GameObject("Aura");
        go.transform.SetParent(Root, false);
        go.transform.localPosition = new Vector3(0f, SIZE * 0.5f, 0f);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.startLifetime = 0.9f;
        main.startSpeed = 0.25f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 1f, 0.25f, 0.9f), new Color(0.03f, 0.12f, 0.02f, 0.9f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.15f;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 16f;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = SIZE * 0.55f;
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) } };
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        ParticleSystemRenderer sparkle = ElfArt.Assets != null && ElfArt.Assets.SparklePrefab != null ? ElfArt.Assets.SparklePrefab.GetComponentInChildren<ParticleSystemRenderer>() : null;
        if (sparkle != null) renderer.sharedMaterial = sparkle.sharedMaterial;
        ps.Play();
    }
    public void Hold() { _state = 1; SetOwner(null); SetPips(0, null, null, -2); }

    /// <summary>Back on the belt at distance X (moved by the belt again).</summary>
    public void Release(float beltY) { _state = 0; PlaceOnBelt(beltY); }

    /// <summary>Drops in the sleigh pile (static from then on).</summary>
    public void Park(Transform pile, Vector3 localPosition, bool aligned = false)
    {
        _state = 1;
        Root.SetParent(pile, true);
        Root.localPosition = localPosition;
        Root.localRotation = aligned ? Quaternion.identity : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        Root.localScale = Vector3.one * 0.75f;
        _mark.gameObject.SetActive(false);
    }

    /// <summary>Leaves the end of the belt: physics body thrown forward into the bin.</summary>
    public void Fall(float beltSpeed, Vector3? bin = null)
    {
        _state = 2;
        SetOwner(null);
        SetPips(0, null, null, -2);
        _mark.transform.SetParent(null);
        Object.Destroy(_mark.gameObject);
        Bounds b = ElfArt.GetBounds(Root.gameObject);
        BoxCollider box = Root.gameObject.AddComponent<BoxCollider>();
        box.center = Root.InverseTransformPoint(b.center);
        box.size = b.size * 1.05f; // full size (0.9: they sank into each other before pushing)
        Rigidbody body = Root.gameObject.AddComponent<Rigidbody>();
        body.mass = 1f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.linearVelocity = ElfPath.Tangent(X) * beltSpeed + new Vector3(0f, 0.6f, 0f) + Random.insideUnitSphere * 0.3f;
        if (bin.HasValue)
        {
            // Tossed into the bin (its floor centre, a little spread): a short arc, so it does not stay lying on the end of
            // the belt or on the bin's edge.
            const float T = 0.55f;
            Vector3 to = bin.Value + new Vector3(Random.Range(-0.35f, 0.35f), 0.35f, Random.Range(-0.35f, 0.35f)) - b.center;
            Vector3 v = new Vector3(to.x, 0f, to.z) / T;
            v.y = (to.y - 0.5f * Physics.gravity.y * T * T) / T;
            body.linearVelocity = v;
        }
        body.angularVelocity = Random.insideUnitSphere * 3f;
    }

    public void Tick(float deltaTime, float beltSpeed, float beltY)
    {
        if (_state != 0) return;
        X += beltSpeed * deltaTime;
        PlaceOnBelt(beltY);
    }

    /// <summary>On the belt at distance X (ElfPath: straight, ring or terraces), facing like the belt.</summary>
    void PlaceOnBelt(float beltY)
    {
        Pose p = ElfPath.At(X);
        if (IsHazard)
        {
            // Dark Santa's box hops on the belt (squashes when it lands) so it is seen.
            float h = Mathf.Abs(Mathf.Sin(Time.time * 4.4f + X));
            float squash = Mathf.Pow(1f - h, 6f);
            Root.localScale = new Vector3(1f + 0.12f * squash, 1f - 0.18f * squash, 1f + 0.12f * squash);
            beltY += h * 0.45f;
        }
        if (Jolt <= 0f) { Root.SetPositionAndRotation(p.position + p.rotation * new Vector3(0f, beltY, 0f), p.rotation); return; }
        // Shaken belt: little hops, sway and wobble (never off the belt).
        float t = Time.time;
        Vector3 shake = new Vector3(Mathf.Sin(t * 7f + X * 0.5f) * 0.08f, Mathf.Abs(Mathf.Sin(t * 12f + X * 1.7f)) * 0.22f, 0f) * Jolt;
        Quaternion wobble = Quaternion.Euler(Mathf.Sin(t * 15f + X) * 9f * Jolt, 0f, Mathf.Cos(t * 13f + X) * 9f * Jolt);
        Root.SetPositionAndRotation(p.position + p.rotation * (new Vector3(0f, beltY, 0f) + shake), p.rotation * wobble);
    }

    public void Destroy() { if (Root != null) { ByRoot.Remove(Root); Object.Destroy(Root.gameObject); } }

    void Refresh()
    {
        bool wrapped = (Done & WRAP) != 0;
        bool carved = (Done & CARVE) != 0;
        _raw.SetActive(!wrapped && !carved);
        _carved.SetActive(!wrapped && carved && !IsHazard);
        if (_robot != null)
        {
            // Hazard: carved = the robot (black), painted = robot in the painter's color.
            _robot.SetActive(!wrapped && carved);
            Color robotColor = (Done & PAINT) != 0 ? (_paintColor ?? new Color(0.3f, 0.85f, 0.25f)) : new Color(0.08f, 0.08f, 0.1f);
            foreach (Renderer r in _robotBody) r.sharedMaterial = ElfArt.Mat(robotColor);
        }
        // 6-player screens, step in progress: paper rising around the toy (wrap), raw block cut down (carve).
        float wrapPart = Partial(2);
        _gift.SetActive(wrapped || wrapPart > 0f);
        _raw.transform.localScale = _rawBase * (1f - 0.3f * Partial(0));
        // Stage size (ElfGame > Toys): carved, painted (same model), gift.
        _carved.transform.localScale = _carvedBase * ((Done & PAINT) != 0 ? PaintedScale : CarvedScale);
        _gift.transform.localScale = wrapPart > 0f && !wrapped
            ? Vector3.Scale(_giftBase * GiftScale, new Vector3(1.12f, Mathf.Lerp(0.3f, 0.85f, wrapPart), 1.12f))
            : _giftBase * GiftScale;
        bool painted = (Done & PAINT) != 0 || Partial(1) > 0f;
        Material wood = ElfArt.Assets != null ? ElfArt.Assets.UnpaintedWood : null;
        for (int i = 0; i < _carvedRenderers.Length; i++)
            SetMaterials(_carvedRenderers[i], _carvedSource[i], painted ? null : wood, _carvedMain, painted ? _paintColor : null);
        for (int i = 0; i < _giftRenderers.Length; i++)
            SetMaterials(_giftRenderers[i], _giftSource[i], null, _giftMain, _wrapColor);
        for (int i = 0; i < _rawRenderers.Length; i++) _rawRenderers[i].sharedMaterials = _rawOpaque[i];
        // Hazard painted before being carved: the box itself takes the painter's color.
        if (IsHazard && (Done & PAINT) != 0 && !carved)
            for (int i = 0; i < _rawRenderers.Length; i++)
                if (_rawRenderers[i].name == "Body" || _rawRenderers[i].name == "Panel")
                    _rawRenderers[i].sharedMaterial = ElfArt.Mat(_rawRenderers[i].name == "Body" ? (_paintColor ?? new Color(0.3f, 0.85f, 0.25f)) : Color.Lerp(_paintColor ?? new Color(0.3f, 0.85f, 0.25f), Color.white, 0.35f));
        if (Ghost) ApplyGhostMaterials();
        PlaceBeacon();
        _mark.gameObject.SetActive(Unfinished);
        UpdateBlocks();
    }

    /// <summary>Property blocks: grey tint when unfinished, emission while glowing.</summary>
    void UpdateBlocks()
    {
        if (_block == null) _block = new MaterialPropertyBlock();
        // 6-player screens, paint in progress: the colors come in part by part (wood tint fading out).
        float paintPart = Partial(1);
        bool tint = paintPart > 0f && !Ghost;
        Color paintTint = Color.Lerp(new Color(0.86f, 0.68f, 0.46f), Color.white, paintPart);
        bool any = Unfinished || _glow > 0f || tint;
        for (int i = 0; i < _all.Length; i++)
        {
            if (_all[i] == null) continue;
            if (!any) { _all[i].SetPropertyBlock(null); continue; }
            _block.Clear();
            if (Unfinished) _block.SetColor(BaseColorId, ElfArt.Unfinished);
            else if (tint && _all[i].transform.IsChildOf(_carved.transform)) _block.SetColor(BaseColorId, paintTint);
            _block.SetColor(EmissionId, _glowColor * (_glow * 1.5f));
            _all[i].SetPropertyBlock(_block);
        }
        if (_glowLight != null)
        {
            _glowLight.enabled = _glow > 0f;
            _glowLight.intensity = _glow * 8f;
        }
    }
}
