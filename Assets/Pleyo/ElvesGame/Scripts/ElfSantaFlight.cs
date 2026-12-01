using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Last scene of the game, after the ceremony (scene SantaFlight, loaded additively by ElfGame at the end of the play):
/// Santa's sleigh flies over snowy houses in a cloudy sky, floating up and down on twinkling stars, a golden star trail
/// behind it, drops a gift into every chimney and dashes away into the distance; the game then closes.
/// Every screen camera copies ViewCamera's pose. Path: the children of Path, in order (smooth curve through them).
/// With several screens (Configure) the scene is one panorama: screen k shows slice k of N of the same wide view (ElfGame
/// gives each camera an off-axis projection), the village is repeated sideways to fill it and the sleigh crosses the whole
/// width, faster the more screens there are, then flies out.
/// </summary>
public class ElfSantaFlight : MonoBehaviour
{
    [Tooltip("Pose and field of view the screen cameras take (disabled camera, only a reference).")]
    public Camera ViewCamera;
    [Tooltip("Sky of the scene (camera skybox while it plays).")]
    public Material Sky;
    [Tooltip("Flying sleigh (Santa in it), moved along Path.")]
    public Transform Sleigh;
    [Tooltip("Points of the flight, in order: the last one off the screen (the sleigh flies out of the frame).")]
    public Transform Path;
    [Tooltip("Tops of the chimneys: a gift falls into each when the sleigh passes over it.")]
    public Transform[] Chimneys;
    [Tooltip("Clouds drifting slowly (speed feel).")]
    public Transform Clouds;
    public ParticleSystem StarTrail;
    [Tooltip("Stars twinkling around and under the sleigh (local space: the magic that keeps it up).")]
    public ParticleSystem StarAura;
    [Tooltip("Levitation: height (m) and speed (cycles/s) of the up-and-down bob, sway angle (deg).")]
    public float BobHeight = 0.35f;
    public float BobSpeed = 0.9f;
    public float SwayAngle = 6f;
    [Tooltip("Scale of the sleigh at the end of the dash away (1: same size, it just leaves the screen).")]
    public float AwayScale = 1f;
    [Tooltip("How much the sleigh turns toward the depth when its path goes away from the camera (0: always side-on).")]
    [Range(0f, 1f)] public float DepthTurn = 0.25f;
    [Tooltip("Seconds of the whole scene (the white fade included) with one screen; Configure sets it for more screens.")]
    public float Duration = 7f;
    [Tooltip("Panorama: the sleigh speed grows by this fraction of the 1-screen speed per extra screen (a screen is crossed faster, the total does not grow with the width).")]
    public float SpeedPerExtraScreen = 0.35f;
    [Tooltip("Panorama: gap (m) between two repeats of the village.")]
    public float VillageGap = 8f;
    [Tooltip("Seconds of the white fade at the end.")]
    public float WhiteSeconds = 0.7f;
    [Tooltip("Part of the duration spent over the houses (the rest: dash away).")]
    [Range(0.3f, 0.95f)] public float OverHouses = 0.72f;
    [Tooltip("Seconds a gift takes to fall into its chimney.")]
    public float GiftFall = 0.55f;
    [Tooltip("Height (m) of a falling gift (big enough to read on the screens).")]
    public float GiftSize = 3f;
    public float CloudDrift = 2.5f;
    [Tooltip("Camera move over the scene (m, local to the start pose), and how much it turns to follow the sleigh (0-1).")]
    public Vector3 CameraTravel = new Vector3(3f, 0.6f, 4f);
    [Range(0f, 0.5f)] public float CameraFollow = 0.15f;
    [Tooltip("Fog while the scene plays (replaces the workshop's warm fog, which turns the far snow brown).")]
    public Color FogColor = new Color(0.84f, 0.9f, 0.97f);
    public float FogStart = 25f;
    public float FogEnd = 170f;
    [Tooltip("Sleigh bells while it flies (2D).")]
    public AudioClip Bells;
    [Range(0f, 1f)] public float BellsVolume = 0.8f;

    public float Time01 { get; private set; }
    /// <summary>White over the screen (0-1) at the end of the scene.</summary>
    public float White => Mathf.Clamp01((Time01 * Duration - (Duration - WhiteSeconds)) / WhiteSeconds);
    public bool Done => Time01 >= 1f;
    bool _playing;

    readonly List<Vector3> _points = new List<Vector3>();
    readonly List<Vector3> _chimneyPoints = new List<Vector3>();
    /// <summary>Screens of the panorama (1: the scene as authored).</summary>
    public int Screens { get; private set; } = 1;
    bool _configured;
    // Panorama path: x of the first point, of the last-but-one and of the last, before (From) and after (To) widening.
    float _fromFirst, _fromEnd, _toFirst, _toEnd, _toDash;
    // x offsets of the village copies (the chimneys of the copies get a gift too).
    readonly List<float> _copyOffsets = new List<float>();

    void Awake()
    {
        if (ViewCamera != null) ViewCamera.enabled = false;
        if (StarTrail != null) StarTrail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (StarAura != null) StarAura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    /// <summary>Sets the scene for N screens side by side (once, before Play): village and hills repeated sideways (copies
    /// of the existing objects), ground and snowfall widened, path stretched to cross the whole panorama, Duration set so
    /// that one screen is crossed faster the more screens there are (SpeedPerExtraScreen). aspect: width / height of one
    /// screen. One screen: nothing changes.</summary>
    public void Configure(int screens, float aspect)
    {
        if (_configured || ViewCamera == null || Path == null || Path.childCount < 3) return;
        _configured = true;
        Screens = Mathf.Max(1, screens);
        if (Screens == 1) return;
        Transform cam = ViewCamera.transform;
        // Half width seen by one screen at the depth of the path (the view is straight ahead: depth along its forward).
        float halfPerMetre = Mathf.Tan(ViewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * aspect;
        float depth = 0f;
        foreach (Transform p in Path) depth += Vector3.Dot(p.position - cam.position, cam.forward);
        depth /= Path.childCount;
        float half1 = halfPerMetre * depth, half = half1 * Screens, centre = cam.position.x;
        int last = Path.childCount - 1;
        float x0 = Path.GetChild(0).position.x, xEnd = Path.GetChild(last - 1).position.x, xDash = Path.GetChild(last).position.x;
        // Same margins outside the view as with one screen: it enters, crosses and leaves the panorama the same way.
        _fromFirst = x0;
        _fromEnd = xEnd;
        _toFirst = centre - half - Mathf.Max(2f, centre - half1 - x0);
        _toEnd = centre + half + Mathf.Max(2f, xEnd - centre - half1);
        _toDash = centre + half + Mathf.Max(6f, xDash - centre - half1);
        float speed = Mathf.Abs(xEnd - x0) / (OverHouses * Duration) * (1f + SpeedPerExtraScreen * (Screens - 1));
        Duration = Mathf.Abs(_toEnd - _toFirst) / speed / OverHouses;
        Extend(halfPerMetre);
    }

    /// <summary>Repeats the village (houses, decor, lights, snow mounds) sideways as far as the panorama shows, and the
    /// hills from 3 screens; widens the ground and the snowfall.</summary>
    void Extend(float halfPerMetre)
    {
        List<Transform> village = new List<Transform>();
        Transform houses = null, hills = null;
        foreach (Transform t in transform)
        {
            if (t.name == "Houses") { houses = t; village.Add(t); }
            else if (t.name == "Decor" || t.name == "String Lights" || t.name.StartsWith("SnowMound")) village.Add(t);
            else if (t.name == "Hills") hills = t;
            else if (t.name == "Ground") t.localScale = new Vector3(t.localScale.x * Screens * 2f, t.localScale.y, t.localScale.z);
            else if (t.name == "Snow") WidenSnow(t);
        }
        Transform cam = ViewCamera.transform;
        if (houses != null)
        {
            // Copies one village width apart, enough to fill the view at about 1.6 times the depth of the sleigh.
            Bounds b = BoundsOf(houses);
            float step = b.size.x + VillageGap;
            float depth = Sleigh != null ? Vector3.Dot(Sleigh.position - cam.position, cam.forward) : 30f;
            int copies = Mathf.Max(1, Mathf.CeilToInt((Screens * halfPerMetre * depth * 1.6f - b.extents.x) / step));
            for (int j = -copies; j <= copies; j++)
            {
                if (j == 0) continue;
                _copyOffsets.Add(j * step);
                foreach (Transform g in village) Copy(g, j * step);
            }
        }
        if (hills != null && Screens >= 3)
        {
            float step = BoundsOf(hills).size.x;
            Copy(hills, -step);
            Copy(hills, step);
        }
    }

    void Copy(Transform source, float dx)
    {
        Transform copy = Instantiate(source, transform);
        copy.name = source.name;
        copy.position = source.position + Vector3.right * dx;
    }

    static Bounds BoundsOf(Transform root)
    {
        Bounds b = new Bounds(root.position, Vector3.zero);
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        return b;
    }

    /// <summary>The falling snow covers one screen: its emitter and its amount grow with the number of screens.</summary>
    void WidenSnow(Transform snow)
    {
        foreach (ParticleSystem ps in snow.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.scale = new Vector3(shape.scale.x * Screens, shape.scale.y, shape.scale.z);
            ParticleSystem.EmissionModule emission = ps.emission;
            ParticleSystem.MinMaxCurve rate = emission.rateOverTime;
            rate.constant *= Screens;
            emission.rateOverTime = rate;
            ParticleSystem.MainModule main = ps.main;
            main.maxParticles *= Screens;
        }
    }

    /// <summary>Panorama: the x of the path points is stretched so that the path goes from just off the left of the first
    /// screen to just off the right of the last one; the last point (the dash away) keeps its distance past the edge.</summary>
    void WidenPath()
    {
        int n = _points.Count;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = _points[i];
            p.x = i == n - 1 ? _toDash : Mathf.LerpUnclamped(_toFirst, _toEnd, Mathf.InverseLerp(_fromFirst, _fromEnd, p.x));
            _points[i] = p;
        }
    }

    public void Play()
    {
        if (_playing) return;
        _playing = true;
        _points.Clear();
        if (Path != null) foreach (Transform p in Path) _points.Add(p.position);
        if (Screens > 1) WidenPath();
        _chimneyPoints.Clear();
        if (Chimneys != null)
            foreach (Transform c in Chimneys)
            {
                if (c == null) continue;
                _chimneyPoints.Add(c.position);
                foreach (float dx in _copyOffsets) _chimneyPoints.Add(c.position + Vector3.right * dx);
            }
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        if (StarTrail != null) StarTrail.Play();
        if (StarAura != null) StarAura.Play();
        if (Bells != null) { AudioSource a = gameObject.AddComponent<AudioSource>(); a.spatialBlend = 0f; a.PlayOneShot(Bells, BellsVolume); }
        bool[] dropped = new bool[_chimneyPoints.Count];
        Vector3 scale = Sleigh != null ? Sleigh.localScale : Vector3.one;
        Vector3 previous = Along(0f);
        Quaternion heading = Sleigh != null ? Sleigh.rotation : Quaternion.identity;
        Transform cam = ViewCamera != null ? ViewCamera.transform : null;
        Vector3 camStart = cam != null ? cam.position : Vector3.zero;
        Quaternion camRot = cam != null ? cam.rotation : Quaternion.identity;
        Quaternion camLook = camRot;
        for (float t = 0f; t < Duration; t += Time.deltaTime)
        {
            Time01 = t / Duration;
            float flight = Time01 / (1f - WhiteSeconds / Duration * 0.5f); // still moving under the white
            Vector3 position = Along(Mathf.Clamp01(flight));
            if (Sleigh != null)
            {
                Vector3 dir = position - previous;
                // It keeps showing its side to the camera when it flies away into the distance (it only turns a little).
                if (cam != null)
                {
                    Vector3 depth = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
                    dir -= depth * Vector3.Dot(dir, depth) * (1f - DepthTurn);
                }
                if (dir.sqrMagnitude > 1e-5f)
                    heading = Quaternion.Slerp(heading, Quaternion.LookRotation(dir.normalized, Vector3.up), Time.deltaTime * 6f);
                previous = position;
                // Levitation: floats up and down, rocking gently (nose and sides), as if carried by the stars.
                float wave = t * BobSpeed * Mathf.PI * 2f;
                Sleigh.position = position + Vector3.up * Mathf.Sin(wave) * BobHeight;
                Sleigh.rotation = heading * Quaternion.Euler(-Mathf.Cos(wave) * SwayAngle * 0.5f, 0f, Mathf.Sin(wave * 0.5f + 0.6f) * SwayAngle);
                // Scale in the dash away (1: the sleigh just flies off the screen; below 1 it shrinks as if going far).
                float away = Mathf.Clamp01((Time01 - OverHouses) / (1f - OverHouses));
                Sleigh.localScale = scale * Mathf.Lerp(1f, AwayScale, away * away);
            }
            // A gift falls into each chimney the sleigh passes over (aimed so it lands as the sleigh is just past it).
            for (int i = 0; i < dropped.Length; i++)
            {
                if (dropped[i] || Sleigh == null) continue;
                Vector3 to = _chimneyPoints[i] - Sleigh.position;
                Vector3 forward = Sleigh.forward;
                to.y = 0f;
                forward.y = 0f;
                if (Vector3.Dot(to, forward) < 2.5f) { dropped[i] = true; StartCoroutine(DropGift(Sleigh.position + Vector3.down * 0.4f, _chimneyPoints[i])); }
            }
            // Slow cinematic move: the camera travels a little and, with one screen, leans toward the sleigh while it is over
            // the village (a panorama is one fixed view: the screens would not match if it turned).
            if (cam != null)
            {
                cam.position = camStart + camRot * CameraTravel * Mathf.SmoothStep(0f, 1f, Time01);
                if (Sleigh != null && Time01 < OverHouses && Screens == 1)
                    camLook = Quaternion.Slerp(camRot, Quaternion.LookRotation(Sleigh.position - cam.position, Vector3.up), CameraFollow);
                cam.rotation = Quaternion.Slerp(cam.rotation, camLook, Time.deltaTime * 3f);
            }
            if (Clouds != null) Clouds.position += Vector3.left * CloudDrift * Time.deltaTime;
            yield return null;
        }
        Time01 = 1f;
    }

    /// <summary>Position along the path (Catmull-Rom through its points), 0-1; the first part (OverHouses) covers the
    /// points up to the last-but-one, the rest the dash to the last one (faster, accelerating).</summary>
    Vector3 Along(float k)
    {
        int n = _points.Count;
        if (n == 0) return Sleigh != null ? Sleigh.position : transform.position;
        if (n == 1) return _points[0];
        float u;
        if (n == 2) u = k;
        else
        {
            // Over the houses: constant speed (by distance, the segments differ in length). The dash then starts at that
            // same speed and accelerates (no slow-down / hesitation between the two).
            float total = 0f;
            for (int s = 0; s < n - 2; s++) total += Vector3.Distance(_points[s], _points[s + 1]);
            if (k <= OverHouses)
            {
                float target = k / OverHouses * total;
                u = n - 2;
                for (int s = 0; s < n - 2; s++)
                {
                    float len = Vector3.Distance(_points[s], _points[s + 1]);
                    if (target <= len || s == n - 3) { u = s + Mathf.Clamp01(target / Mathf.Max(0.001f, len)); break; }
                    target -= len;
                }
            }
            else
            {
                float a = (k - OverHouses) / (1f - OverHouses);
                float dash = Mathf.Max(0.001f, Vector3.Distance(_points[n - 2], _points[n - 1]));
                float start = Mathf.Clamp01(total / OverHouses * (1f - OverHouses) / dash); // matches the speed over the houses
                u = (n - 2) + start * a + (1f - start) * a * a;
            }
        }
        int i = Mathf.Clamp(Mathf.FloorToInt(u), 0, n - 2);
        float f = u - i;
        Vector3 p0 = _points[Mathf.Max(0, i - 1)], p1 = _points[i], p2 = _points[i + 1], p3 = _points[Mathf.Min(n - 1, i + 2)];
        return 0.5f * (2f * p1 + (p2 - p0) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f * f + (3f * p1 - p0 - 3f * p2 + p3) * f * f * f);
    }

    /// <summary>A present arcs from the sleigh down into the chimney, spinning; stars and a puff when it goes in.</summary>
    IEnumerator DropGift(Vector3 from, Vector3 chimney)
    {
        GameObject[] presents = ElfArt.Assets != null ? ElfArt.Assets.Presents : null;
        if (presents == null || presents.Length == 0) yield break;
        Transform holder = new GameObject("FallingGift").transform;
        holder.SetParent(transform, true);
        holder.position = from;
        GameObject gift = ElfArt.Fit(presents[Random.Range(0, presents.Length)], holder, GiftSize);
        Bounds b = ElfArt.GetBounds(gift);
        gift.transform.position += holder.position - b.center;
        ElfArt.Trail(holder.gameObject, GiftSize * 0.4f, 0.35f, new Color(1f, 0.9f, 0.5f, 0.9f), new Color(1f, 0.8f, 0.3f, 0f));
        Vector3 to = chimney + Vector3.down * 0.6f; // into the pipe
        float height = Mathf.Max(1.5f, from.y - to.y) * 0.35f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / GiftFall)
        {
            Vector3 p = Vector3.Lerp(from, to, t * t * 0.4f + t * 0.6f) + Vector3.up * height * 4f * t * (1f - t) * 0.5f;
            holder.position = p;
            holder.Rotate(140f * Time.deltaTime, 520f * Time.deltaTime, 0f, Space.Self);
            holder.localScale = Vector3.one * Mathf.Lerp(1f, 0.35f, Mathf.SmoothStep(0.7f, 1f, t)); // squeezes into the pipe
            yield return null;
        }
        ElfArt.Sparkle(chimney + Vector3.up * 0.3f, ElfArt.Gold);
        Destroy(holder.gameObject);
    }
}
