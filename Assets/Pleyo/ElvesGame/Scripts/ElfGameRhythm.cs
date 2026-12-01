using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rhythm events of the toy spawner, planned at "Go!":
/// - Off-beat: now and then the toy flow shifts by half a beat (the next box comes later, every following one keeps the
///   new phase): the players break their rhythm once, then find a stable one again. Rare, never two in a row, never in
///   the first seconds of play (nor in the tutorial / countdown: only planned during the play).
/// - Gift rush: 1-3 times per game, for 5-8 s, boxes come much closer than usual (hard to process them all). Announced by
///   a short title and a sound; never during an off-beat (kept clear around it), nor during the role switch or a spawner malfunction.
/// Every value can be tuned in the Inspector (ElfGame).
/// </summary>
public partial class ElfGame
{
    [Header("Off-beat (rhythm shift)")]
    [SerializeField] bool _offbeat = true;
    [Tooltip("Off-beats per game (min, max).")]
    [SerializeField] Vector2Int _offbeatCount = new Vector2Int(1, 2);
    [Tooltip("Shift of the toy flow, in beats (0.5 = half a beat later).")]
    [SerializeField] float _offbeatShiftBeats = 0.5f;
    [Tooltip("No off-beat during the first seconds of play.")]
    [SerializeField] float _offbeatNotBefore = 20f;
    [Tooltip("No off-beat during the last seconds of play.")]
    [SerializeField] float _offbeatNotAfterEnd = 10f;
    [Tooltip("Seconds at least between two off-beats (never two in a row).")]
    [SerializeField] float _offbeatMinGap = 30f;

    [Header("Gift rush")]
    [SerializeField] bool _rush = true;
    [Tooltip("Rushes per game (min, max).")]
    [SerializeField] Vector2Int _rushCount = new Vector2Int(1, 3);
    [Tooltip("Length of a rush, seconds (min, max).")]
    [SerializeField] Vector2 _rushSeconds = new Vector2(5f, 8f);
    [Tooltip("Time between two boxes during a rush (x the normal time).")]
    [SerializeField] float _rushSpawnFactor = 0.4f;
    [Tooltip("No rush during the first seconds of play.")]
    [SerializeField] float _rushNotBefore = 15f;
    [Tooltip("No rush during the last seconds of play.")]
    [SerializeField] float _rushNotAfterEnd = 8f;
    [Tooltip("Seconds kept free of any rush around an off-beat (before and after).")]
    [SerializeField] float _rushOffbeatClearance = 5f;
    [Tooltip("Seconds at least between two rushes.")]
    [SerializeField] float _rushMinGap = 15f;
    [Tooltip("Seconds the \"Rush!\" title stays up.")]
    [SerializeField] float _rushTitleSeconds = 1.2f;

    bool _rhythmPlanned;
    readonly List<float> _offbeats = new List<float>();            // play time of each off-beat still to come
    readonly List<Vector2> _rushes = new List<Vector2>();           // (start, length) of each rush still to come
    float _rushEnd = -1f, _rushTitle;

    /// <summary>Time between two boxes during a rush (x); 1 otherwise.</summary>
    float RushFactor => _rushEnd > 0f ? Mathf.Clamp(_rushSpawnFactor, 0.1f, 1f) : 1f;
    bool RushActive => _rushEnd > 0f;

    void PlanRhythm()
    {
        _rhythmPlanned = true;
        float play = _playSeconds;
        if (_offbeat)
        {
            int n = Random.Range(Mathf.Max(0, _offbeatCount.x), Mathf.Max(_offbeatCount.x, _offbeatCount.y) + 1);
            for (int tries = 0; tries < 200 && _offbeats.Count < n; tries++)
            {
                float t = Random.Range(_offbeatNotBefore, play - _offbeatNotAfterEnd);
                if (t <= _offbeatNotBefore) break;
                if (_offbeats.Exists(o => Mathf.Abs(o - t) < _offbeatMinGap) || NearSwitch(t)) continue;
                _offbeats.Add(t);
            }
            _offbeats.Sort();
        }
        if (_rush)
        {
            int n = Random.Range(Mathf.Max(0, _rushCount.x), Mathf.Max(_rushCount.x, _rushCount.y) + 1);
            for (int tries = 0; tries < 400 && _rushes.Count < n; tries++)
            {
                float length = Random.Range(_rushSeconds.x, Mathf.Max(_rushSeconds.x, _rushSeconds.y));
                float start = Random.Range(_rushNotBefore, play - _rushNotAfterEnd - length);
                if (start < _rushNotBefore) break;
                float end = start + length;
                if (_offbeats.Exists(o => o > start - _rushOffbeatClearance && o < end + _rushOffbeatClearance)) continue;
                if (_rushes.Exists(r => start < r.x + r.y + _rushMinGap && r.x < end + _rushMinGap) || NearSwitch(start) || NearSwitch(end) || NearSwitch((start + end) * 0.5f)) continue;
                _rushes.Add(new Vector2(start, length));
            }
            _rushes.Sort((a, b) => a.x.CompareTo(b.x));
        }
        Debug.Log($"ElfRhythm: plan off-beats [{string.Join(", ", _offbeats.ConvertAll(o => o.ToString("0.0")))}] rushes [{string.Join(", ", _rushes.ConvertAll(r => $"{r.x:0.0}+{r.y:0.0}s"))}] (play time, s)");
    }

    /// <summary>The role switch stops the belt: no rhythm event planned around it.</summary>
    bool NearSwitch(float t)
    {
        if (_roleSwitch && Mathf.Abs(t - _switchTime) < 8f) return true;
        // Nor during a planned malfunction (the spawner already goes wild).
        if (_malfunctionTimes != null)
            foreach (float m in _malfunctionTimes) if (t > m - 3f && t < m + _malfunctionDuration + 3f) return true;
        return false;
    }

    /// <summary>Called every frame of the play (after "Go!"), before UpdateSpawn.</summary>
    void UpdateRhythm(float elapsed, ref string message, ref bool big)
    {
        if (!_rhythmPlanned) PlanRhythm();
        // The belt stops for the role switch; the malfunction already floods the belt: no rhythm event then.
        bool busy = _roleSwitching || MalfunctionActive;

        // Rush in progress: ends on time (or at once if an event starts).
        if (_rushEnd > 0f && (elapsed >= _rushEnd || busy))
        {
            Debug.Log($"ElfRhythm: rush end at play {elapsed:0.0}s{(busy ? " (event)" : "")}");
            _rushEnd = -1f;
        }
        if (_rushes.Count > 0 && elapsed >= _rushes[0].x)
        {
            Vector2 rush = _rushes[0];
            if (busy) { _rushes[0] = new Vector2(rush.x + 1f, rush.y); } // postponed until the event is over
            else
            {
                _rushes.RemoveAt(0);
                if (elapsed + rush.y < _playSeconds - _rushNotAfterEnd + rush.y && !_offbeats.Exists(o => o > elapsed - _rushOffbeatClearance && o < elapsed + rush.y + _rushOffbeatClearance))
                {
                    _rushEnd = elapsed + rush.y;
                    _rushTitle = _rushTitleSeconds;
                    _spawnTimer = Mathf.Min(_spawnTimer, 0.3f); // the first box of the rush right away
                    PlaySfx(_sounds.Go); // short signal
                    Debug.Log($"ElfRhythm: rush start at play {elapsed:0.0}s for {rush.y:0.0}s (box time x{RushFactor:0.00})");
                }
            }
        }
        if (_rushTitle > 0f) { _rushTitle -= Time.deltaTime; message = ElfLoc.Get("RUSH"); big = true; }

        // Off-beat: the next box comes half a beat later; the flow keeps the new phase.
        if (_offbeats.Count > 0 && elapsed >= _offbeats[0])
        {
            if (busy || RushActive) _offbeats[0] += 1f; // never during a rush or an event
            else
            {
                _offbeats.RemoveAt(0);
                float shift = _offbeatShiftBeats * GetEffectivePeriod();
                _spawnTimer += shift;
                Debug.Log($"ElfRhythm: off-beat at play {elapsed:0.0}s: toy flow shifted by {_offbeatShiftBeats:0.##} beat ({shift:0.00}s)");
            }
        }
    }
}
