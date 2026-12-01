using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// A player's elf (ithappy Cute Characters, like the MM Skipping Rope kids: modular parts swapped by mesh, one look per
/// letter, elf hat / jacket in the player color, pointy ears) or the robot of a station with no player. Stands on its
/// jump button behind the belt. Jumps with the trampoline (Mixamo jump clips fitted to the air time); while inactive:
/// grey with a "Jump to play" pill; golden crown for the leading team.
/// </summary>
public class ElfAvatar
{
    public Transform Root;
    public bool IsRobot { get; private set; }

    Transform _body, _cap;
    Animator _anim;
    Renderer[] _renderers;
    GameObject _crown, _sign, _badge;
    bool _active = true;
    float _airTime = -1f, _airDuration = 0.5f, _squash, _press, _height, _badgeY, _glow;
    Material _capMaterial;
    Light _capLight;
    TrailRenderer _trail;
    Transform _capLetter;
    Renderer _capRenderer;
    ElfLandBend _bend;

    void PlaceCapLetter()
    {
        if (_capLetter == null || _cap == null) return;
        if (_capRenderer == null) _capRenderer = _cap.GetComponent<Renderer>();
        Bounds b = _capRenderer.bounds;
        _capLetter.position = new Vector3(b.center.x, b.max.y + 0.01f, b.center.z); // centre of the cap
    }
    /// <summary>"Jump to play" pill at the elf's chest (where the absent elf would stand), low enough to never be hidden
    /// by the tutorial card at the top of the screen.</summary>
    float SignY => _height * 0.6f;
    Color _color;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    int _jumpPick = -1;
    float _alpha = 1f;
    Material[][] _opaque, _fade;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    /// <summary>Shown (player active, or robot running the station); fades in / out.</summary>
    public bool Visible => _active;

    // Mixamo jump states of ElfKid.controller (copied from MM Skipping Rope): takeoff / landing normalized times, length.
    static readonly string[] JUMPS = { "JoyfulJump", "JumpingUp" };
    static readonly Vector2[] JUMP_AIR = { new Vector2(0.333f, 0.583f), new Vector2(0.633f, 1f) };
    static readonly float[] JUMP_LENGTH = { 1.867f, 0.833f };
    static readonly string[] IDLES = { "Happy", "HappyIdle", "Excited" };
    static readonly int IdleHash = Animator.StringToHash("Idle");
    static readonly int JumpSpeedHash = Animator.StringToHash("JumpSpeed");
    static readonly int CelebrateHash = Animator.StringToHash("Celebrate");
    static readonly Color Skin = new Color(1f, 0.8f, 0.66f);
    static readonly Color GreyTint = new Color(0.55f, 0.55f, 0.58f);
    const float JUMP_HEIGHT = 3.2f; // x2.5 (was 1.3)

    public void Build(Transform parent, Vector3 localPosition, Color color, string letter, bool robot, Transform buttonCap, bool robotLabel = true)
    {
        IsRobot = robot;
        _cap = buttonCap;
        _color = color;
        if (_cap != null && _cap.GetComponent<Renderer>() != null)
        {
            // Own material so the cap can glow alone (emission + small light) when the machine transforms a toy.
            _capMaterial = _cap.GetComponent<Renderer>().material;
            _capMaterial.EnableKeyword("_EMISSION");
            _capMaterial.SetColor(EmissionId, Color.black);
            _capLight = new GameObject("Glow").AddComponent<Light>();
            _capLight.transform.SetParent(_cap.parent, false);
            _capLight.transform.localPosition = new Vector3(0f, 0.6f, -0.4f);
            _capLight.type = LightType.Point;
            _capLight.color = color;
            _capLight.range = 6f;
            _capLight.shadows = LightShadows.None;
            _capLight.enabled = false;
        }
        Root = new GameObject(robot ? "Robot" : "Elf_" + letter).transform;
        Root.SetParent(parent, false);
        Root.localPosition = localPosition;
        _body = new GameObject("Body").transform;
        _body.SetParent(Root, false);
        ElfAssets a = ElfArt.Assets;
        _height = a != null ? a.ElfHeight : 3.2f;

        if (robot)
        {
            BuildRobot();
            if (robotLabel) ElfArt.Label(Root, new Vector3(0f, 4.2f, 0f), ElfLoc.Get("ROBOT"), 6f, Color.white);
        }
        else
        {
            if (a != null && a.ElfModel != null) BuildElf(a, color, letter);
            else ElfArt.Prim(PrimitiveType.Capsule, _body, new Vector3(0f, _height * 0.5f, 0f), new Vector3(1.2f, _height * 0.5f, 1.2f), color);
            _crown = ElfArt.Crown(_body);
            _crown.transform.localPosition = new Vector3(0f, _height + 0.05f, 0f);
            _crown.transform.localScale = Vector3.one * 1.1f;
            _crown.SetActive(false);
            // The player's letter is on the front of the jump button (no badge over the head any more).
            if (_cap != null && _cap.GetComponent<Renderer>() != null)
            {
                Transform button = _cap.parent;
                Bounds cb = _cap.GetComponent<Renderer>().bounds;
                // On the cap's front edge (below it, the machine top would hide it), leaning back a little.
                // White letter lying flat on the cap (the colored cap is its background); follows the cap when pressed.
                _capLetter = ElfArt.Label(button, Vector3.zero, letter, 8f, Color.white).transform;
                _capLetter.name = "CapLetter";
                _capLetter.rotation = button.rotation * Quaternion.Euler(90f, 0f, 0f);
                // Stretched along the depth: seen from the low camera, a flat letter looks squashed.
                _capLetter.localScale = new Vector3(1f, 1.15f, 1f) / Mathf.Max(0.001f, button.lossyScale.x);
                PlaceCapLetter();
            }
            // Jump trail (light, player color) behind the elf while in the air.
            GameObject trailHolder = new GameObject("JumpTrail");
            trailHolder.transform.SetParent(_body, false);
            trailHolder.transform.localPosition = new Vector3(0f, _height * 0.45f, 0.15f);
            _trail = ElfArt.Trail(trailHolder, _height * 0.32f, 0.22f, new Color(color.r, color.g, color.b, 0.35f), Color.Lerp(color, Color.white, 0.5f));
            _trail.emitting = false;
            // Absent player: only this pill stays (letter in the player color).
            _sign = ElfArt.Pill(Root, new Vector3(0f, SignY, -0.3f), $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{letter}</color>  {ElfLoc.Get("JUMP_TO_PLAY")}", 5.4f);
            ElfGame.Billboards.Add(_sign.transform); // faces each screen camera (never mirrored)
        }
        _renderers = _body.GetComponentsInChildren<Renderer>(true);
        if (!robot)
        {
            _active = true;
            SetActive(false);
            _alpha = 0f; // absent from the start: hidden at once
            _body.gameObject.SetActive(false);
            if (_badge != null) _badge.SetActive(false);
        }
    }

    void BuildElf(ElfAssets a, Color color, string letter)
    {
        GameObject m = ElfArt.Fit(a.ElfModel, _body, _height);
        m.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // faces the camera (-z)
        int v = string.IsNullOrEmpty(letter) ? 0 : letter[0];
        Material clothes = ElfArt.Mat(Color.Lerp(color, Color.white, 0.1f));
        Material pants = ElfArt.Mat(new Color(0.12f, 0.35f, 0.18f));
        foreach (SkinnedMeshRenderer r in m.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            switch (r.name)
            {
                case "Body": SetPart(r, a.ElfBodies, v, null); break;
                case "Faces": SetPart(r, a.ElfFaces, v, null); break;
                case "Hairstyle": SetPart(r, HatSafeHairs(a.ElfHairs), v / 3, null); break;
                case "Hat": if (a.ElfHat != null) { r.sharedMesh = a.ElfHat; r.sharedMaterial = clothes; } else r.gameObject.SetActive(false); break;
                case "Outwear": SetPart(r, a.ElfOutwear, v, clothes); break;
                case "Pants": r.sharedMaterial = pants; break;
                case "Shoes": break;
                default: r.gameObject.SetActive(false); break;
            }
        }
        _anim = m.GetComponentInChildren<Animator>();
        if (_anim != null)
        {
            _anim.applyRootMotion = false;
            _anim.runtimeAnimatorController = a.ElfController;
            _bend = m.AddComponent<ElfLandBend>(); // knees bent at each landing
            if (_anim.isHuman)
            {
                // Pointy elf ears on the head bone.
                Transform head = _anim.GetBoneTransform(HumanBodyBones.Head);
                if (head != null)
                {
                    float s = _height / 3.2f;
                    // In the elf's own frame (its station may be turned on the ring map, not along the world axes).
                    Quaternion facing = _body.rotation;
                    Matrix4x4[] ears = new Matrix4x4[2];
                    for (int side = -1; side <= 1; side += 2)
                        ears[(side + 1) / 2] = Matrix4x4.TRS(head.position + facing * new Vector3(side * 0.66f * s, 0.32f * s, 0f),
                            facing * Quaternion.Euler(0f, 0f, -side * 55f), new Vector3(0.16f, 0.62f, 0.28f) * s * _body.lossyScale.x);
                    SkinEars(m.transform, head, ears);
                    ComputeCrownSeat(m, head);
                }
            }
        }
    }

    /// <summary>Both ears as one mesh skinned to the head bone, like the face, hair and hat: they move and deform exactly
    /// with the head (turns, jump stretch, landing squash). Ears: sphere placements in world space, head in its pose now.</summary>
    void SkinEars(Transform model, Transform head, Matrix4x4[] ears)
    {
        GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Mesh sphere = probe.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(probe);
        GameObject go = new GameObject("Ears");
        go.transform.SetParent(model, false);
        Matrix4x4 toLocal = go.transform.worldToLocalMatrix;
        Vector3[] sv = sphere.vertices, sn = sphere.normals;
        int[] st = sphere.triangles;
        List<Vector3> verts = new List<Vector3>(), normals = new List<Vector3>();
        List<int> tris = new List<int>();
        foreach (Matrix4x4 ear in ears)
        {
            Matrix4x4 m = toLocal * ear;
            int start = verts.Count;
            for (int i = 0; i < sv.Length; i++) { verts.Add(m.MultiplyPoint3x4(sv[i])); normals.Add(m.inverse.transpose.MultiplyVector(sn[i]).normalized); }
            foreach (int t in st) tris.Add(start + t);
        }
        Mesh mesh = new Mesh { name = "ElfEars" };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0);
        BoneWeight[] weights = new BoneWeight[verts.Count];
        for (int i = 0; i < weights.Length; i++) weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
        mesh.boneWeights = weights;
        mesh.bindposes = new[] { head.worldToLocalMatrix * go.transform.localToWorldMatrix };
        mesh.RecalculateBounds();
        SkinnedMeshRenderer r = go.AddComponent<SkinnedMeshRenderer>();
        r.sharedMesh = mesh;
        r.bones = new[] { head };
        r.rootBone = head;
        r.sharedMaterial = ElfArt.Mat(Skin);
        r.updateWhenOffscreen = true;
    }

    void BuildRobot()
    {
        Color metal = new Color(0.62f, 0.66f, 0.72f);
        ElfArt.Prim(PrimitiveType.Cube, _body, new Vector3(0f, 1.2f, 0f), new Vector3(1.6f, 1.6f, 1.2f), metal);
        ElfArt.Prim(PrimitiveType.Cube, _body, new Vector3(0f, 2.55f, 0f), new Vector3(1.2f, 1f, 1f), metal);
        ElfArt.Prim(PrimitiveType.Cube, _body, new Vector3(0f, 2.6f, -0.5f), new Vector3(0.85f, 0.25f, 0.06f), new Color(0.2f, 0.95f, 1f));
        ElfArt.Prim(PrimitiveType.Cylinder, _body, new Vector3(0f, 3.3f, 0f), new Vector3(0.08f, 0.3f, 0.08f), metal);
        ElfArt.Prim(PrimitiveType.Sphere, _body, new Vector3(0f, 3.65f, 0f), Vector3.one * 0.25f, new Color(1f, 0.3f, 0.2f));
        foreach (float x in new[] { -0.45f, 0.45f })
            ElfArt.Prim(PrimitiveType.Cylinder, _body, new Vector3(x, 0.2f, 0f), new Vector3(0.45f, 0.2f, 0.45f), new Color(0.25f, 0.27f, 0.3f));
    }


    /// <summary>Hairstyles that stay under the elf hat (Female_03 and Female_09 poke through it).</summary>
    static Mesh[] HatSafeHairs(Mesh[] all)
    {
        if (all == null) return null;
        List<Mesh> safe = new List<Mesh>();
        foreach (Mesh m in all) if (m != null && !m.name.Contains("Female_03") && !m.name.Contains("Female_09")) safe.Add(m);
        return safe.Count > 0 ? safe.ToArray() : all;
    }
    static void SetPart(SkinnedMeshRenderer r, Mesh[] list, int i, Material m)
    {
        if (list == null || list.Length == 0) { r.gameObject.SetActive(false); return; }
        r.sharedMesh = list[Mathf.Abs(i) % list.Length];
        if (m != null) r.sharedMaterial = m;
    }

    public void SetActive(bool active)
    {
        // Inactive elf (absent / no jump for ElfStation.AFK_SECONDS): fades out, only its "Jump to play" pill stays.
        // Robot: shown while no player of its station is active.
        if (_active == active)
            return;
        _active = active;
        if (_sign != null) _sign.SetActive(!active);
        if (active && _anim != null && _anim.runtimeAnimatorController != null) _anim.CrossFadeInFixedTime(IdleHash, 0.2f);
    }

    /// <summary>Shown at once in its idle pose, without the "Jump to play" pill (tutorial pictures).</summary>
    public void ShowNow()
    {
        SetActive(true);
        _alpha = 1f;
        _body.gameObject.SetActive(true);
        if (_sign != null) _sign.SetActive(false);
        if (_badge != null) { _badge.SetActive(true); _badge.transform.localScale = Vector3.one; }
        if (_anim != null && _anim.runtimeAnimatorController != null)
        {
            _anim.Play(IdleHash, 0, 0.3f);
            _anim.Update(0f);
        }
    }

    /// <summary>Lights the jump button up (the station machine just transformed a toy).</summary>
    public void Glow() { if (_active) _glow = 1f; }

    /// <summary>Crown of the leading team: pops in (springy, spinning) and shrinks away when lost.</summary>
    public void SetCrown(bool on) { _crownOn = on; }
    /// <summary>Crown at once, without the pop (role switch: a new elf for a player who already has it).</summary>
    public void SetCrownNow(bool on) { _crownOn = on; _crownK = on ? 1f : 0f; }
    public bool CrownOn => _crownOn;
    bool _crownOn;
    float _crownK;

    void TickCrown(float deltaTime, float time)
    {
        if (_crown == null) return;
        _crownK = Mathf.MoveTowards(_crownK, _crownOn ? 1f : 0f, deltaTime / (_crownOn ? 0.45f : 0.3f));
        bool show = _crownK > 0.001f;
        if (_crown.activeSelf != show) _crown.SetActive(show);
        if (!show) return;
        float k = _crownK;
        // Ease out back (overshoots, settles); a spin while popping, then a slow sway.
        float s = _crownOn ? 1f + 2.70158f * Mathf.Pow(k - 1f, 3f) + 1.70158f * Mathf.Pow(k - 1f, 2f) : k * k;
        if (_crownOnHead)
        {
            // End screen: on the hat, child of the head bone (follows every move of the head); pops in from above it.
            _crown.transform.localScale = Vector3.one * _seatScale * Mathf.Max(0f, s);
            _crown.transform.localPosition = _seatPos + _seatRot * Vector3.up * ((1f - k) * 0.6f / Mathf.Max(0.0001f, _head.lossyScale.x));
            _crown.transform.localRotation = _seatRot * Quaternion.Euler(0f, (1f - k) * 360f, 0f);
            return;
        }
        _crown.transform.localScale = Vector3.one * 1.1f * Mathf.Max(0f, s);
        _crown.transform.localPosition = new Vector3(0f, _height + 0.05f + (1f - k) * 0.6f, 0f);
        _crown.transform.localRotation = Quaternion.Euler(0f, (1f - k) * 360f + Mathf.Sin(time * 2f) * 8f, 0f);
    }

    // End screen crown seat, in the head bone frame (ComputeCrownSeat).
    Transform _head;
    Vector3 _seatPos;
    Quaternion _seatRot = Quaternion.identity;
    float _seatScale = 1f;
    bool _crownOnHead;

    /// <summary>Where the crown sits on the hat, in the head bone frame: dropped from above the head along the elf's up
    /// axis until its ring (inner radius of the spikes) touches the hat / hair / face mesh (rest pose, baked), so it
    /// rests on the hat whatever its shape and never goes through it.</summary>
    void ComputeCrownSeat(GameObject model, Transform head)
    {
        _head = head;
        Quaternion up = _body.rotation;
        Quaternion toElf = Quaternion.Inverse(up);
        float worldScale = 1.1f * _body.lossyScale.x; // same size as during the game
        float inner = CROWN_INNER * worldScale;
        float seat = float.MinValue, top = float.MinValue;
        Mesh baked = new Mesh();
        foreach (SkinnedMeshRenderer r in model.GetComponentsInChildren<SkinnedMeshRenderer>(false))
        {
            if (r.name != "Hat" && r.name != "Hairstyle" && r.name != "Faces") continue;
            r.BakeMesh(baked, false); // (vertices come out at the model's world size here: no scale applied below)
            Matrix4x4 m = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
            foreach (Vector3 v in baked.vertices)
            {
                Vector3 p = toElf * (m.MultiplyPoint3x4(v) - head.position);
                top = Mathf.Max(top, p.y);
                if (new Vector2(p.x, p.z).magnitude > inner) seat = Mathf.Max(seat, p.y); // the ring can't go below this
            }
        }
        if (Application.isPlaying) Object.Destroy(baked); else Object.DestroyImmediate(baked);
        if (top == float.MinValue) { seat = _height * 0.2f; }
        else if (seat == float.MinValue) seat = top - 0.3f * worldScale; // all of it fits inside the ring: around its top
        Vector3 world = head.position + up * new Vector3(0f, seat + 0.01f * worldScale, 0f);
        _seatPos = head.InverseTransformPoint(world);
        _seatRot = Quaternion.Inverse(head.rotation) * up;
        _seatScale = worldScale / Mathf.Max(0.0001f, head.lossyScale.x);
    }

    /// <summary>Inner radius of the crown ring (spikes, ElfArt.Crown) at scale 1.</summary>
    const float CROWN_INNER = 0.4f;

    /// <summary>End screen: the crown goes on the hat, attached to the head bone (no more floating above the elf).</summary>
    public void AttachCrownToHead()
    {
        if (_crown == null || _head == null || _crownOnHead) return;
        _crownOnHead = true;
        _crown.transform.SetParent(_head, false);
        TickCrown(0f, Time.time);
    }

    public void Celebrate()
    {
        _celebrating = true;
        AttachCrownToHead(); // end screen: the crown on the hat, following the head
        KeepCelebrating();
    }
    bool _celebrating;

    /// <summary>The Animator forgets its parameters when its object is turned off and on again (the elf fading back in,
    /// moving to the ceremony): the celebration is applied again every frame.</summary>
    void KeepCelebrating()
    {
        if (!_celebrating || _anim == null || _anim.runtimeAnimatorController == null || !_anim.isActiveAndEnabled) return;
        if (!_anim.GetBool(CelebrateHash)) _anim.SetBool(CelebrateHash, true);
    }

    /// <summary>Fade in / out: transparent copies of the materials while fading, the opaque ones back once done.</summary>
    void UpdateFade(float deltaTime)
    {
        float target = _active ? 1f : 0f;
        if (_alpha == target) return;
        _alpha = Mathf.MoveTowards(_alpha, target, deltaTime * 2.5f);
        if (_alpha > 0f && !_body.gameObject.activeSelf) _body.gameObject.SetActive(true);
        if (_badge != null)
        {
            _badge.SetActive(_alpha > 0f);
            _badge.transform.localScale = Vector3.one * _alpha;
        }
        bool fading = _alpha > 0f && _alpha < 1f;
        if (_opaque == null)
        {
            _opaque = new Material[_renderers.Length][];
            _fade = new Material[_renderers.Length][];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _opaque[i] = _renderers[i].sharedMaterials;
                _fade[i] = new Material[_opaque[i].Length];
                for (int m = 0; m < _opaque[i].Length; m++) _fade[i][m] = ElfArt.Transparent(_opaque[i][m]);
            }
        }
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] == null) continue;
            _renderers[i].sharedMaterials = fading ? _fade[i] : _opaque[i];
            if (!fading) continue;
            for (int m = 0; m < _fade[i].Length; m++)
            {
                if (_fade[i][m] == null || !_fade[i][m].HasProperty(BaseColorId)) continue;
                Color c = _opaque[i][m].HasProperty(BaseColorId) ? _opaque[i][m].GetColor(BaseColorId) : Color.white;
                c.a *= _alpha;
                _fade[i][m].SetColor(BaseColorId, c);
            }
        }
        if (_alpha <= 0f) _body.gameObject.SetActive(false);
    }

    public void Jump(float airDuration)
    {
        if (_active) _glow = Mathf.Max(_glow, 0.3f); // small light on the button at each jump (full one: transformation)
        _airTime = 0f;
        _airDuration = Mathf.Max(0.25f, airDuration);
        if (_anim == null || _anim.runtimeAnimatorController == null) return;
        int j = Random.Range(0, JUMPS.Length);
        _jumpPick = j;
        Vector2 air = JUMP_AIR[j];
        _anim.SetFloat(JumpSpeedHash, Mathf.Clamp((air.y - air.x) * JUMP_LENGTH[j] / _airDuration, 0.6f, 2.5f));
        _anim.CrossFadeInFixedTime(JUMPS[j], 0.06f, 0, air.x * JUMP_LENGTH[j]);
    }

    public void Land()
    {
        _airTime = -1f;
        _squash = 1f;
        _press = 1f;
        if (_bend != null) _bend.Land();
        if (_anim == null || _anim.runtimeAnimatorController == null || _jumpPick < 0) return;
        Vector2 air = JUMP_AIR[_jumpPick];
        _anim.SetFloat(JumpSpeedHash, 1f);
        if (air.y > 0.95f) _anim.CrossFadeInFixedTime(IdleHash, 0.12f);
        else _anim.CrossFadeInFixedTime(JUMPS[_jumpPick], 0.08f, 0, air.y * JUMP_LENGTH[_jumpPick]);
        _jumpPick = -1;
    }

    public void Tick(float deltaTime, float time)
    {
        UpdateFade(deltaTime);
        TickMotion(deltaTime, time);
        TickCrown(deltaTime, time);
        KeepCelebrating();
    }

    void TickMotion(float deltaTime, float time)
    {
        float y = 0f, stretch = 0f;
        if (_airTime >= 0f)
        {
            _airTime += deltaTime;
            float t = Mathf.Clamp01(_airTime / _airDuration);
            y = 4f * JUMP_HEIGHT * t * (1f - t);
            // Stretched along the jump: most at takeoff and before landing (fast), round at the top.
            stretch = Mathf.Abs(1f - 2f * t) * 0.22f;
            if (_airTime > _airDuration * 1.6f)
                _airTime = -1f; // landing never came: stop floating
        }
        _squash = Mathf.MoveTowards(_squash, 0f, deltaTime * 3.5f);
        _press = Mathf.MoveTowards(_press, 0f, deltaTime * 4f);
        _body.localPosition = new Vector3(0f, y - _press * 0.12f, 0f);
        if (_trail != null) _trail.emitting = _airTime >= 0f && _active && _alpha > 0.9f;
        // Squashed at the landing, then a springy rebound (light on the elves: their knees bend, ElfLandBend).
        float sq = (IsRobot ? 0.2f : _bend != null ? 0.08f : 0.3f) * _squash * Mathf.Cos((1f - _squash) * Mathf.PI * 2.5f);
        float wide = 1f + sq * 0.6f - stretch * 0.45f;
        _body.localScale = new Vector3(wide, 1f - sq + stretch, wide);
        if (_cap != null && _active) _cap.localPosition = new Vector3(0f, 0.06f - _press * 0.14f, 0f); // the shown avatar drives the shared button
        PlaceCapLetter();
        if (_badge != null) _badge.transform.localPosition = new Vector3(0f, _badgeY + y, -0.3f); // follows the jump
        if (_capMaterial != null && (_glow > 0f || _capLight.enabled))
        {
            _glow = Mathf.MoveTowards(_glow, 0f, deltaTime * 1.4f);
            _capMaterial.SetColor(EmissionId, _color * (_glow * 3.5f)); // bloom does the rest
            _capLight.enabled = _glow > 0f;
            _capLight.intensity = _glow * 18f;
        }
        if (_sign != null && _sign.activeSelf)
            _sign.transform.localPosition = new Vector3(0f, SignY + Mathf.Sin(time * 3f) * 0.12f, -0.3f);
    }
}
