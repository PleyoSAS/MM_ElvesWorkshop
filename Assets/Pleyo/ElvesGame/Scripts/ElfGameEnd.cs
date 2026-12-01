using System.Collections.Generic;
using UnityEngine;

/// <summary>End of the game (after the 3-second countdown of the play): "Time's up!" pause, fade to white, the line
/// (belt, machines, sleighs, boards, toys) is swapped for a podium of the teams in the middle of screen 1, which every
/// screen then shows; a round gauge counts PODIUM_SECONDS down, then an iris closes the screens and the game quits.</summary>
public partial class ElfGame
{
    // End ceremony objects of the map in use (ElfWorkshop: Ceremony Camera, Ceremony Spots, Décors cérémonie).
    Camera _ceremonyCamera => _workshop != null ? _workshop.CeremonyCamera : null;
    GameObject _ceremonyDecor => _workshop != null ? _workshop.CeremonyDecor : null;
    Transform _ceremonySpots => _workshop != null ? _workshop.CeremonySpots : null;

    const float PODIUM_SCALE = 1.5f, END_PAUSE = 1.6f, END_WHITE_IN = 0.5f, END_WHITE_OUT = 0.6f, PODIUM_SECONDS = 8f, IRIS_SECONDS = 1.3f;
    /// <summary>Ceremony time (results), before Santa's flight.</summary>
    float PodiumSeconds => PODIUM_SECONDS; // 8 s, then the white and Santa's flight
    bool _ceremonySanta;
    Vector3 _ceremonySantaSpot;
    const float ROW_STEP = 1.9f, SANTA_SLOTS = 1.6f; // ceremony row: metres between two elves; Santa takes 1.6 slots
    float _ceremonyScale = 1f;
    static readonly float[] PODIUM_HEIGHTS = { 2f, 1.4f, 0.9f, 0.5f };
    static readonly float[] PODIUM_X = { 0f, -3.3f, 3.3f, 6.6f }; // 1st in the middle, 2nd left, 3rd right, 4th
    static readonly Color[] PODIUM_COLORS = { new Color(1f, 0.78f, 0.15f), new Color(0.78f, 0.8f, 0.85f), new Color(0.8f, 0.5f, 0.25f), new Color(0.55f, 0.36f, 0.2f) };

    [Header("Santa flight (after the ceremony, then the game closes)")]
    [Tooltip("Short scene of Santa flying over the houses (scene SantaFlight, loaded additively at the end of the play), after the ceremony; the game closes at its end.")]
    [SerializeField] bool _santaFlight = true;
    [SerializeField] string _santaFlightScene = "SantaFlight";
    ElfSantaFlight _flight;
    bool _flightOver, _flightStarted;
    float _flightSeconds;
    readonly List<CameraClearFlags> _flightFlags = new List<CameraClearFlags>();
    readonly List<float> _flightFov = new List<float>();

    float _endTime, _nextConfetti, _closeTime;
    bool _podiumBuilt, _irisSound;
    readonly List<Vector3> _podiumSpots = new List<Vector3>();
    readonly List<Color> _podiumColors = new List<Color>();

    void UpdateEnding(float dt, out string message, out bool big)
    {
        message = null;
        big = false;
        if (!_celebrated)
        {
            _celebrated = true;
            PlaySfx(_sounds.TimeUp);
            StopDarkSanta();
            StopSantaEvent();
            // A malfunction still running stops: lights, belt and spawner back to normal.
            if (MalfunctionActive) { _malfunctionEnd = -1f; MalfunctionStrength = 0f; _spawnerPop?.SetShake(0f); if (_alarm != null) _alarm.enabled = false; StopTremor(); SetSfxLoop(null, false); }
            for (int i = 0; i < _stations.Count; i++) _stations[i].Celebrate();
            LoadSantaFlight();
        }
        _endTime += dt;
        // "Time's up!", white, ceremony (PodiumSeconds), white again, Santa's flight (scene SantaFlight), then the game
        // closes. Without the flight scene: the circle closes on the ceremony and the game closes.
        float t = _endTime, ceremonyStart = END_PAUSE + END_WHITE_IN;
        float white = 0f, iris = 1f, gauge = -1f;
        bool board = false;
        float p = t - ceremonyStart, flightStart = PodiumSeconds + END_WHITE_IN; // p: seconds into the ceremony
        bool flightReady = _flight != null && _flight.ViewCamera != null;
        if (t < END_PAUSE) { message = ElfLoc.Get("TIME_UP"); big = true; }
        else if (t < ceremonyStart) white = (t - END_PAUSE) / END_WHITE_IN;
        else if (p < PodiumSeconds || !flightReady && !_flightStarted)
        {
            if (!_podiumBuilt) BuildPodium();
            board = true;
            white = 1f - p / END_WHITE_OUT;
            gauge = Mathf.Clamp01(1f - p / PodiumSeconds);
            if (p >= PodiumSeconds)
            {
                // No flight scene: the circle closes on the ceremony.
                iris = 1f - (p - PodiumSeconds) / IRIS_SECONDS;
                if (!_irisSound) { _irisSound = true; PlaySfx(_sounds.Iris); }
                if (p >= PodiumSeconds + IRIS_SECONDS + 0.4f) QuitGame();
            }
            else if (Time.time >= _nextConfetti && _podiumSpots.Count > 0)
            {
                // Star bursts over the podium, in the teams' colors.
                _nextConfetti = Time.time + 0.3f;
                int k = Random.Range(0, _podiumSpots.Count);
                ElfArt.Sparkle(_podiumSpots[k] + Random.insideUnitSphere * 1.2f, _podiumColors[k]);
            }
        }
        else if (p < flightStart) { board = true; white = (p - PodiumSeconds) / END_WHITE_IN; } // white over the ceremony
        else if (!_flightOver)
        {
            // Its last seconds: the black circle closes and the sound fades out (instead of its white).
            float left = _flight != null ? _flight.Duration - (p - flightStart) : 0f;
            white = UpdateSantaFlight(p - flightStart);
            iris = Mathf.Clamp01(left / IRIS_SECONDS);
            if (iris < 1f && !_irisSound) { _irisSound = true; PlaySfx(_sounds.Iris); }
        }
        else
        {
            iris = 0f; // end of the flight: black, then the game closes
            _closeTime += dt;
            if (_closeTime > 0.3f) QuitGame();
        }
        if (iris < 1f) AudioListener.volume = Mathf.Clamp01(iris); // sound fading out with the closing circle
        // Ceremony camera followed every frame (not during the flight): it can be moved in the Scene view during Play.
        if (_podiumBuilt && !_flightStarted && _ceremonyCamera != null)
            foreach (Camera cam in _cameras)
            {
                cam.transform.SetPositionAndRotation(_ceremonyCamera.transform.position, _ceremonyCamera.transform.rotation);
                cam.fieldOfView = _ceremonyCamera.fieldOfView;
            }
        for (int i = 0; i < _huds.Count; i++)
        {
            _huds[i].SetWhite(Mathf.Clamp01(white));
            _huds[i].SetIris(Mathf.Clamp01(iris));
            _huds[i].SetPodiumGauge(board ? gauge : -1f, Mathf.CeilToInt(Mathf.Max(0f, gauge) * PodiumSeconds));
            _huds[i].ShowBoard(_podiumBuilt && board, Gifts, UnfinishedLoaded);
        }
    }

    /// <summary>Podium (built under the white screen): one step per team with players, most toys first (ties share the
    /// rank), its elves on it celebrating, team name and score above them; the line is hidden.</summary>
    void BuildPodium()
    {
        _podiumBuilt = true;
        PlaySfx(_sounds.Ceremony);
        if (_ceremonyDecor != null) _ceremonyDecor.SetActive(true);
        // Ceremony (no podium) when the map has its gift socle or its own ceremony camera and spots.
        if (_giftPile != null || (_ceremonyCamera != null && _ceremonySpots != null)) { BuildCeremony(); HideLine(); if (_giftPile != null || SantaPoint("Santa Ceremony Spot") != null) { _ceremonySanta = true; StartCoroutine(CeremonySanta()); } return; }
        List<ElfTeam> ranked = _teams.FindAll(team => team.HasPlayers);
        if (ranked.Count == 0) ranked = new List<ElfTeam>(_teams);
        ranked.Sort((a, b) => b.Processed.CompareTo(a.Processed));

        Pose centre = ElfPath.At(_viewS.Count > 0 ? _viewS[0] : _screenWidth * 0.5f); // where screen 1's camera aims
        int stepCount = Mathf.Min(ranked.Count, PODIUM_X.Length);
        float minX = 0f, maxX = 0f;
        for (int i = 0; i < stepCount; i++) { minX = Mathf.Min(minX, PODIUM_X[i]); maxX = Mathf.Max(maxX, PODIUM_X[i]); }
        float shift = -(minX + maxX) * 0.5f; // the steps centred in the view
        Transform podium = new GameObject("Podium").transform;
        podium.SetPositionAndRotation(centre.position, centre.rotation);
        podium.localScale = Vector3.one * PODIUM_SCALE; // seen from the game camera of screen 1
        float elfHeight = _assets != null ? _assets.ElfHeight : 3.2f;
        int rank = 0;
        for (int i = 0; i < ranked.Count && i < PODIUM_X.Length; i++)
        {
            ElfTeam team = ranked[i];
            if (i > 0 && team.Processed < ranked[i - 1].Processed) rank = i;
            float h = PODIUM_HEIGHTS[rank];
            Transform step = new GameObject("Step" + (i + 1)).transform;
            step.SetParent(podium, false);
            step.localPosition = new Vector3(PODIUM_X[i] + shift, 0f, 0f);
            ElfArt.Prim(PrimitiveType.Cube, step, new Vector3(0f, h * 0.5f, 0f), new Vector3(3.1f, h, 2.4f), PODIUM_COLORS[rank], "Block");
            ElfArt.Label(step, new Vector3(0f, h * 0.5f, -1.25f), (rank + 1).ToString(), 14f, Color.white);

            // The team's elves (the players who played; all of them when nobody did) move onto their step.
            List<ElfAvatar> elves = new List<ElfAvatar>();
            Color teamColor = PODIUM_COLORS[rank];
            foreach (ElfStation machine in team.Machines)
                for (int m = 0; m < machine.Avatars.Count; m++)
                    if (machine.Avatars[m].Visible) { elves.Add(machine.Avatars[m]); teamColor = GetPlayerColor(machine.Members[m]); }
            if (elves.Count == 0)
                foreach (ElfStation machine in team.Machines) elves.AddRange(machine.Avatars);
            float spacing = Mathf.Min(1f, 2.9f / Mathf.Max(1, elves.Count));
            for (int e = 0; e < elves.Count; e++)
            {
                ElfAvatar elf = elves[e];
                elf.SetActive(true);
                elf.Root.SetParent(step, false);
                elf.Root.localPosition = new Vector3((e - (elves.Count - 1) * 0.5f) * spacing, h, 0f);
                elf.Root.localRotation = Quaternion.identity;
                elf.Root.localScale = Vector3.one * 0.6f;
                elf.Celebrate();
            }
            // Team step names ("Wrap", "Paint"...) hidden for now: a better UI will come later.
            ElfArt.Label(step, new Vector3(0f, h + elfHeight * 0.6f + 2.1f, 0f), $"{team.Name.Substring(team.Name.IndexOf(". ") + 1).Trim()}\n<size=150%>{team.Processed}</size>", 5f, Color.white).gameObject.SetActive(false);
            _podiumSpots.Add(step.position + centre.rotation * new Vector3(0f, (h + 2.5f) * PODIUM_SCALE, 0f));
            _podiumColors.Add(teamColor);
        }
        Light light = new GameObject("PodiumLight").AddComponent<Light>();
        light.transform.SetParent(podium, false);
        light.transform.localPosition = new Vector3(0f, 7f, -4f);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.9f, 0.75f);
        light.range = 18f;
        light.intensity = 20f;

        HideLine();

        // Every screen shows the podium, through the game camera of screen 1 (its view is clear of the decor).
        if (_cameras.Count == 0) return;
        Vector3 viewPosition = _cameras[0].transform.position;
        Quaternion viewRotation = _cameras[0].transform.rotation;
        foreach (Camera cam in _cameras) cam.transform.SetPositionAndRotation(viewPosition, viewRotation);
        _occluders.CopyTo(_cameras[0], _cameras);
    }

    /// <summary>The line goes away: machines, claws and sleighs, boards, belt, spawner, bin, toys.</summary>
    void HideLine()
    {
        // 1 screen: the sleighs full of gifts stay for the celebration.
        if (ElfPath.Current == ElfPath.Layout.Straight)
        {
            Transform kept = new GameObject("CeremonySleighs").transform;
            foreach (ElfStation station in _stations) if (station.IsLoader) station.KeepSleighs(kept);
        }
        foreach (ElfStation station in _stations) if (station.Root != null) station.Root.gameObject.SetActive(false);
        if (_boardsRoot != null) _boardsRoot.gameObject.SetActive(false);
        if (_bin != null) _bin.gameObject.SetActive(false);
        if (_workshop != null)
        {
            if (_workshop.Belt != null) _workshop.Belt.gameObject.SetActive(false);
            foreach (string name in new[] { "SpawnerMachine", "SpawnerPivot" })
            {
                Transform spawner = _workshop.transform.Find(name);
                if (spawner != null) spawner.gameObject.SetActive(false);
            }
        }
        foreach (ElfToy toy in _toys) toy.Destroy();
        foreach (ElfToy toy in _binned) toy.Destroy();
        _toys.Clear();
        _binned.Clear();
    }


    readonly List<Transform> _ceremonyLabels = new List<Transform>();
    bool _facingHooked;


    Vector3 SpotsCentre()
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        if (_ceremonySpots != null) foreach (Transform team in _ceremonySpots) { sum += team.position; n++; }
        return n > 0 ? sum / n : ElfPath.At(_viewS.Count > 0 ? _viewS[0] : _screenWidth * 0.5f).position;
    }
    /// <summary>Ceremony labels face whichever screen camera is rendering (every screen reads them the right way).</summary>
    void FaceLabels(UnityEngine.Rendering.ScriptableRenderContext context, Camera cam)
    {
        foreach (Transform label in _ceremonyLabels)
            if (label != null) label.rotation = Quaternion.LookRotation(label.position - cam.transform.position);
        // Station feedback signs and "Jump to play" pills: turned toward the camera drawing them (the ring's opposite
        // screen saw them from behind, mirrored).
        for (int i = Billboards.Count - 1; i >= 0; i--)
        {
            Transform t = Billboards[i];
            if (t == null) { Billboards.RemoveAt(i); continue; }
            if (!t.gameObject.activeInHierarchy) continue;
            Vector3 d = t.position - cam.transform.position;
            if (d.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(d);
        }
    }

    /// <summary>World texts that always face the screen camera rendering them (FaceLabels).</summary>
    public static readonly List<Transform> Billboards = new List<Transform>();

    /// <summary>Ring / terraces ending: no podium. Every screen shows the same view of the gift socle (from screen 1's
    /// side); the teams stand on the floor in front of it, on both sides (1st and 2nd closest to the middle), all facing
    /// that camera, with rank / step / score above them, and a big label with the gifts delivered above the pile.</summary>
    void BuildCeremony()
    {
        List<ElfTeam> ranked = _teams.FindAll(team => team.HasPlayers);
        if (ranked.Count == 0) ranked = new List<ElfTeam>(_teams);
        ranked.Sort((a, b) => b.Processed.CompareTo(a.Processed));
        // Centre: the gift socle, or (no socle: 1-screen map) the middle of the ceremony spots.
        Vector3 centre = _giftPile != null ? _giftPile.position : SpotsCentre();
        float floorY = ElfPath.At(0f).position.y, radius = _pileRadius + 2.2f;

        // The one camera: the scene's Ceremony Camera (pose and field of view) if set, else from screen 1's side,
        // high enough to see the pile over the elves.
        Vector3 eye;
        if (_ceremonyCamera != null)
        {
            eye = _ceremonyCamera.transform.position;
            foreach (Camera cam in _cameras)
            {
                cam.transform.SetPositionAndRotation(eye, _ceremonyCamera.transform.rotation);
                cam.fieldOfView = _ceremonyCamera.fieldOfView;
            }
        }
        else
        {
            Vector3 side = (_cameraPoses.Count > 0 ? _cameraPoses[0].position : centre + Vector3.back) - centre;
            side.y = 0f;
            eye = centre + side.normalized * (radius + 21f) + Vector3.up * 11f;
            foreach (Camera cam in _cameras)
            {
                cam.transform.position = eye;
                cam.transform.LookAt(centre + Vector3.up * 3f); // a little high: the end board covers the top of the screen
            }
        }
        Vector3 dir = eye - centre;
        dir.y = 0f;
        dir.Normalize();
        _occluders.Clear();
        float front = Mathf.Atan2(dir.x, dir.z);

        Transform ring = new GameObject("Ceremony").transform;
        // In front of the socle, on both sides of the middle, the best ranks nearest to it.
        // A straight row across the view, in front of the socle (just outside its edge), with a gap in the middle
        // for the pile: nobody stands behind anybody.
        Vector3 right = Vector3.Cross(Vector3.up, -dir).normalized;
        float depth = _pileRadius + 1.5f, elfStep = 1.7f, teamGap = 1.1f; // the socle edge is at _pileRadius + 0.6
        float[] cursor = { 2.6f, 2.6f }; // right, left of the middle
        int rank = 0;
        // Ceremony Spots made of single points (no Elf children, e.g. 1-screen map): one point per character, in rank
        // order (1st team's elves first).
        List<Transform> spots = new List<Transform>();
        bool flatSpots = _ceremonySpots != null;
        if (flatSpots)
            foreach (Transform child in _ceremonySpots)
            {
                if (!child.gameObject.activeSelf) continue;
                if (child.childCount > 0) { flatSpots = false; break; }
                spots.Add(child);
            }
        flatSpots &= spots.Count > 0;
        int spotIndex = 0, arcCount = 0;
        // 2-4 screens: one straight row across the view, level with the socle centre (same distance to the camera: no
        // elf hides another), a gap for the pile in the middle, best ranks nearest to it, alternately right and left;
        // Santa at the end of the left side. The step (and the elves' size, if needed) fits the camera's width.
        int total = 0;
        foreach (ElfTeam team in ranked)
        {
            int visible = 0, all = 0;
            foreach (ElfStation machine in team.Machines) for (int m = 0; m < machine.Avatars.Count; m++) { all++; if (machine.Avatars[m].Visible) visible++; }
            total += visible > 0 ? visible : all;
        }
        int nRight = (total + 1) / 2, nLeft = total / 2;
        Camera view = _cameras.Count > 0 ? _cameras[0] : null;
        Vector3 viewFwd = view != null ? view.transform.forward : -dir;
        float depthToCentre = Mathf.Max(1f, Vector3.Dot(centre - eye, viewFwd));
        float halfFov = view != null ? Mathf.Atan(Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) * view.aspect) : 0.6f;
        float halfWidth = depthToCentre * Mathf.Tan(halfFov) * 0.9f, gap = _pileRadius + 1f;
        float step = Mathf.Min(ROW_STEP, (halfWidth - gap) / Mathf.Max(1f, Mathf.Max(nRight, nLeft + SANTA_SLOTS)));
        _ceremonyScale = Mathf.Clamp(step / ROW_STEP, 0.55f, 1f);
        _ceremonySantaSpot = centre + right * -(gap + nLeft * step + SANTA_SLOTS * step * 0.5f);
        _ceremonySantaSpot.y = floorY;
        for (int i = 0; i < ranked.Count; i++)
        {
            ElfTeam team = ranked[i];
            if (i > 0 && team.Processed < ranked[i - 1].Processed) rank = i;
            float angle;
            List<ElfAvatar> elves = new List<ElfAvatar>();
            Color teamColor = PODIUM_COLORS[Mathf.Min(rank, PODIUM_COLORS.Length - 1)];
            foreach (ElfStation machine in team.Machines)
                for (int m = 0; m < machine.Avatars.Count; m++)
                    if (machine.Avatars[m].Visible) { elves.Add(machine.Avatars[m]); teamColor = GetPlayerColor(machine.Members[m]); }
            if (elves.Count == 0)
                foreach (ElfStation machine in team.Machines) elves.AddRange(machine.Avatars);
            // Teams one after the other outward from the middle, alternately right and left.
            int si = i % 2;
            float side = si == 0 ? 1f : -1f, first = cursor[si];
            angle = side * (first + (elves.Count - 1) * elfStep * 0.5f); // lateral position of the team centre
            cursor[si] += elves.Count * elfStep + teamGap;
            // Scene spots (Ceremony Spots / Team N / Elf N), when set: the team at rank i takes group i.
            Transform group = !flatSpots && _ceremonySpots != null && i < _ceremonySpots.childCount ? _ceremonySpots.GetChild(i) : null;
            for (int e = 0; e < elves.Count; e++)
            {
                float x = side * (first + e * elfStep);
                Vector3 p = centre + right * x + dir * depth;
                p.y = floorY;
                if (group != null) p = e < group.childCount ? group.GetChild(e).position : group.position + group.right * (1.7f * e);
                if (flatSpots)
                {
                    Transform last = spots[spots.Count - 1];
                    p = spotIndex < spots.Count ? spots[spotIndex].position : last.position + last.right * (1.7f * (spotIndex - spots.Count + 1));
                    spotIndex++;
                }
                if (_giftPile != null)
                {
                    int rowSide = arcCount % 2, slot = arcCount / 2; // right, left, right... from the middle
                    arcCount++;
                    p = centre + right * ((rowSide == 0 ? 1f : -1f) * (gap + (slot + 0.5f) * step));
                    p.y = floorY;
                }
                ElfAvatar elf = elves[e];
                elf.SetActive(true);
                elf.Root.SetParent(ring, true);
                elf.Root.position = p;
                elf.Root.rotation = Quaternion.LookRotation(new Vector3(p.x - eye.x, 0f, p.z - eye.z)); // faces the camera
                elf.Root.localScale = Vector3.one * (_giftPile != null ? _ceremonyScale : 1f); // smaller only if the row would not fit the view
                elf.Celebrate();
            }
            // Label above the middle of the team.
            Vector3 top = centre + right * angle + dir * depth;
            top.y = floorY + 5.2f;
            if (group != null) top = group.position + Vector3.up * 5.2f;
            TMPro.TextMeshPro label = ElfArt.Label(ring, Vector3.zero, $"<size=150%>#{rank + 1}</size>\n{team.Name.Substring(team.Name.IndexOf(". ") + 1).Trim()}  {team.Processed}", 6f, PODIUM_COLORS[Mathf.Min(rank, PODIUM_COLORS.Length - 1)]);
            label.transform.position = top;
            label.gameObject.SetActive(false); // team step names hidden for now: a better UI will come later
            _ceremonyLabels.Add(label.transform);
            _podiumSpots.Add(top + Vector3.down * 2f);
            _podiumColors.Add(teamColor);
        }

        // Confetti over the pile too (the gifts delivered are on the end board, ElfHud.ShowBoard).
        _podiumSpots.Add(centre + Vector3.up * 3f);
        _podiumColors.Add(ElfArt.Gold);
        if (!_facingHooked) { _facingHooked = true; UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += FaceLabels; }
    }
}
