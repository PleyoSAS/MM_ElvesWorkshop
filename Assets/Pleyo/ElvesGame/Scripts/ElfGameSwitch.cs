using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Role switch, once per game (at _switchTime of play, after any other event): "Switch stations!", the belt slows down
/// to a stop, the players change stations (each keeps his own score), then the belt speeds up again.
/// - 1 screen: every elf turns and jumps onto the next station's button (the last station's elves leap over everybody
///   to the first one).
/// - 2-4 screens: every screen's team moves one notch to the right, onto the next screen's stations (the last one goes
///   on round the ring to the first): its elves jump along the ring and the screen's camera travels with them, so each
///   screen keeps showing its own players. When the two parts have a different number of player machines, the team is
///   spread over the new machines.
/// The stations then take their new players (buttons, colors, letters, lights, score boards). Machines without a
/// player stay run by the bot.
/// </summary>
public partial class ElfGame
{
    [Header("Role switch")]
    [SerializeField] bool _roleSwitch = true;
    [Tooltip("Play time (seconds after \"Go!\") of the switch (waits for the other events).")]
    [SerializeField] float _switchTime = 60f;
    [Tooltip("Seconds for the belt to slow down to a stop (and to speed up again).")]
    [SerializeField] float _switchRamp = 1.4f;
    [Tooltip("2-4 screens: seconds of a team's move to the next screen's part of the line (camera with it), for one screen of distance (longer when it goes round the ring).")]
    [SerializeField] float _switchTravel = 1.6f;
    [Tooltip("2-4 screens: height (m) of the elves' jump while they move to the next part.")]
    [SerializeField] float _switchHop = 1.5f;

    bool _switchStarted, _roleSwitching, _switchMoving; // _switchMoving: until the elves are on their new stations (no jumps)
    float _switchTitle, _flow = 1f;

    void UpdateRoleSwitch(float elapsed)
    {
        if (!_roleSwitch || _switchStarted || elapsed < _switchTime || DarkSantaBusy || MalfunctionActive) return;
        _switchStarted = true;
        StartCoroutine(RoleSwitchRoutine());
    }

    IEnumerator RoleSwitchRoutine()
    {
        _roleSwitching = true;
        _switchMoving = true;
        _switchTitle = 2.6f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / _switchRamp) { _flow = 1f - Mathf.SmoothStep(0f, 1f, t); yield return null; }
        _flow = 0f;

        List<KeyValuePair<ElfStation, ElfStation.MemberBlock>> moves = new List<KeyValuePair<ElfStation, ElfStation.MemberBlock>>();
        List<Coroutine> jumps = new List<Coroutine>();
        if (_screens.Count > 1 && ElfPath.Current == ElfPath.Layout.Ring) ShiftTeams(moves, jumps);
        else RotateStations(moves, jumps);
        foreach (Coroutine c in jumps) yield return c;

        // The stations take their new players.
        foreach (KeyValuePair<ElfStation, ElfStation.MemberBlock> move in moves) move.Key.SetMembers(move.Value);
        UpdateChains(); // 6 players on a screen: its machines chained (ElfGameSixPlayers.cs)
        _byTrampoline.Clear();
        foreach (ElfStation station in _stations)
            for (int m = 0; m < station.Members.Count; m++) _byTrampoline[station.Members[m]] = new KeyValuePair<ElfStation, int>(station, m);
        RebuildPlayerLights();
        _switchMoving = false; // the players jump again at once (the belt speeds up meanwhile)
        if (_boardsRoot != null)
        {
            _boards.ClearPlayers(_boardsRoot);
            _boards.Build(_boardsRoot, _teams.Count, null, _stations, GetPlayerColor, GetPlayerLetter, _beltY - 0.05f, _beltFrontZ - 0.03f);
        }
        foreach (ElfStation station in _stations)
            for (int m = 0; m < station.Members.Count; m++) ElfArt.Sparkle(station.StandWorld(m, station.Members.Count), GetPlayerColor(station.Members[m]));

        yield return new WaitForSeconds(0.4f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / _switchRamp) { _flow = Mathf.SmoothStep(0f, 1f, t); yield return null; }
        _flow = 1f;
        _roleSwitching = false;
    }

    /// <summary>1 screen: the stations of each screen, in step order; each takes the players of the previous one.</summary>
    void RotateStations(List<KeyValuePair<ElfStation, ElfStation.MemberBlock>> moves, List<Coroutine> jumps)
    {
        Dictionary<int, List<ElfStation>> screens = new Dictionary<int, List<ElfStation>>();
        foreach (ElfStation station in _stations)
        {
            if (_screens.Count == 1 && station.IsLoader) continue; // 1 screen: the claw stays the bot's (players on steps 1-3)
            int s = ScreenOf(station.MachineX);
            if (!screens.TryGetValue(s, out List<ElfStation> list)) screens[s] = list = new List<ElfStation>();
            list.Add(station);
        }
        foreach (List<ElfStation> line in screens.Values)
        {
            if (line.Count < 2) continue;
            line.Sort((a, b) => a.Index.CompareTo(b.Index));
            for (int i = 0; i < line.Count; i++)
            {
                ElfStation from = line[i], to = line[(i + 1) % line.Count];
                ElfStation.MemberBlock block = from.TakeMembers();
                moves.Add(new KeyValuePair<ElfStation, ElfStation.MemberBlock>(to, block));
                bool over = i == line.Count - 1; // last station -> first: big leap over the others
                for (int m = 0; m < from.Avatars.Count; m++)
                    jumps.Add(StartCoroutine(SwitchJump(from.Avatars[m], to.StandWorld(m, from.Avatars.Count), to.Root.rotation, over, m * 0.08f)));
            }
        }
    }

    /// <summary>2-4 screens: the team of each part of the line (its player machines) moves to the next part's player
    /// machines (the last part's to the first, on round the ring); the screen cameras travel with their team.</summary>
    void ShiftTeams(List<KeyValuePair<ElfStation, ElfStation.MemberBlock>> moves, List<Coroutine> jumps)
    {
        int n = _screens.Count;
        float ring = 2f * Mathf.PI * ElfPath.RingRadius;
        List<ElfStation>[] parts = new List<ElfStation>[n];
        for (int k = 0; k < n; k++) parts[k] = new List<ElfStation>();
        foreach (ElfStation station in _stations)
            if (station.Members.Count > 0) parts[ScreenOf(station.MachineX)].Add(station);
        foreach (List<ElfStation> part in parts) part.Sort((a, b) => a.Index.CompareTo(b.Index));

        // Where each part's camera aims now (the screen whose camera shows it moves along with its team).
        float[] partView = new float[n];
        int[] cameraOf = new int[n];
        for (int k = 0; k < n; k++) cameraOf[k] = -1;
        for (int i = 0; i < n && i < _viewS.Count; i++)
        {
            int k = ScreenOf(_viewS[i] % ring);
            partView[k] = _viewS[i];
            cameraOf[k] = i;
        }

        for (int k = 0; k < n; k++)
        {
            List<ElfStation> from = parts[k], to = parts[(k + 1) % n];
            if (from.Count == 0 || to.Count == 0) continue;
            // A team (one step: its machines) lands on a team with as many machines, so the teams keep their players and
            // their toys (scores, crowns); otherwise in step order.
            if (from.Count == to.Count && MatchTeams(from, to, out List<ElfStation> fromTeams, out List<ElfStation> toTeams)) { from = fromTeams; to = toTeams; }
            // Members of the team, in order, and the machine / slot each one gets.
            List<ElfStation.MemberBlock> taken = new List<ElfStation.MemberBlock>();
            foreach (ElfStation station in from) taken.Add(station.TakeMembers());
            List<ElfStation.MemberBlock> blocks = taken.Count == to.Count ? taken : Spread(taken, to.Count);
            for (int j = 0; j < to.Count; j++) moves.Add(new KeyValuePair<ElfStation, ElfStation.MemberBlock>(to[j], blocks[j]));

            // Travel along the ring, always forward (to the right).
            float camFrom = partView[k], camTo = partView[(k + 1) % n];
            while (camTo <= camFrom + 0.5f) camTo += ring;
            float distance = camTo - camFrom;
            float seconds = _switchTravel * Mathf.Sqrt(distance / _screenWidth);
            float delay = 0.5f;
            if (cameraOf[k] >= 0) jumps.Add(StartCoroutine(CameraTravel(cameraOf[k], camFrom, camTo, seconds, delay)));

            // Each elf flies to the slot its player gets (same order as the blocks).
            int fromStation = 0, fromSlot = 0;
            for (int j = 0; j < to.Count; j++)
                for (int m = 0; m < blocks[j].Members.Count; m++)
                {
                    while (fromStation < from.Count && fromSlot >= from[fromStation].Avatars.Count) { fromStation++; fromSlot = 0; }
                    if (fromStation >= from.Count) break;
                    ElfStation source = from[fromStation];
                    ElfAvatar elf = source.Avatars[fromSlot++];
                    float a0 = source.MachineX, a1 = to[j].MachineX;
                    while (a1 <= a0 + 0.5f) a1 += ring;
                    jumps.Add(StartCoroutine(TravelJump(elf, a0, a1, to[j].StandWorld(m, blocks[j].Members.Count), to[j].Root.rotation, seconds, delay + (fromStation + fromSlot) * 0.04f)));
                }
        }
    }

    /// <summary>Machines of both parts grouped by team, each team of from paired with a team of to with as many machines
    /// (false when some team has no match).</summary>
    static bool MatchTeams(List<ElfStation> from, List<ElfStation> to, out List<ElfStation> fromOrder, out List<ElfStation> toOrder)
    {
        fromOrder = new List<ElfStation>();
        toOrder = new List<ElfStation>();
        List<List<ElfStation>> a = ByTeam(from), b = ByTeam(to);
        bool[] used = new bool[b.Count];
        foreach (List<ElfStation> team in a)
        {
            int pick = -1;
            for (int j = 0; j < b.Count && pick < 0; j++) if (!used[j] && b[j].Count == team.Count) pick = j;
            if (pick < 0) return false;
            used[pick] = true;
            fromOrder.AddRange(team);
            toOrder.AddRange(b[pick]);
        }
        return true;
    }

    static List<List<ElfStation>> ByTeam(List<ElfStation> stations)
    {
        List<List<ElfStation>> groups = new List<List<ElfStation>>();
        foreach (ElfStation station in stations)
        {
            List<ElfStation> group = groups.Find(g => g[0].Team == station.Team);
            if (group == null) groups.Add(group = new List<ElfStation>());
            group.Add(station);
        }
        return groups;
    }

    /// <summary>The team's players spread over count machines (in order, round-robin), each with his own score.</summary>
    static List<ElfStation.MemberBlock> Spread(List<ElfStation.MemberBlock> taken, int count)
    {
        List<int> members = new List<int>();
        List<int> scores = new List<int>();
        List<bool> active = new List<bool>();
        List<float> seen = new List<float>(), land = new List<float>();
        foreach (ElfStation.MemberBlock b in taken)
            for (int i = 0; i < b.Members.Count; i++)
            {
                members.Add(b.Members[i]);
                scores.Add(i < b.Scores.Length ? b.Scores[i] : 0);
                active.Add(i < b.Active.Length && b.Active[i]);
                seen.Add(i < b.LastSeen.Length ? b.LastSeen[i] : 0f);
                land.Add(i < b.LastLand.Length ? b.LastLand[i] : 0f);
            }
        int processed = 0;
        bool crown = false;
        foreach (ElfStation.MemberBlock b in taken) { processed += b.Processed; crown |= b.Crown; }
        List<ElfStation.MemberBlock> blocks = new List<ElfStation.MemberBlock>();
        for (int j = 0; j < count; j++)
        {
            List<int> idx = new List<int>();
            for (int i = j; i < members.Count; i += count) idx.Add(i);
            blocks.Add(new ElfStation.MemberBlock
            {
                Members = idx.ConvertAll(i => members[i]),
                Scores = idx.ConvertAll(i => scores[i]).ToArray(),
                Active = idx.ConvertAll(i => active[i]).ToArray(),
                LastSeen = idx.ConvertAll(i => seen[i]).ToArray(),
                LastLand = idx.ConvertAll(i => land[i]).ToArray(),
                Processed = processed / count + (j < processed % count ? 1 : 0), // the team's toys, shared out
                Crown = crown && idx.Count > 0,
            });
        }
        return blocks;
    }

    /// <summary>A screen camera travels along the ring with its team (same easing as the elves, so they stay in the
    /// frame); the decor in front of it is hidden as it goes, then for its new part of the line.</summary>
    IEnumerator CameraTravel(int screen, float from, float to, float seconds, float delay)
    {
        yield return new WaitForSeconds(delay);
        float rebuild = 0f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            _viewS[screen] = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            rebuild -= Time.deltaTime;
            if (rebuild <= 0f)
            {
                rebuild = 0.05f;
                float s = _viewS[screen];
                _occluders.Build(_cameras[screen], _decor, OccluderTargets(s - _screenWidth * 0.6f, s + _screenWidth * 0.6f));
            }
            yield return null;
        }
        _viewS[screen] = to;
        yield return null; // the camera reaches its pose this frame
        int k = ScreenOf(to % (2f * Mathf.PI * ElfPath.RingRadius));
        _occluders.Build(_cameras[screen], _decor, OccluderTargets(Quarter(k) * _screenWidth + 1f, Mathf.Min((Quarter(k) + 1) * _screenWidth, _endX + 1f)));
    }

    /// <summary>2-4 screens: the elf turns toward the right, crouches, hops along the ring to its new button (in step with
    /// its camera: it seems to jump in place while the workshop scrolls by), turns back to the camera and lands squashed.</summary>
    IEnumerator TravelJump(ElfAvatar elf, float a0, float a1, Vector3 target, Quaternion landing, float seconds, float delay)
    {
        Transform r = elf.Root;
        if (r == null) yield break;
        Vector3 start = r.position, scale = r.localScale;
        Quaternion rest = r.rotation;
        Pose p0 = ElfPath.At(a0), p1 = ElfPath.At(a1);
        Vector3 local0 = Quaternion.Inverse(p0.rotation) * (start - p0.position);
        Vector3 local1 = Quaternion.Inverse(p1.rotation) * (target - p1.position);
        Quaternion facing = Quaternion.LookRotation(ElfPath.Tangent(a0), Vector3.up);
        // Turn (smoothly) and crouch, all together (the camera starts with the hop).
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
        {
            r.rotation = Quaternion.Slerp(rest, facing, Mathf.SmoothStep(0f, 1f, t));
            float c = Mathf.Sin(t * Mathf.PI * 0.5f) * 0.18f;
            r.localScale = new Vector3(scale.x * (1f + c * 0.5f), scale.y * (1f - c), scale.z * (1f + c * 0.5f));
            yield return null;
        }
        yield return new WaitForSeconds(Mathf.Max(0f, delay - 0.5f));
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            float a = Mathf.Lerp(a0, a1, e);
            Pose p = ElfPath.At(a);
            float hop = 4f * _switchHop * t * (1f - t);
            r.position = p.position + p.rotation * Vector3.Lerp(local0, local1, e) + Vector3.up * hop;
            Quaternion along = Quaternion.LookRotation(ElfPath.Tangent(a), Vector3.up);
            r.rotation = Quaternion.Slerp(along, landing, Mathf.SmoothStep(0.65f, 1f, t)); // turns back to the camera before landing
            float s = Mathf.Abs(1f - 2f * t) * 0.15f;
            r.localScale = new Vector3(scale.x * (1f - s * 0.4f), scale.y * (1f + s), scale.z * (1f - s * 0.4f));
            yield return null;
        }
        r.position = target;
        r.rotation = landing;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
        {
            float c = Mathf.Sin(t * Mathf.PI) * 0.22f;
            r.localScale = new Vector3(scale.x * (1f + c * 0.5f), scale.y * (1f - c), scale.z * (1f + c * 0.5f));
            yield return null;
        }
        r.localScale = scale;
    }

    /// <summary>The elf turns toward its next station, crouches, jumps in an arc onto its button (a big leap over the
    /// others for the last station) and lands squashed.</summary>
    IEnumerator SwitchJump(ElfAvatar elf, Vector3 target, Quaternion landing, bool over, float delay)
    {
        Transform r = elf.Root;
        if (r == null) yield break;
        yield return new WaitForSeconds(delay);
        Vector3 start = r.position, scale = r.localScale;
        Quaternion rest = r.rotation;
        Vector3 dir = target - start;
        dir.y = 0f;
        Quaternion facing = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir) : rest;
        // Turn (smoothly) and crouch.
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
        {
            r.rotation = Quaternion.Slerp(rest, facing, Mathf.SmoothStep(0f, 1f, t));
            float c = Mathf.Sin(t * Mathf.PI * 0.5f) * 0.18f;
            r.localScale = new Vector3(scale.x * (1f + c * 0.5f), scale.y * (1f - c), scale.z * (1f + c * 0.5f));
            yield return null;
        }
        // Arc (stretched in the air).
        float height = over ? 9f : 3.5f, seconds = over ? 1.5f : 0.9f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
        {
            r.position = Vector3.Lerp(start, target, t) + Vector3.up * (4f * height * t * (1f - t));
            r.rotation = Quaternion.Slerp(facing, landing, Mathf.SmoothStep(0.35f, 1f, t)); // turns back to the camera while flying
            float s = Mathf.Abs(1f - 2f * t) * 0.15f;
            r.localScale = new Vector3(scale.x * (1f - s * 0.4f), scale.y * (1f + s), scale.z * (1f - s * 0.4f));
            yield return null;
        }
        r.position = target;
        r.rotation = landing;
        // Landing squash.
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
        {
            float c = Mathf.Sin(t * Mathf.PI) * 0.22f;
            r.localScale = new Vector3(scale.x * (1f + c * 0.5f), scale.y * (1f - c), scale.z * (1f + c * 0.5f));
            yield return null;
        }
        r.localScale = scale;
    }
}
