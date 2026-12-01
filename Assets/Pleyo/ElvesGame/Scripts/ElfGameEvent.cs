using UnityEngine;

/// <summary>Event "machine malfunction": twice per game the toy spawner goes haywire for 10-15 s: it shakes and
/// wobbles, throws sparks, flashes red, the boxes come out about twice as fast and the belts go by jerks (faster, slower,
/// faster: every box follows; spacing kept catchable), back to normal at the end. "Machine malfunction!" is shown on
/// every screen when it starts.</summary>
public partial class ElfGame
{
    [Header("Event: spawner malfunction")]
    [SerializeField] bool _malfunctions = true;
    [Tooltip("Play time (seconds after \"Go!\") at which each malfunction starts.")]
    [SerializeField] float[] _malfunctionTimes = { 45f, 90f };
    [Tooltip("Full-strength duration (s).")]
    [SerializeField] float _malfunctionDuration = 15f;
    [Tooltip("Ramp up before / ramp down after (s).")]
    [SerializeField] float _malfunctionRamp = 1.5f;
    [SerializeField] float _malfunctionSpawnFactor = 0.45f;
    [Tooltip("Belt speed during a malfunction: jerky steps between these factors (x the normal speed).")]
    [SerializeField] Vector2 _malfunctionBeltSpeed = new Vector2(0.6f, 1.6f);
    [Tooltip("Seconds between two belt speed steps (min, max).")]
    [SerializeField] Vector2 _malfunctionBeltStep = new Vector2(1f, 2f);
    [Tooltip("Seconds to reach the new speed (short: a jolt).")]
    [SerializeField] float _malfunctionBeltJolt = 0.25f;
    [Tooltip("Smallest change between two steps (x the normal speed), so each step shows.")]
    [SerializeField] float _malfunctionBeltMinChange = 0.35f;
    [Tooltip("Smallest time between two boxes at the machines while the belt is jerky, in beats (playable).")]
    [SerializeField] float _malfunctionMinGapBeats = 0.9f;

    float _beltLevel = 1f, _beltTarget = 1f, _nextBeltStep;
    /// <summary>Belt speed factor (malfunction steps, 1 otherwise): every box follows it.</summary>
    float BeltSpeedMult => MalfunctionActive ? Mathf.Lerp(1f, _beltLevel, MalfunctionStrength) : 1f;

    /// <summary>Malfunction: a box spawned on a slow belt may meet its neighbour on a fast one; the spawn gap keeps at
    /// least _malfunctionMinGapBeats at the fastest step.</summary>
    float MalfunctionMinGap()
    {
        if (!MalfunctionActive) return 0f;
        float now = Mathf.Max(0.1f, BeltSpeedMult);
        return _malfunctionMinGapBeats * GetEffectivePeriod() * Mathf.Max(1f, _malfunctionBeltSpeed.y) / now;
    }

    void StepBelt(float elapsed)
    {
        if (Time.time < _nextBeltStep) { _beltLevel = Mathf.MoveTowards(_beltLevel, _beltTarget, Time.deltaTime * Mathf.Abs(_malfunctionBeltSpeed.y - _malfunctionBeltSpeed.x) / Mathf.Max(0.02f, _malfunctionBeltJolt)); return; }
        _nextBeltStep = Time.time + Random.Range(_malfunctionBeltStep.x, Mathf.Max(_malfunctionBeltStep.x, _malfunctionBeltStep.y));
        float lo = Mathf.Min(_malfunctionBeltSpeed.x, _malfunctionBeltSpeed.y), hi = Mathf.Max(_malfunctionBeltSpeed.x, _malfunctionBeltSpeed.y);
        float target = _beltTarget;
        for (int i = 0; i < 12 && Mathf.Abs(target - _beltTarget) < Mathf.Min(_malfunctionBeltMinChange, (hi - lo) * 0.5f); i++) target = Random.Range(lo, hi);
        // Alternates: after a fast step a slow one and back (speeds up, slows down, speeds up...).
        if (_beltTarget > 1f && target > 1f) target = Mathf.Lerp(lo, 1f, Random.value);
        else if (_beltTarget < 1f && target < 1f) target = Mathf.Lerp(1f, hi, Random.value);
        _beltTarget = target;
        Debug.Log($"ElfBelt: malfunction belt speed x{_beltTarget:0.00} at play {elapsed:0.0}s (strength {MalfunctionStrength:0.00})");
    }

    float[] _malfunctionStarts;
    float _malfunctionEnd = -1f, _malfunctionBegin, _nextSpark;
    Light _alarm;
    Transform _spawner;
    /// <summary>The malfunction title is up (the HUD shakes it).</summary>
    public bool AlarmText { get; private set; }

    bool MalfunctionActive => _malfunctionEnd > 0f;
    /// <summary>0 to 1: ramp up, full, ramp down (shake, tremor, faster boxes, music).</summary>
    public float MalfunctionStrength { get; private set; }

    /// <summary>Once per frame while playing (elapsed = play seconds). Sets a big message when it starts.</summary>
    void UpdateMalfunction(float elapsed, ref string message, ref bool big)
    {
        if (!_malfunctions || _spawner == null) return;
        if (_malfunctionStarts == null)
            _malfunctionStarts = (float[])_malfunctionTimes.Clone();
        for (int i = 0; i < _malfunctionStarts.Length; i++)
        {
            if (_malfunctionStarts[i] < 0f || elapsed < _malfunctionStarts[i] || DarkSantaBusy) continue; // waits for Dark Santa to leave
            _malfunctionStarts[i] = -1f;
            _malfunctionBegin = elapsed;
            _malfunctionEnd = elapsed + _malfunctionDuration + 2f * _malfunctionRamp;
            _spawnTimer = Mathf.Min(_spawnTimer, 0.3f);
            if (_alarm == null)
            {
                _alarm = new GameObject("MalfunctionAlarm").AddComponent<Light>();
                _alarm.transform.SetParent(_spawner, false);
                _alarm.transform.position = ElfArt.GetBounds(_spawner.gameObject).center + Vector3.up * 2f;
                _alarm.type = LightType.Point;
                _alarm.color = new Color(1f, 0.25f, 0.1f);
                _alarm.range = 9f;
                _alarm.shadows = LightShadows.None;
            }
            _alarm.enabled = true;
            StartTremor();
            PlaySfx(_sounds.MalfunctionAlarm);
            SetSfxLoop(_sounds.MalfunctionLoop, true);
        }
        if (!MalfunctionActive) return;
        float left = _malfunctionEnd - elapsed;
        // Strength: ramps up, full for the duration, ramps down.
        float ramp = Mathf.Max(0.01f, _malfunctionRamp);
        MalfunctionStrength = Mathf.Clamp01(Mathf.Min((elapsed - _malfunctionBegin) / ramp, left / ramp));
        AlarmText = elapsed - _malfunctionBegin < 2.6f;
        if (AlarmText) { message = ElfLoc.Get("MALFUNCTION"); big = true; }
        StepBelt(elapsed);
        Tremor(MalfunctionStrength);
        _spawnerPop?.SetShake(MalfunctionStrength);
        _alarm.intensity = (Mathf.PingPong(Time.time * 16f, 1f) > 0.5f ? 14f : 2f) * MalfunctionStrength; // flashing
        if (Time.time >= _nextSpark)
        {
            _nextSpark = Time.time + Random.Range(0.12f, 0.25f);
            Bounds b = ElfArt.GetBounds(_spawner.gameObject);
            Vector3 p = new Vector3(Random.Range(b.min.x, b.max.x), b.max.y - Random.Range(0f, b.size.y * 0.4f), Random.Range(b.min.z, b.max.z));
            ElfArt.Sparkle(p, new Color(1f, 0.55f, 0.1f));
            PlaySfx(_sounds.Spark);
        }
        if (left <= 0f)
        {
            _malfunctionEnd = -1f;
            MalfunctionStrength = 0f;
            _beltLevel = _beltTarget = 1f;
            Debug.Log($"ElfBelt: malfunction over at play {elapsed:0.0}s, belt speed back to x1");
            _spawnerPop?.SetShake(0f);
            _alarm.enabled = false;
            StopTremor();
            SetSfxLoop(null, false);
        }
    }

    // Malfunction effects: belt tiles swaying sideways (each out of phase), toys bouncing on them, red alarm lights,
    // screen shake (EventShake, used by the camera loop).
    readonly System.Collections.Generic.List<Light> _flicker = new System.Collections.Generic.List<Light>();
    readonly System.Collections.Generic.List<float> _flickerBase = new System.Collections.Generic.List<float>();
    readonly System.Collections.Generic.List<Color> _flickerColor = new System.Collections.Generic.List<Color>();
    readonly System.Collections.Generic.List<Transform> _tiles = new System.Collections.Generic.List<Transform>();
    readonly System.Collections.Generic.List<Vector3> _tileRest = new System.Collections.Generic.List<Vector3>(), _tileAxis = new System.Collections.Generic.List<Vector3>();
    readonly System.Collections.Generic.List<Quaternion> _tileRestRotation = new System.Collections.Generic.List<Quaternion>();
    static readonly Color AlarmRed = new Color(1f, 0.08f, 0.05f);

    /// <summary>0 to 1 while the spawner malfunctions: screen shake.</summary>
    public float EventShake { get; private set; }

    void StartTremor()
    {
        _tiles.Clear();
        _tileRest.Clear();
        _tileAxis.Clear();
        _tileRestRotation.Clear();
        if (_workshop != null && _workshop.Belt != null)
            foreach (Transform tile in _workshop.Belt)
            {
                if (!tile.gameObject.activeSelf) continue;
                // Sideways = along the belt as seen by the camera (the path direction at the tile).
                int index = tile.GetSiblingIndex();
                float s = ElfPath.Current != ElfPath.Layout.Straight && _workshop.TileS != null && index < _workshop.TileS.Length ? _workshop.TileS[index] + 1f : tile.position.x;
                _tiles.Add(tile);
                _tileRest.Add(tile.localPosition);
                _tileRestRotation.Add(tile.localRotation);
                _tileAxis.Add(_workshop.Belt.InverseTransformDirection(ElfPath.Tangent(s)));
            }
        _flicker.Clear();
        _flickerBase.Clear();
        _flickerColor.Clear();
        foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (!light.enabled || light == _alarm || light.type == LightType.Directional || light.name == "Glow" || light.name == "Flash" || light.name == "PlayerLight") continue;
            _flicker.Add(light);
            _flickerBase.Add(light.intensity);
            _flickerColor.Add(light.color);
        }
    }

    void Tremor(float amount, float motion = 1f)
    {
        float t = Time.time;
        EventShake = amount * motion;
        ElfToy.Jolt = amount * motion;
        for (int i = 0; i < _tiles.Count; i++)
        {
            if (_tiles[i] == null) continue;
            // Sways sideways and rocks from side to side (one end up, the other down), each tile out of phase: a wave.
            float wave = Mathf.Sin(t * 7f + i * 0.9f);
            _tiles[i].localPosition = _tileRest[i] + _tileAxis[i] * (wave * 0.2f * amount * motion);
            Vector3 rockAxis = Vector3.Cross(Vector3.up, _tileAxis[i]).normalized;
            _tiles[i].localRotation = Quaternion.AngleAxis(Mathf.Sin(t * 5.5f + i * 0.7f) * 7f * amount * motion, rockAxis) * _tileRestRotation[i];
        }
        for (int i = 0; i < _flicker.Count; i++)
        {
            if (_flicker[i] == null) continue;
            // Alarm: the lights turn red in waves and flicker, with short black-outs now and then.
            float red = Mathf.Clamp01(Mathf.Sin(t * 6f + i * 0.8f) * 2f + 0.5f) * amount;
            float n = Mathf.PerlinNoise(t * 9f, i * 7.3f);
            float k = n < 0.2f ? 0.1f : Mathf.Lerp(0.55f, 1.25f, n);
            _flicker[i].color = Color.Lerp(_flickerColor[i], AlarmRed, red);
            _flicker[i].intensity = _flickerBase[i] * Mathf.Lerp(1f, k, amount);
        }
    }

    void StopTremor()
    {
        AlarmText = false;
        EventShake = 0f;
        ElfToy.Jolt = 0f;
        for (int i = 0; i < _tiles.Count; i++) if (_tiles[i] != null) { _tiles[i].localPosition = _tileRest[i]; _tiles[i].localRotation = _tileRestRotation[i]; }
        for (int i = 0; i < _flicker.Count; i++)
            if (_flicker[i] != null) { _flicker[i].intensity = _flickerBase[i]; _flicker[i].color = _flickerColor[i]; }
        _tiles.Clear();
        _flicker.Clear();
        _flickerBase.Clear();
        _flickerColor.Clear();
    }
}
