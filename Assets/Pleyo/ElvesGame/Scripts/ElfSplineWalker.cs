using System.Collections.Generic;
using UnityEngine;

/// <summary>Walks a character along an ElfSpline (Dark Santa): idle animation while waiting, walk animation while
/// moving (Animator bool "Walking"), facing the way it goes, at a steady speed. StartWalk() is called by the event;
/// "Walk On Start" / "Loop" are there to try it in Play mode.</summary>
public class ElfSplineWalker : MonoBehaviour
{
    public enum WalkerRole { Villain, Santa }
    [Tooltip("Which event walks this character: the villain (dark ghost, trap boxes) or Santa (golden gifts).")]
    public WalkerRole Role = WalkerRole.Villain;
    public ElfSpline Spline;
    [Tooltip("Metres per second.")]
    public float Speed = 1.6f;
    public bool WalkOnStart;
    [Tooltip("Starts again from the first point at the end (or keeps going round a closed spline).")]
    public bool Loop;

    static readonly int WalkingHash = Animator.StringToHash("Walking");
    Animator _animator;
    float _t, _length;
    bool _walking, _backward;

    public bool IsWalking => _walking;
    /// <summary>Visible (an Appear Fade character is hidden until its appearance).</summary>
    public bool Shown => !AppearFade || _fadeK > 0.01f;
    /// <summary>Position on the spline, 0 (first point) to 1 (last point).</summary>
    public float Progress => _t;
    /// <summary>Called once when the walk reaches the last point (not when looping).</summary>
    public System.Action Arrived;

    void Awake()
    {
        _animator = GetComponentInChildren<Animator>();
        if (_animator != null) _animator.applyRootMotion = false; // the spline moves him
    }

    [Tooltip("Soft dark disc on the floor under him (the room's lights cast no shadow indoors).")]
    public bool BlobShadow = true;
    [Range(0f, 1f)] public float ShadowOpacity = 0.55f;
    public float ShadowScale = 1.1f;
    Transform _shadow;

    void Start()
    {
        Bounds hb = new Bounds(transform.position, Vector3.zero);
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) if (!(r is ParticleSystemRenderer)) hb.Encapsulate(r.bounds);
        Height = Mathf.Max(0.5f, hb.max.y - transform.position.y);
        if (BlobShadow) BuildShadow();
        if (AppearFade) HideNow();
        if (WalkOnStart) StartWalk();
    }

    void BuildShadow()
    {
        Bounds b = new Bounds(transform.position, Vector3.zero);
        bool any = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        const int SIZE = 64;
        Texture2D tex = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < SIZE; y++)
            for (int x = 0; x < SIZE; x++)
            {
                float d = new Vector2(x - SIZE * 0.5f + 0.5f, y - SIZE * 0.5f + 0.5f).magnitude / (SIZE * 0.5f);
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, Mathf.SmoothStep(1f, 0f, d)));
            }
        tex.Apply();
        Material m = ElfArt.NewMaterial(ElfArt.Assets != null ? ElfArt.Assets.UnlitBase : null, "Universal Render Pipeline/Unlit");
        if (m == null) return;
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", new Color(0f, 0f, 0f, ShadowOpacity));
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 50;
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "BlobShadow";
        Destroy(quad.GetComponent<Collider>());
        Renderer qr = quad.GetComponent<Renderer>();
        qr.sharedMaterial = m;
        qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        qr.receiveShadows = false;
        _shadow = quad.transform;
        float size = Mathf.Max(b.size.x, b.size.z) * ShadowScale;
        _shadow.localScale = new Vector3(size, size, 1f);
        PlaceShadow();
    }

    void PlaceShadow()
    {
        if (_shadow == null) return;
        _shadow.SetPositionAndRotation(transform.position + Vector3.up * 0.03f, Quaternion.Euler(90f, 0f, 0f));
    }

    void LateUpdate()
    {
        PlaceShadow();
        // Hidden: smoke made later by other components (ElfGhostSmoke) stays off too.
        if (AppearFade && _fadeK <= 0f)
            foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>())
                if (ps.isEmitting) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
    float _fadeK = 1f;

    [Tooltip("Hidden until the event: fades in at the start of his path in a burst of dark smoke, and fades out at the end " +
             "of his way back (the dark ghost on the 2-4 screen map).")]
    public bool AppearFade;
    [Tooltip("With Appear Fade: arrives instead through the villain's glass tube (falls out of it at the first point of " +
             "his path) and leaves sucked up by it.")]
    public bool AppearByTube;
    public float FadeSeconds = 1.6f;
    /// <summary>Height of the character (measured at start, before it may be hidden).</summary>
    public float Height { get; private set; } = 2f;

    /// <summary>Shown at once, as authored.</summary>
    public void ShowNow() { SetFade(1f); }
    Renderer[] _fadeRenderers;
    Material[][] _fadeOpaque, _fadeCopies;
    float[][] _fadeAlpha;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    /// <summary>Hidden at once (AppearFade: before the event).</summary>
    public void HideNow() { SetFade(0f); }

    public System.Collections.IEnumerator Appear()
    {
        if (Spline != null && Spline.PointCount > 0) transform.position = Spline.Evaluate(0f);
        PlaceShadow();
        DarkBurst();
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, FadeSeconds)) { SetFade(t); yield return null; }
        SetFade(1f);
    }

    public System.Collections.IEnumerator Vanish()
    {
        DarkBurst();
        for (float t = 1f; t > 0f; t -= Time.deltaTime / Mathf.Max(0.05f, FadeSeconds)) { SetFade(t); yield return null; }
        SetFade(0f);
    }

    /// <summary>0: invisible (renderers off), 1: as authored (original materials); in between: see-through copies.</summary>
    void SetFade(float k)
    {
        if (_fadeRenderers == null)
        {
            List<Renderer> list = new List<Renderer>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                if (!(r is ParticleSystemRenderer) && (_shadow == null || r.transform != _shadow)) list.Add(r);
            _fadeRenderers = list.ToArray();
            _fadeOpaque = new Material[_fadeRenderers.Length][];
            _fadeCopies = new Material[_fadeRenderers.Length][];
            _fadeAlpha = new float[_fadeRenderers.Length][];
            for (int i = 0; i < _fadeRenderers.Length; i++)
            {
                _fadeOpaque[i] = _fadeRenderers[i].sharedMaterials;
                _fadeCopies[i] = new Material[_fadeOpaque[i].Length];
                _fadeAlpha[i] = new float[_fadeOpaque[i].Length];
                for (int m = 0; m < _fadeOpaque[i].Length; m++)
                {
                    if (_fadeOpaque[i][m] == null) continue;
                    _fadeCopies[i][m] = ElfArt.Transparent(_fadeOpaque[i][m]);
                    _fadeAlpha[i][m] = _fadeOpaque[i][m].HasProperty(BaseColorId) ? _fadeOpaque[i][m].GetColor(BaseColorId).a : 1f;
                }
            }
        }
        _fadeK = k;
        bool visible = k > 0.001f, fading = visible && k < 0.999f;
        for (int i = 0; i < _fadeRenderers.Length; i++)
        {
            Renderer r = _fadeRenderers[i];
            if (r == null) continue;
            r.enabled = visible;
            r.sharedMaterials = fading ? _fadeCopies[i] : _fadeOpaque[i];
            if (!fading) continue;
            for (int m = 0; m < _fadeCopies[i].Length; m++)
            {
                Material c = _fadeCopies[i][m];
                if (c == null || !c.HasProperty(BaseColorId)) continue;
                Color col = c.GetColor(BaseColorId);
                col.a = _fadeAlpha[i][m] * k;
                c.SetColor(BaseColorId, col);
            }
        }
        foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>())
        {
            if (visible && !ps.isEmitting) ps.Play();
            else if (!visible && ps.isEmitting) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (_shadow != null) _shadow.gameObject.SetActive(visible);
    }

    /// <summary>Burst of dark smoke at his feet (appear / vanish).</summary>
    public void DarkBurst()
    {
        GameObject go = new GameObject("DarkBurst");
        go.transform.position = transform.position + Vector3.up * 0.3f;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        Bounds b = new Bounds(transform.position, Vector3.one);
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) if (!(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds);
        float h = Mathf.Max(1f, b.size.y);
        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.duration = FadeSeconds;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f * h, 0.55f * h);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.3f, 0.95f, 0.2f, 0.45f), new Color(0.06f, 0.3f, 0.05f, 0.4f)); // green (alien), see-through: stays visible in the grey scene (kept in color)
        main.gravityModifier = -0.08f;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 35f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 30) });
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = Mathf.Max(b.extents.x, b.extents.z);
        shape.rotation = new Vector3(90f, 0f, 0f);
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) } };
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.5f));
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = ElfArt.SmokeMaterial();
        ps.Play();
        Bursts.RemoveAll(x => x == null);
        Bursts.Add(go);
        Destroy(go, FadeSeconds + 3f);
    }
    /// <summary>Smoke bursts alive (the grey scene keeps them in color).</summary>
    public static readonly List<GameObject> Bursts = new List<GameObject>();
    void OnDestroy() { if (_shadow != null) Destroy(_shadow.gameObject); }
    void OnDisable() { if (_shadow != null) _shadow.gameObject.SetActive(false); } // hidden character: no shadow left behind
    void OnEnable() { if (_shadow != null && (!AppearFade || _fadeK > 0f)) _shadow.gameObject.SetActive(true); }

    /// <summary>From the first point of the spline (backward: from the last one back to the first).</summary>
    public void StartWalk() { StartWalk(false); }

    public void StartWalk(bool backward)
    {
        if (Spline == null || Spline.PointCount < 2) return;
        _length = Mathf.Max(0.01f, Spline.Length());
        _backward = backward;
        _t = backward ? 1f : 0f;
        _walking = true;
        transform.position = Spline.Evaluate(_t);
        SetWalking(true);
    }

    public void StopWalk()
    {
        _walking = false;
        SetWalking(false);
    }

    /// <summary>Crossfades to a state of DarkSanta.controller (sneak intervention: "SneakWalk", "Pointing", "Plotting",
    /// back to "Idle"); played in place, the caller moves him.</summary>
    public void PlayState(string state, float fade = 0.25f)
    {
        if (_animator != null && _animator.runtimeAnimatorController != null) _animator.CrossFadeInFixedTime(state, fade);
    }

    void SetWalking(bool on)
    {
        if (_animator != null && _animator.runtimeAnimatorController != null) _animator.SetBool(WalkingHash, on);
    }

    void Update()
    {
        if (!_walking || Spline == null) return;
        _t += (_backward ? -1f : 1f) * Speed * Time.deltaTime / _length;
        if (_backward ? _t <= 0f : _t >= 1f)
        {
            if (Loop) _t += _backward ? 1f : -1f;
            else
            {
                _t = _backward ? 0f : 1f;
                transform.position = Spline.Evaluate(_t);
                StopWalk();
                Arrived?.Invoke();
                return;
            }
        }
        Vector3 p = Spline.Evaluate(_t);
        Vector3 ahead = (Spline.Evaluate(Mathf.Clamp01(_t + 0.01f)) - Spline.Evaluate(Mathf.Clamp01(_t - 0.01f))) * (_backward ? -1f : 1f);
        ahead.y = 0f;
        transform.position = p;
        if (ahead.sqrMagnitude > 1e-6f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(ahead), Time.deltaTime * 8f);
    }
}
