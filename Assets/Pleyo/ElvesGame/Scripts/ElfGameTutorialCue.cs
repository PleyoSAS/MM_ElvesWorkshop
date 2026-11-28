using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tutorial, in the world: on each player's button a pulsing white halo, and in front of it his letter (badge in his
/// color) with an arrow bobbing up toward the button. When the player jumped, the halo turns to his color and the badge
/// shrinks away. Built when the tutorial starts, removed when it ends.
/// </summary>
public partial class ElfGame
{
    class TutorialCue
    {
        public ElfStation Station;
        public int Member, Screen;
        public Color Color;
        public Transform Root, Badge;
        public LineRenderer Ring;
        public float Shown = 1f;
    }

    readonly List<TutorialCue> _tutorialCues = new List<TutorialCue>();
    const float CUE_RADIUS = 0.8f;

    void UpdateTutorialCues(bool show, float alpha)
    {
        if (!show)
        {
            if (_tutorialCues.Count == 0) return;
            foreach (TutorialCue cue in _tutorialCues) if (cue.Root != null) Destroy(cue.Root.gameObject);
            _tutorialCues.Clear();
            return;
        }
        if (_tutorialCues.Count == 0) BuildTutorialCues();
        float t = Time.time;
        foreach (TutorialCue cue in _tutorialCues)
        {
            if (cue.Root == null || cue.Member >= cue.Station.Members.Count) continue;
            bool jumped = cue.Station.IsMemberActive(cue.Member);
            Vector3 button = cue.Station.StandWorld(cue.Member, cue.Station.Members.Count);
            cue.Root.position = button + Vector3.up * 0.06f;
            // Halo: pulses while waiting, takes the player color once he jumped.
            float pulse = jumped ? 1f : 1f + Mathf.Sin(t * 5f) * 0.1f;
            cue.Ring.transform.localScale = Vector3.one * pulse;
            Color ring = jumped ? cue.Color : Color.white;
            ring.a = alpha * (jumped ? 0.75f : 1f);
            cue.Ring.startColor = cue.Ring.endColor = ring;
            // Badge in front of the button (toward its camera), bobbing; gone once he jumped.
            cue.Shown = Mathf.MoveTowards(cue.Shown, jumped ? 0f : 1f, Time.deltaTime * 4f);
            Camera cam = _cameras[Mathf.Clamp(cue.Screen, 0, _cameras.Count - 1)];
            Vector3 toCam = cam.transform.position - button;
            toCam.y = 0f;
            toCam = toCam.sqrMagnitude > 0.01f ? toCam.normalized : Vector3.back;
            cue.Badge.position = button + toCam * (CUE_RADIUS + 0.55f) + Vector3.up * (-0.35f + Mathf.Abs(Mathf.Sin(t * 3.2f)) * 0.18f);
            cue.Badge.rotation = cam.transform.rotation;
            cue.Badge.localScale = Vector3.one * (1.3f * alpha * Mathf.SmoothStep(0f, 1f, cue.Shown));
        }
    }

    void BuildTutorialCues()
    {
        foreach (ElfStation station in _stations)
            for (int m = 0; m < station.Members.Count; m++)
            {
                int player = station.Members[m];
                TutorialCue cue = new TutorialCue { Station = station, Member = m, Screen = ScreenOf(station.MachineX), Color = GetPlayerColor(player) };
                cue.Root = new GameObject("TutorialCue " + GetPlayerLetter(player)).transform;
                cue.Root.SetParent(_world, true);

                LineRenderer ring = new GameObject("Halo").AddComponent<LineRenderer>();
                ring.transform.SetParent(cue.Root, false);
                ring.useWorldSpace = false;
                ring.loop = true;
                const int points = 48;
                ring.positionCount = points;
                for (int i = 0; i < points; i++)
                {
                    float a = i * Mathf.PI * 2f / points;
                    ring.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * CUE_RADIUS);
                }
                ring.widthMultiplier = 0.18f;
                ring.alignment = LineAlignment.TransformZ;
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // local XY circle laid flat, width facing up
                ring.sharedMaterial = ElfArt.TrailMaterial();
                ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ring.receiveShadows = false;
                cue.Ring = ring;

                // Letter badge with an arrow pointing up at the button.
                Transform badge = new GameObject("Badge").transform;
                badge.SetParent(cue.Root, false);
                ElfArt.Badge(badge, Vector3.zero, GetPlayerLetter(player), cue.Color);
                Arrow(badge, new Vector3(0f, 0.66f, 0f), 0.42f);
                cue.Badge = badge;
                _tutorialCues.Add(cue);
            }
    }

    /// <summary>White triangle pointing up (unlit, double-sided), in the badge plane.</summary>
    static void Arrow(Transform parent, Vector3 position, float size)
    {
        GameObject go = new GameObject("Arrow");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        Mesh mesh = new Mesh();
        mesh.vertices = new[] { new Vector3(-size * 0.5f, -size * 0.35f, 0f), new Vector3(0f, size * 0.45f, 0f), new Vector3(size * 0.5f, -size * 0.35f, 0f) };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 1 };
        mesh.colors = new[] { Color.white, Color.white, Color.white };
        mesh.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = ElfArt.TrailMaterial();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
