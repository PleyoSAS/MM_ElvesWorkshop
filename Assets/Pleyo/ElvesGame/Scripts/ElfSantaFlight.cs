using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Short scene before the ceremony (scene SantaFlight, loaded additively by ElfGame at the end of the play): Santa's
/// sleigh flies over snowy houses in a cloudy sky, floating up and down on twinkling stars, a golden star trail behind it, drops a gift into every
/// chimney and dashes away into the distance; the screen fades to white at the end (ElfGame then shows the ceremony).
/// Every screen camera copies ViewCamera's pose. Path: the children of Path, in order (smooth curve through them).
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
    [Tooltip("Seconds of the whole scene (the white fade included).")]
    public float Duration = 7f;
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

    void Awake()
    {
        if (ViewCamera != null) ViewCamera.enabled = false;
        if (StarTrail != null) StarTrail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (StarAura != null) StarAura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    public void Play()
    {
        if (_playing) return;
        _playing = true;
        _points.Clear();
        if (Path != null) foreach (Transform p in Path) _points.Add(p.position);
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        if (StarTrail != null) StarTrail.Play();
        if (StarAura != null) StarAura.Play();
        if (Bells != null) { AudioSource a = gameObject.AddComponent<AudioSource>(); a.spatialBlend = 0f; a.PlayOneShot(Bells, BellsVolume); }
        bool[] dropped = new bool[Chimneys != null ? Chimneys.Length : 0];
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
                if (dropped[i] || Chimneys[i] == null || Sleigh == null) continue;
                Vector3 to = Chimneys[i].position - Sleigh.position;
                Vector3 forward = Sleigh.forward;
                to.y = 0f;
                forward.y = 0f;
                if (Vector3.Dot(to, forward) < 2.5f) { dropped[i] = true; StartCoroutine(DropGift(Sleigh.position + Vector3.down * 0.4f, Chimneys[i].position)); }
            }
            // Slow cinematic move: the camera travels a little and leans toward the sleigh while it is over the village.
            if (cam != null)
            {
                cam.position = camStart + camRot * CameraTravel * Mathf.SmoothStep(0f, 1f, Time01);
                if (Sleigh != null && Time01 < OverHouses)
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
