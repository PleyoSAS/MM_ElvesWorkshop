using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Role switch, once per game (at _switchTime of play, after any other event): "Switch stations!", the belt slows down
/// to a stop, every elf of a screen turns and jumps onto the next station's button (the last station's elves leap
/// over everybody to the first one), and the stations take their new players (buttons, colors, letters, lights, score
/// boards: each player keeps his own score); then the belt speeds up again. Stations without a player stay run by
/// the bot (the players' stations shift by one, whoever runs them).
/// </summary>
public partial class ElfGame
{
    [Header("Role switch")]
    [SerializeField] bool _roleSwitch = true;
    [Tooltip("Play time (seconds after \"Go!\") of the switch (waits for the other events).")]
    [SerializeField] float _switchTime = 60f;
    [Tooltip("Seconds for the belt to slow down to a stop (and to speed up again).")]
    [SerializeField] float _switchRamp = 1.4f;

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

        // Stations of each screen, in step order; each takes the players of the previous one.
        Dictionary<int, List<ElfStation>> screens = new Dictionary<int, List<ElfStation>>();
        foreach (ElfStation station in _stations)
        {
            if (_screens.Count == 1 && station.IsLoader) continue; // 1 screen: the claw stays the bot's (players on steps 1-3)
            int s = ScreenOf(station.MachineX);
            if (!screens.TryGetValue(s, out List<ElfStation> list)) screens[s] = list = new List<ElfStation>();
            list.Add(station);
        }
        List<KeyValuePair<ElfStation, ElfStation.MemberBlock>> moves = new List<KeyValuePair<ElfStation, ElfStation.MemberBlock>>();
        List<Coroutine> jumps = new List<Coroutine>();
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
        foreach (Coroutine c in jumps) yield return c;

        // The stations take their new players.
        foreach (KeyValuePair<ElfStation, ElfStation.MemberBlock> move in moves) move.Key.SetMembers(move.Value);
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
