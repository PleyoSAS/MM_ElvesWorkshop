using System.Collections.Generic;
using System.Text;
using PleyoDLL.Interface;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Elves' Workshop orchestrator. One continuous 3D workshop (decor in GameScene: "---- Workshop ----", ElfWorkshop): a
/// conveyor belt crossing all the screens (one camera per screen, side by side). Raw blocks come out of the spawner
/// machine on screen 1, go through Carve / Paint / Wrap stations, and the claw loader puts them in the sleigh; toys
/// nobody loads fall into the bin at the end of the line.
///
/// Stations from the Player Template (config "TrampolineInfos": active trampolines, screen, color, letter):
/// - 4 screens: one step per screen, its players jump together.
/// - 3 screens: steps 1..3, the claw loads the sleigh on its own on the last screen.
/// - 2 screens: one station per player (screen 1: carve / paint, screen 2: wrap / load).
/// - 1 screen: 1-2 players = machines "1+2" and "3+4"; 3 players = one step each + the claw loads on its own.
/// A station without an active player is run by a bot (its elves stay grey with "Jump to play").
/// Difficulty: toy spacing in beats of the trampoline BPM (config), slowed when the players bounce slower (longer beats).
/// Displays: real displays in a build with enough monitors, else tiled on the main display (Editor).
/// </summary>
public partial class ElfGame : MonoBehaviour
{
    #region Variables
    public static ElfGame Instance { get; private set; }

    [SerializeField] ElfAssets _assets;
    [SerializeField] float _splashSeconds = 3.5f;
    [SerializeField] float _tutorialSeconds = 10f;
    [SerializeField] float _countdownSeconds = 3f;
    [SerializeField] float _playSeconds = 120f;
    [Tooltip("Pace: beats between two toys at the start (x) and at the end (y) of the game (they get closer and closer).")]
    [SerializeField] Vector2 _paceBeats = new Vector2(3.2f, 1.8f);
    [Tooltip("Pace: belt speed at the end of the game (x its speed at the start), reached little by little.")]
    [SerializeField] float _paceSpeedEnd = 1.2f;
    float _pace = 1f;
    [SerializeField] float _beltSpeed = 2.4f;
    [Tooltip("Size of the bin at the end of the belt (x the scene / prefab size).")]
    [SerializeField] float _binScale = 1.45f;
    [Header("Toys (size at each stage)")]
    [Tooltip("Raw wooden box height, in metres. The other stages are matched to its size, then scaled below.")]
    [SerializeField] float _boxSize = 0.88f;
    [SerializeField] float _carvedScale = 1f;
    [SerializeField] float _paintedScale = 1f;
    [SerializeField] float _giftScale = 1f;
    [SerializeField] bool _forceTiledDisplays;
    [Tooltip("Editor: screen k renders to Display k + 1 (open one Game view per display) instead of tiles in one Game view.")]
    [SerializeField] bool _editorDisplayPerScreen = true;
    [Tooltip("1-screen map camera position, from the middle of the line at floor level: x along the belt, y up, z backward (negative = toward the room).")]
    [SerializeField] Vector3 _straightCameraPosition = new Vector3(0.12f, 11.22f, -21.6f);
    [Tooltip("1-screen map camera rotation, degrees: x = pitch down, y = turn left / right, z = tilt.")]
    [SerializeField] Vector3 _straightCameraRotation = new Vector3(15f, 0f, 0f);
    [Tooltip("1-screen map: x where the belt ends (the bin just after). 0 = to the right edge of the camera view.")]
    [SerializeField] float _straightLineEnd;
    [Tooltip("1-screen map: most sleighs in the row (the oldest full one leaves), so the row stops before the wall.")]
    [SerializeField] int _maxSleighs = 4;
    [Tooltip("Ring map camera: height, z (from the belt, negative = outside the ring), pitch.")]
    [SerializeField] Vector3 _ringCamera = new Vector3(7.4f, -19.62f, 7f);
    [SerializeField] bool _logJumps;

    const float SCREEN_WIDTH = 20f;

    // World width shown by each screen: 20 m, 25 m for 1 screen with 3 players (4 stations; no screen continuity to keep).
    float _screenWidth = SCREEN_WIDTH;
    const float WINDOW_SECONDS_MIN = 0.45f;
    const int MAX_BIN_TOYS = 40;
    const float ELF_SPACING = 2.6f;

    public float WindowX { get; private set; }
    public int Gifts { get; private set; }
    public int UnfinishedLoaded { get; private set; }

    PleyoDLL_ConfigurationFileExtended _config;
    int _inputMethod;
    bool _touchMode;
    float _configBpm = 80f;
    float _airSeconds = 0.4f;

    readonly List<KeyValuePair<int, List<int>>> _screens = new List<KeyValuePair<int, List<int>>>();
    readonly List<ElfStation> _stations = new List<ElfStation>(); // machines, in line order
    readonly List<ElfTeam> _teams = new List<ElfTeam>();
    readonly List<ElfToy> _toys = new List<ElfToy>();
    readonly List<ElfToy> _binned = new List<ElfToy>();
    readonly List<Camera> _cameras = new List<Camera>();
    readonly List<Pose> _cameraPoses = new List<Pose>(); // game pose of each camera (the splash moves in to it)
    readonly List<float> _viewS = new List<float>(); // path distance each camera aims at
    float[] _camShake = new float[0]; // light shake per screen when one of its players lands
    readonly List<ElfHud> _huds = new List<ElfHud>();
    readonly Dictionary<int, KeyValuePair<ElfStation, int>> _byTrampoline = new Dictionary<int, KeyValuePair<ElfStation, int>>();
    readonly Dictionary<int, float> _lastLand = new Dictionary<int, float>();
    readonly Dictionary<int, float> _lastJump = new Dictionary<int, float>();
    readonly Dictionary<int, float> _periodEma = new Dictionary<int, float>();
    readonly List<KeyValuePair<float, int>> _scheduledLands = new List<KeyValuePair<float, int>>();

    Transform _world, _sceneMachines;
    ElfWorkshop _workshop;
    Material _beltMaterial;
    readonly List<TMPro.TextMeshPro> _sleighLabels = new List<TMPro.TextMeshPro>(); // one counter per claw
    float _sleighPunch;
    Transform _boardsRoot, _bin;
    bool _tutorialDone;
    ElfSquash _spawnerPop; // the toy spawner pops (stretch, squash) at each box
    readonly ElfOccluders _occluders = new ElfOccluders();
    readonly List<Renderer> _decor = new List<Renderer>();
    float _beltY = 1.2f, _spawnX = 1.5f, _beltFrontZ = -1f;
    readonly ElfBoards _boards = new ElfBoards();
    float _endX, _playTimer, _spawnTimer;
    const float OPEN_IRIS_SECONDS = 1.3f;
    int _spawned;
    bool _ownGameOver, _quitRequested, _celebrated;
    readonly StringBuilder _sb = new StringBuilder();

    static readonly KeyCode[] DEBUG_KEYS =
    {
        KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6,
        KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.Alpha0, KeyCode.Minus, KeyCode.Equals
    };
    #endregion

    #region Unity Methods
    void Awake()
    {
        Instance = this;
        Billboards.Clear();
        ElfArt.Assets = _assets;
        ElfToy.BoxSize = _boxSize; ElfToy.CarvedScale = _carvedScale; ElfToy.PaintedScale = _paintedScale; ElfToy.GiftScale = _giftScale;
        _config = PleyoDLL_ConfigurationFileExtended.LoadConfigurationData();
        if (_config != null)
        {
            _inputMethod = _config.InputMethod;
            _configBpm = _config.TrampolineAverageBPM > 1f ? _config.TrampolineAverageBPM : 80f;
            float airShare = _config.PercentageOfTheTimeSpentInTheAir > 0.1f ? _config.PercentageOfTheTimeSpentInTheAir : 0.58f;
            _airSeconds = airShare * 60f / _configBpm;
        }
        _touchMode = _inputMethod == 7 || _inputMethod == 8;
    }

    void Start()
    {
        InitTest();
        EnsureEventSystem();
        ReadScreens();
        if (_screens.Count == 1 && _screens[0].Value.Count >= 3) _screenWidth = SCREEN_WIDTH + 5f;
        SetupWorkshop();
        BuildStations();
        // Sleigh row of the claw in front of the belt: one sleigh per score board, the boards hang on them.
        ElfStation loader = _stations.Find(st => st.IsLoader);
        // 1 screen: one sleigh at start, the next one when it is full (at most _maxSleighs in the row), a count board on
        // each; several screens: one sleigh per claw (hidden when the gifts go to the socle).
        foreach (ElfStation claw in _stations)
        {
            if (!claw.IsLoader) continue;
            claw.SleighBoards = _screens.Count == 1;
            claw.MaxSleighs = _screens.Count == 1 ? Mathf.Max(1, _maxSleighs) : 1;
            claw.BuildSleighRow(1);
        }
        SetupGiftPile();
        _boardsRoot = new GameObject("Boards").transform;
        _boardsRoot.SetParent(_world, false);
        _boards.Build(_boardsRoot, _teams.Count, null, _stations, GetPlayerColor, GetPlayerLetter, _beltY - 0.05f, _beltFrontZ - 0.03f);
        BuildViews();
        SetupCloseCross(); // debug mode: small close cross top right (ElfGameClose.cs)
        ApplyLighting();
        if (SantaIntroSeconds > 0f) SetBackgroundSantas(false); // the decor Santa only shows up once the intro Santa has left
        // The template counts the game time from MyGameManager.Start, possibly before this setup: give it the real total
        // (with Santa's intro).
        if (PleyoGameManagerTemplate.Instance != null) PleyoGameManagerTemplate.Instance.GameDuration = GetTotalGameDuration();
        StartMusic();
        if (_ceremonyDecor != null) _ceremonyDecor.SetActive(false);
        if (_ceremonyCamera != null) _ceremonyCamera.enabled = false;
        if (!_facingHooked) { _facingHooked = true; UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += FaceLabels; } // texts facing each camera
        ElfInput.OnPlayerJump += OnPlayerJump;
        ElfInput.OnPlayerLand += OnPlayerLand;
        Debug.Log($"ElfGame: {_screens.Count} screen(s), {_stations.Count} station(s), input {_inputMethod}, BPM {_configBpm}");
    }

    void OnDestroy()
    {
        AudioListener.volume = 1f; // faded out at the very end (global: back for the next game / the editor)
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= ShowOwnSanta;
        ElfInput.OnPlayerJump -= OnPlayerJump;
        ElfInput.OnPlayerLand -= OnPlayerLand;
        _occluders.Dispose();
        if (_facingHooked) UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= FaceLabels;
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        float time = Time.time;
        UpdateDebugInputs(time);
        UpdateTest(time);
        // Invisible close cross: a mouse click in the top right corner (100 x 100 px) of the window quits.
        if (Input.GetMouseButtonDown(0) && Input.mousePosition.x > Screen.width - 100f && Input.mousePosition.y > Screen.height - 100f) QuitGame();

        EGameState state = GetGameState();
        bool gameOver = state == EGameState.GAME_OVER || _ownGameOver;
        bool playing = false, big = false, tutorial = false;
        string message = null, timer = "";
        float tutRemain = 1f, tutAlpha = 0f; // tutorial card: time gauge (1 to 0), opacity
        float introSeconds = _splashSeconds + _tutorialSeconds + SantaIntroSeconds + _countdownSeconds, splash = -1f;

        if (gameOver)
        {
            UpdateEnding(dt, out message, out big); // time's up, fade to white, podium, iris (ElfGameEnd.cs)
        }
        else if (state == EGameState.GAME_LOADING)
        {
            // Black while the scene loads; then, if the template waits for a first jump (launched from the Pleyo hub), the
            // opening plays meanwhile (circle opening on the logo), then the tutorial card stays up until the game starts.
            _loadingTime += dt;
            if (_loadingTime > 3f) _waitShown = true; // (a normal load takes about 2 s: the opening plays once it is over)
            if (_waitShown)
            {
                _waitTimer += dt;
                splash = _waitTimer < _splashSeconds ? _waitTimer / _splashSeconds : -1f;
                if (splash >= 0f && !_splashSound) { _splashSound = true; PlaySfx(_sounds.Splash); }
                tutorial = splash < 0f;
                tutRemain = 1f;
                tutAlpha = Mathf.Clamp01((_waitTimer - _splashSeconds) / 0.45f);
            }
        }
        else
        {
            if (!_startChecked)
            {
                _startChecked = true;
                // Started by a player's first jump (the tutorial card was up during the wait): the countdown starts at
                // once (Pleyo rule: one ready player starts the game, the others join during the countdown). The splash,
                // the tutorial time and Santa's intro are skipped; the template's game time is shortened as much.
                if (_lastJump.Count > 0)
                {
                    float skip = _splashSeconds + _tutorialSeconds + SantaIntroSeconds;
                    _playTimer = skip;
                    _waitShown = true; // no logo / iris opening again
                    if (SantaIntroSeconds > 0f) SetBackgroundSantas(true);
                    if (PleyoGameManagerTemplate.Instance != null) PleyoGameManagerTemplate.Instance.GameDuration = GetTotalGameDuration() - skip;
                    Debug.Log($"ElfStart: game started by a jump, countdown now (real {Time.realtimeSinceStartup:0.000}s, {Time.realtimeSinceStartup - _firstJumpReal:0.000}s after the first jump; skipped {skip:0.0}s of intro)");
                }
                else Debug.Log($"ElfStart: game started without a jump (real {Time.realtimeSinceStartup:0.000}s): splash + tutorial");
            }
            _playTimer += dt;
            // Splash: the logo over the scene, each camera gliding down from above (never backward: walls) to its view.
            splash = _playTimer < _splashSeconds ? _playTimer / _splashSeconds : -1f;
            if (_waitShown) splash = -1f; // the logo was already shown during the wait: the tutorial card stays up instead
            if (splash >= 0f && !_splashSound) { _splashSound = true; PlaySfx(_sounds.Splash); }
            UpdateCameraFocus(dt);
            for (int i = 0; i < _cameras.Count && i < _cameraPoses.Count; i++)
            {
                // Recomputed every frame: Straight / Ring Camera can be tuned in Play mode (not saved).
                if (i < _viewS.Count) _cameraPoses[i] = GamePose(_viewS[i] + IntroCamOffset(i) * IntroCamBlend); // intro: from a free quarter of the ring
                Pose game = IntroCamOffset(i) != 0f && _introFocus.HasValue ? _cameraPoses[i] : FocusPose(_cameraPoses[i]); // 2-4 screens: turns / dives toward Santa or an event for a while
                // Screen shake: strong during a malfunction, light when a player of this screen lands.
                if (i < _camShake.Length) _camShake[i] = Mathf.MoveTowards(_camShake[i], 0f, dt * 4f);
                float shake = EventShake * 0.14f + (i < _camShake.Length ? _camShake[i] : 0f) * 0.05f;
                Vector3 jitter = shake > 0f ? new Vector3(Mathf.PerlinNoise(time * 23f, i) - 0.5f, Mathf.PerlinNoise(i, time * 23f) - 0.5f, 0f) * 2f * shake : Vector3.zero;
                _cameras[i].transform.SetPositionAndRotation(game.position + game.rotation * jitter, game.rotation * Quaternion.Euler(0f, 0f, jitter.x * 6f));
            }
            // Tutorial: one card (rules, unfinished gift, time gauge, jump check of the screen's players). A player
            // who does not jump during it stays inactive until his first jump.
            if (splash >= 0f) { }
            else if (_playTimer < _splashSeconds + _tutorialSeconds) tutorial = true;
            if (tutorial)
            {
                float tT = _playTimer - _splashSeconds;
                tutRemain = Mathf.Min(1f, 1f - tT / _tutorialSeconds);
                tutAlpha = Mathf.Clamp01(Mathf.Min(_waitShown ? 1f : tT, _tutorialSeconds - tT) / 0.45f); // (no fade in when already up)
            }
            else if (!_tutorialDone)
            {
                _tutorialDone = true;
                for (int i = 0; i < _stations.Count; i++) _stations[i].ResetSeen(time);
            }
            if (tutorial || splash >= 0f) { }
            else if (_playTimer < _splashSeconds + _tutorialSeconds + SantaIntroSeconds) StartSantaIntro(); // 2-4 screens: Santa's word
            else if (_playTimer < introSeconds)
            {
                if (!_countdownLogged) { _countdownLogged = true; Debug.Log($"ElfStart: countdown starts (real {Time.realtimeSinceStartup:0.000}s{(_firstJumpReal >= 0f ? $", {Time.realtimeSinceStartup - _firstJumpReal:0.000}s after the first jump" : "")})"); }
                message = Mathf.CeilToInt(introSeconds - _playTimer).ToString();
                CountdownTick(Mathf.CeilToInt(introSeconds - _playTimer));
                // The line already runs: ghost toys, transformed on their own, playable at "Go!".
                if (!_prefilled) Prefill();
                _lineFrozen = false;
                UpdateSpawn(dt, 0f);
                big = true;
            }
            else
            {
                playing = true;
                if (!_lineLive) { GoLive(); PlaySfx(_sounds.Go); }
                float elapsed = _playTimer - introSeconds;
                float remaining = Mathf.Max(0f, _playSeconds - elapsed);
                if (elapsed < 1.2f) { message = ElfLoc.Get("GO"); big = true; }
                else if (remaining > 0f && remaining <= 3f) { message = Mathf.CeilToInt(remaining).ToString(); big = true; CountdownTick(Mathf.CeilToInt(remaining)); } // last 3 s
                timer = $"{(int)remaining / 60}:{(int)remaining % 60:00}";
                UpdateSneak(elapsed);
                UpdateDarkSanta(elapsed);
                if (_darkSantaTitle > 0f) { _darkSantaTitle -= dt; message = ElfLoc.Get("DARK_SANTA"); big = true; }
                UpdateSantaEvent(elapsed);
                UpdateRoleSwitch(elapsed);
                if (_switchTitle > 0f) { _switchTitle -= dt; message = ElfLoc.Get("SWITCH"); big = true; }
                if (_santaTitle > 0f) { _santaTitle -= dt; message = ElfLoc.Get("SANTA"); big = true; }
                UpdateMalfunction(elapsed, ref message, ref big);
                _pace = Mathf.Lerp(1f, _paceSpeedEnd, Mathf.Clamp01(elapsed / Mathf.Max(1f, _playSeconds))) * BeltSpeedMult; // the belt speeds up over the game; jerky during a malfunction
                UpdateRhythm(elapsed, ref message, ref big); // off-beats and gift rushes (ElfGameRhythm.cs)
                UpdateSpawn(dt * _flow, elapsed);
                if (remaining <= 0f && PleyoGameManagerTemplate.Instance == null) _ownGameOver = true;
            }
        }

        WindowX = Mathf.Max(WINDOW_SECONDS_MIN, 0.6f * GetEffectivePeriod()) * _beltSpeed * _pace;
        // Ghost toys made while loading (no hitch before the countdown), still until the countdown.
        if (!_prefilled && _stations.Count > 0) Prefill();
        UpdateToys(dt);
        TickFlights(dt);
        _spawnerPop?.Tick(dt);
        UpdatePlayerLights();
        // Over the top HUD only: under an event title / message, and while the villain sneaks in (the top HUD fades out then).
        bool titleUp = false;
        foreach (ElfHud hud in _huds) if (hud != null && hud.MessageShown) titleUp = true;
        // Also not while a glass tube is there: drawn again after it, an elf behind the tube would show over its glass.
        KeepElvesOnTop(playing && !titleUp && !_sneakOnStage && _tubes.Count == 0);
        _topAlpha = Mathf.MoveTowards(_topAlpha, _sneakOnStage ? 0f : 1f, Time.deltaTime / 0.4f);
        foreach (ElfHud hud in _huds) if (hud != null) hud.SetTopAlpha(_topAlpha);
        TickMusic(dt, _endTime >= END_PAUSE);
        ElfToy.TickGlows(dt);
        if (_beltMaterial != null && _workshop != null)
            _beltMaterial.mainTextureOffset += _workshop.BeltScroll * (_lineFrozen ? 0f : _beltSpeed * _pace * _flow * dt);
        for (int i = 0; i < _stations.Count; i++)
            _stations[i].Tick(dt, time, playing, _toys);
        UpdateCrowns();
        // Sleigh counters pop at each loaded gift.
        _sleighPunch = Mathf.MoveTowards(_sleighPunch, 0f, dt * 2.5f);
        float pop = 1f + Mathf.Sin(_sleighPunch * Mathf.PI) * 0.6f * _sleighPunch;
        foreach (TMPro.TextMeshPro label in _sleighLabels) label.transform.localScale = Vector3.one * pop;

        UpdateScores();
        UpdateTutorialCues(tutorial, tutAlpha); // halos on the buttons
        for (int i = 0; i < _huds.Count; i++)
        {
            _huds[i].SetTimer(timer);
            _huds[i].SetMessage(message, big);
            List<int> players = _screens[Mathf.Min(i, _screens.Count - 1)].Value;
            bool[] jumped = new bool[players.Count];
            for (int p = 0; p < players.Count; p++)
                jumped[p] = _byTrampoline.TryGetValue(players[p], out KeyValuePair<ElfStation, int> slot) && slot.Key.IsMemberActive(slot.Value);
            // Tutorial card fades in and out.
            _huds[i].SetTutorial(tutorial, tutRemain, jumped, tutAlpha);
            _huds[i].SetSplash(splash);
            // Opening: the circle opens on the logo (splash).
            // Black (closed circle) while the game loads, then the circle opens on the logo (splash).
            if (!gameOver) _huds[i].SetIris(state == EGameState.GAME_LOADING ? (_waitShown ? Mathf.Clamp01(_waitTimer / OPEN_IRIS_SECONDS) : 0f) : splash >= 0f ? Mathf.Clamp01(_playTimer / OPEN_IRIS_SECONDS) : 1f); // (opened during the wait for a jump)
            _huds[i].SetBigShake(AlarmText || DarkSantaTitle || _santaTitle > 0f ? 1f : 0f); // event titles shake
            _huds[i].ShowStats(playing); // gifts card during the play (the end board takes over)
        }
    }
    #endregion

    #region Public Methods
    public float GetTotalGameDuration() { return _splashSeconds + _tutorialSeconds + SantaIntroSeconds + _countdownSeconds + _playSeconds; }

    /// <summary>Called by the claw when it drops a toy in the sleigh.</summary>
    public void LoadToy(ElfToy toy, ElfStation claw = null, Transform sleigh = null)
    {
        // Dark Santa's box loaded in a sleigh: no point, the vacuum comes for that sleigh (ElfGameDarkSanta.cs).
        if (toy.IsHazard) { OnHazardLoaded(toy, claw, sleigh); return; }
        bool finished = toy.Finished;
        if (finished) Gifts += toy.IsGolden ? 2 : 1; // Santa's golden gift counts twice
        else UnfinishedLoaded++;
        PlaySfx(finished ? _sounds.GiftDelivered : _sounds.UnfinishedLoaded);
        foreach (TMPro.TextMeshPro label in _sleighLabels) label.text = Gifts.ToString();
        _sleighPunch = 1f;
    }

    public Color GetPlayerColor(int trampolineId)
    {
        if (MMDefaultPlayersColor.Instance != null)
            return MMDefaultPlayersColor.Instance.GetPlayerColorFromTrampolineId(trampolineId);
        return Color.HSVToRGB(trampolineId / 8f % 1f, 0.8f, 1f);
    }

    public string GetPlayerLetter(int trampolineId) { return PleyoMMSensors.GetLetterFromTrampolineId(trampolineId); }

    public void QuitGame()
    {
        if (_quitRequested) return;
        _quitRequested = true;
        Debug.Log("ElfGame: QuitGame");
        if (PleyoGameManagerTemplate.Instance != null) PleyoGameManagerTemplate.Instance.ApplicationQuit();
        else Application.Quit();
    }

    /// <summary>Called by MyGameManager at game over: each player's score = toys processed by his machine; ranking =
    /// his team's rank.</summary>
    public void ApplyScoresToTemplate(MMGameManager manager)
    {
        foreach (ElfTeam team in _teams)
        {
            int rank = 1;
            foreach (ElfTeam other in _teams)
                if (other.HasPlayers && other.Processed > team.Processed) rank++;
            foreach (ElfStation station in team.Machines)
                for (int m = 0; m < station.Members.Count; m++)
                {
                    int playerId = PleyoMMSensors.TrampolineId_to_PlayerId(station.Members[m]);
                    manager.SetPlayerScore(playerId, station.MemberScore[m]);
                    Debug.Log($"ElfScore: player {GetPlayerLetter(station.Members[m])} score {station.MemberScore[m]} rank {rank} present {_lastJump.ContainsKey(station.Members[m])} crown {station.Avatars[m].CrownOn} station {station.Name}");
                    manager.SetPlayerRanking(playerId, rank);
                }
        }
    }
    #endregion

    #region Input
    float _loadingTime, _waitTimer;
    bool _waitShown; // the wait for a first jump was shown (scene visible): no closed circle at the opening
    bool _startChecked, _countdownLogged; // first frame of the game state "playing" handled / countdown start logged
    float _firstJumpReal = -1f;

    void OnPlayerJump(int trampolineId)
    {
        if (_endTime > 0f || _switchMoving) return; // end of the game (the elves celebrate) / elves moving to their new stations: no jumps
        if (!_byTrampoline.TryGetValue(trampolineId, out KeyValuePair<ElfStation, int> slot)) return;
        EGameState state = GetGameState();
        // Keyboard / touch don't go through the template's "jump to join": mark the player ready ourselves.
        if (state == EGameState.GAME_LOADING && MMGameManager.Instance != null && (_touchMode || _inputMethod <= 1 || Application.isEditor))
            MMGameManager.Instance.PlayerReady(PleyoMMSensors.TrampolineId_to_PlayerId(trampolineId));
        if (_lastJump.Count == 0)
        {
            _firstJumpReal = Time.realtimeSinceStartup;
            Debug.Log($"ElfStart: first jump {GetPlayerLetter(trampolineId)} (real {_firstJumpReal:0.000}s, state {state})");
        }
        _lastJump[trampolineId] = Time.time;
        // Tutorial feedback: the player's tile bounces.
        for (int s = 0; s < _screens.Count && s < _huds.Count; s++)
        {
            int tile = _screens[s].Value.IndexOf(trampolineId);
            if (tile >= 0) _huds[s].PulseTile(tile);
        }
        bool joining = !slot.Key.IsMemberActive(slot.Value);
        slot.Key.OnJump(slot.Value, Time.time, _airSeconds);
        PlaySfx(joining ? _sounds.Join : _sounds.Jump);
    }

    void OnPlayerLand(int trampolineId, float jumpStrength01)
    {
        if (_endTime > 0f) return;
        if (!_byTrampoline.TryGetValue(trampolineId, out KeyValuePair<ElfStation, int> slot)) return;
        for (int s = 0; s < _screens.Count && s < _camShake.Length; s++)
            if (_screens[s].Value.Contains(trampolineId)) _camShake[s] = 1f;
        float time = Time.time;
        // Measured jump period of this player (slower bounces = longer period = slower line).
        float configPeriod = 60f / _configBpm;
        if (_lastLand.TryGetValue(trampolineId, out float last))
        {
            float interval = time - last;
            if (interval > 0.3f && interval < configPeriod * 2.5f)
                _periodEma[trampolineId] = _periodEma.TryGetValue(trampolineId, out float ema) ? Mathf.Lerp(ema, interval, 0.3f) : interval;
        }
        if (_logJumps && _lastJump.TryGetValue(trampolineId, out float jumpTime))
            Debug.Log($"ElfGame: land {GetPlayerLetter(trampolineId)} air {time - jumpTime:0.00}s strength {jumpStrength01:0.00}");
        _lastLand[trampolineId] = time;
        slot.Key.OnLand(slot.Value, time, _toys);
        PlaySfx(_sounds.Land);
    }

    /// <summary>Development keys 1..9, 0, -, = : trampolines A..L jump (landing after the config air time); Space: all.
    /// Touch (input 7 / 8): the touched elf jumps.</summary>
    void UpdateDebugInputs(float time)
    {
        for (int i = _scheduledLands.Count - 1; i >= 0; i--)
        {
            if (time < _scheduledLands[i].Key) continue;
            int id = _scheduledLands[i].Value;
            _scheduledLands.RemoveAt(i);
            ElfInput.TriggerLand(id, 0.5f);
        }
        if (Input.anyKeyDown)
        {
            for (int i = 0; i < DEBUG_KEYS.Length; i++)
                if (Input.GetKeyDown(DEBUG_KEYS[i])) SimulateJump(i, time);
            if (Input.GetKeyDown(KeyCode.Space))
                foreach (int id in _byTrampoline.Keys) SimulateJump(id, time);
        }
        if (_touchMode)
        {
            for (int t = 0; t < Input.touchCount; t++)
                if (Input.GetTouch(t).phase == TouchPhase.Began) OnTouch(Input.GetTouch(t).position, time);
            if (Input.touchCount == 0 && Input.GetMouseButtonDown(0)) OnTouch(Input.mousePosition, time);
        }
    }

    void SimulateJump(int trampolineId, float time)
    {
        if (!_byTrampoline.ContainsKey(trampolineId)) return;
        ElfInput.TriggerJump(trampolineId);
        _scheduledLands.Add(new KeyValuePair<float, int>(time + _airSeconds, trampolineId));
    }

    void OnTouch(Vector2 screenPosition, float time)
    {
        float best = float.MaxValue;
        int bestId = -1;
        for (int c = 0; c < _cameras.Count; c++)
        {
            Camera cam = _cameras[c];
            if (!cam.pixelRect.Contains(screenPosition)) continue;
            foreach (KeyValuePair<int, KeyValuePair<ElfStation, int>> pair in _byTrampoline)
            {
                Vector3 p = cam.WorldToScreenPoint(pair.Value.Key.Avatars[pair.Value.Value].Root.position + Vector3.up * 1.5f);
                float d = ((Vector2)p - screenPosition).sqrMagnitude;
                if (p.z > 0f && d < best) { best = d; bestId = pair.Key; }
            }
        }
        if (bestId >= 0) SimulateJump(bestId, time);
    }
    #endregion

    #region Gameplay
    /// <summary>Toy spacing = 2 to 5 beats of the effective period (config BPM, slower when players bounce slower),
    /// tighter as the match goes on, and tighter when the steps have 2 machines (one per player). Toys cycle through ElfToy.KINDS
    /// kinds = the lanes (one per machine of a step with several machines).</summary>
    void UpdateSpawn(float dt, float elapsed)
    {
        _spawnTimer -= dt;
        if (_spawnTimer > 0f) return;
        // A box / golden gift thrown on the belt sits at the spawner: wait until the spot is clear (no overlap).
        foreach (ElfToy other in _toys)
            if (other.IsMoving && Mathf.Abs(other.X - _spawnX) < ElfToy.BoxSize * 1.6f) { _spawnTimer = 0.1f; return; }
        // Beats between two toys: from _paceBeats.x at the start to _paceBeats.y at the end of the game, a little random.
        float beats = Mathf.Lerp(_paceBeats.x, _paceBeats.y, Mathf.Clamp01(elapsed / Mathf.Max(1f, _playSeconds))) + Random.Range(-0.35f, 0.6f);
        _spawnTimer = Mathf.Max(1.4f, beats) * GetEffectivePeriod() * SpawnFactor() * Mathf.Lerp(1f, _malfunctionSpawnFactor, MalfunctionStrength) * RushFactor;
        _spawnTimer = Mathf.Max(_spawnTimer, MalfunctionMinGap()); // jerky belt: never two boxes too close to catch
        ElfToy toy = new ElfToy();
        toy.Init(_world, _spawnX, _beltY, _spawned++ % ElfToy.KINDS);
        toy.SetGhost(!_lineLive);
        if (_goldenRain) toy.MakeGolden(); // Santa at the belt: every new toy is golden too
        // Cartoon pop of the spawner and a burst of light where the box comes out.
        _spawnerPop?.Punch();
        PlaySfx(_sounds.Spawn);
        ElfArt.Sparkle(ElfPath.Point(_spawnX, new Vector3(0f, _beltY + 0.6f, 0f)), new Color(1f, 0.85f, 0.4f));
        _toys.Add(toy);
        RefreshOwner(toy);
    }

    /// <summary>0.6 when every Carve / Paint / Wrap step has 2 machines, 0.8 when some do, 1 otherwise.</summary>
    float SpawnFactor()
    {
        int steps = 0, doubled = 0;
        foreach (ElfTeam team in _teams)
        {
            if ((team.Steps & ~ElfToy.LOAD) == 0) continue;
            steps++;
            if (team.LaneMachines > 1) doubled++; // (chained machines: each one works on every toy, like a single machine)
        }
        return doubled == 0 ? 1f : doubled == steps ? 0.6f : 0.8f;
    }

    /// <summary>Owner ring under a toy: color of the player whose machine should process it at its next step, when that
    /// step has 2 machines (each owns every other toy), shown only once the toy is on that player's screen. Called every
    /// frame per toy and after each machine step.</summary>
    int ScreenOf(float x) { int q = Mathf.FloorToInt(x / _screenWidth); return Mathf.Clamp(OppositeLines ? Mathf.RoundToInt(q * 0.5f) : q, 0, _screens.Count - 1); }

    public void RefreshOwner(ElfToy toy)
    {
        if (toy.IsHazard) { toy.SetOwner(null); return; } // nobody owns Dark Santa's box
        Color? owner = null;
        foreach (ElfTeam team in _teams)
        {
            int needed = team.Steps & ~ElfToy.LOAD;
            // Load team: the next step of every toy still on the belt once the others are done.
            if ((needed != 0 && (toy.Done & needed) == needed) || toy.X > team.LastMachineX + WindowX) continue;
            if (team.Machines.Count > 1)
            {
                // Shown on the screens where this team has a machine: the owner's, and (opposite lines: one Paint team
                // over both screens) the teammate's, so he sees which toys are the other painter's. Not elsewhere.
                int screen = ScreenOf(toy.X);
                if (team.Machines.Exists(m => ScreenOf(m.MachineX) == screen))
                    foreach (ElfStation machine in team.Machines)
                        if (machine.Lane >= 0 && machine.OwnsKind(toy.Kind) && machine.Members.Count > 0)
                            owner = GetPlayerColor(machine.Members[0]);
            }
            break;
        }
        toy.SetOwner(owner);
    }

    float GetEffectivePeriod()
    {
        float configPeriod = 60f / _configBpm;
        float sum = 0f;
        int count = 0;
        float now = Time.time;
        foreach (KeyValuePair<int, float> pair in _periodEma)
        {
            if (_lastLand.TryGetValue(pair.Key, out float last) && now - last < 5f) { sum += pair.Value; count++; }
        }
        float measured = count > 0 ? sum / count : configPeriod;
        return Mathf.Clamp(measured, configPeriod, configPeriod * 1.6f);
    }

    void UpdateToys(float dt)
    {
        for (int i = _toys.Count - 1; i >= 0; i--)
        {
            ElfToy toy = _toys[i];
            // Passed a machine: it can't process the toy any more. Passed the last machine of a step without that step
            // done: unfinished for good.
            for (int s = 0; s < _stations.Count; s++)
            {
                ElfStation station = _stations[s];
                int bit = 1 << station.Index;
                if ((toy.HandledStations & bit) != 0 || toy.X <= station.MachineX + WindowX) continue;
                toy.HandledStations |= bit;
                int needed = station.Steps & ~ElfToy.LOAD;
                if (needed == 0) continue;
                if (toy.Ghost) { toy.Apply(needed, station.Members.Count == 1 ? GetPlayerColor(station.Members[0]) : (Color?)null); continue; } // countdown: automatic
                if (!toy.IsHazard && station.MachineX >= station.Team.LastMachineX && (toy.Done & needed) != needed)
                {
                    toy.MarkUnfinished();
                    station.ShowMissed();
                }
            }
            toy.Tick(dt, _lineFrozen ? 0f : _beltSpeed * _pace * _flow * SpeedMult(toy.X), _beltY); // _flow: the belt slows down / stops for the role switch
            RefreshOwner(toy); // also when the toy enters the next screen
            RefreshPips(toy);
            if (toy.X >= _endX)
            {
                toy.Fall(_beltSpeed, BinFloor());
                StartCoroutine(BinCheck(toy));
                _toys.RemoveAt(i);
                _binned.Add(toy);
                if (_binned.Count > MAX_BIN_TOYS)
                {
                    _binned[0].Destroy();
                    _binned.RemoveAt(0);
                }
            }
        }
    }

    /// <summary>Crown on the real players present (they jumped at least once) with the best score of the game: each
    /// player has one score, his own toys over all his stations (MemberScore moves with him at the role switch). Ties
    /// between real players share it; robots, absent players and empty stations never get it.</summary>
    void UpdateCrowns()
    {
        int best = 0;
        foreach (ElfStation station in _stations)
            for (int m = 0; m < station.Members.Count; m++)
                if (_lastJump.ContainsKey(station.Members[m])) best = Mathf.Max(best, station.MemberScore[m]);
        foreach (ElfStation station in _stations)
            for (int m = 0; m < station.Avatars.Count; m++)
            {
                bool on = best > 0 && m < station.Members.Count && !station.Avatars[m].IsRobot
                    && _lastJump.ContainsKey(station.Members[m]) && station.MemberScore[m] == best;
                station.Avatars[m].SetCrown(on);
            }
    }

    string[] _teamTexts;

    /// <summary>Score boards: gifts, unfinished gifts loaded, one board per team (step, letters, score).</summary>
    void UpdateScores()
    {
        if (_teamTexts == null) _teamTexts = new string[_teams.Count];
        int best = -1, bestScore = 0;
        for (int i = 0; i < _teams.Count; i++)
            if (_teams[i].HasPlayers && _teams[i].Processed > bestScore) { bestScore = _teams[i].Processed; best = i; }
        for (int i = 0; i < _teams.Count; i++)
        {
            ElfTeam team = _teams[i];
            _sb.Clear();
            _sb.Append("<size=70%><color=#475569>").Append(team.Name).Append("</color></size>\n");
            if (!team.HasPlayers) _sb.Append("<size=80%><color=#475569>").Append(ElfLoc.Get("ROBOT")).Append("</color></size>");
            foreach (ElfStation station in team.Machines)
                for (int m = 0; m < station.Members.Count; m++)
                {
                    Color c = station.IsMemberActive(m) ? GetPlayerColor(station.Members[m]) : Color.grey;
                    _sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(c * 0.85f)).Append('>').Append(GetPlayerLetter(station.Members[m])).Append("</color> ");
                }
            _sb.Append("\n<size=150%>").Append(team.Processed).Append("</size>");
            _teamTexts[i] = _sb.ToString();
        }
        _boards.Set(_teamTexts, best);
        _boards.SetPlayers();
        for (int i = 0; i < _huds.Count; i++) _huds[i].SetStats(Gifts, UnfinishedLoaded);
    }

    EGameState GetGameState()
    {
        if (PleyoGameManagerTemplate.Instance == null) return EGameState.GAME_PLAYING;
        return PleyoGameManagerTemplate.Instance.GetCurrentGameState();
    }
    #endregion

    #region Build
    /// <summary>Screens with players, left to right; trampolines of each screen sorted by real world position.</summary>
    void ReadScreens()
    {
        if (_config != null)
        {
            List<int> order = new List<int>();
            List<int> configOrder = _config.GetScreenIdOrderedByRealWorldPositionFromLeftToRight() ?? new List<int>();
            for (int i = 0; i < configOrder.Count; i++) if (!order.Contains(configOrder[i])) order.Add(configOrder[i]);
            for (int d = 0; d < 8; d++) if (!order.Contains(d)) order.Add(d);
            for (int i = 0; i < order.Count && _screens.Count < 4; i++)
            {
                if (!_config.IsAPlayerOnThisDisplayId(order[i])) continue;
                List<int> trampolines = _config.GetTrampolineIdSortByRealWorldPosition(order[i]);
                if (trampolines != null && trampolines.Count > 0)
                    _screens.Add(new KeyValuePair<int, List<int>>(order[i], new List<int>(trampolines)));
            }
        }
        if (_screens.Count == 0)
            _screens.Add(new KeyValuePair<int, List<int>>(0, new List<int> { 0 }));
    }

    void BuildStations()
    {
        int count = _screens.Count;
        const int C = ElfToy.CARVE, P = ElfToy.PAINT, W = ElfToy.WRAP, L = ElfToy.LOAD;
        // Per screen: list of (steps, members).
        List<List<KeyValuePair<int, List<int>>>> layout = new List<List<KeyValuePair<int, List<int>>>>();
        for (int s = 0; s < count; s++) layout.Add(new List<KeyValuePair<int, List<int>>>());
        int[] single = { C, P, W, L };

        if (count >= 3)
        {
            for (int s = 0; s < count; s++) layout[s].Add(Slot(single[s], _screens[s].Value, 0, 99));
            if (count == 3) layout[2].Add(Slot(L, null, 0, 0));
        }
        else if (count == 2)
        {
            if (OppositeLines && _screens[0].Value.Count >= 3 && _screens[1].Value.Count >= 3)
            {
                // Lines face to face across the ring: team 1 carves (2) and paints, team 2 paints, wraps (2), the bot loads.
                List<int> m0 = _screens[0].Value, m1 = _screens[1].Value;
                layout[0].Add(Slot(C, m0, 0, 2));
                layout[0].Add(Slot(P, m0, 2, 99));
                layout[1].Add(Slot(P, m1, 0, 1));
                layout[1].Add(Slot(W, m1, 1, 99));
                layout[1].Add(Slot(L, null, 0, 0));
            }
            else
            for (int s = 0; s < 2; s++)
            {
                List<int> m = _screens[s].Value;
                layout[s].Add(Slot(single[s * 2], m, 0, 1));
                layout[s].Add(Slot(single[s * 2 + 1], m, 1, 99)); // 3rd player of the screen joins the 2nd station
            }
        }
        else
        {
            List<int> m = _screens[0].Value;
            if (m.Count >= 3)
            {
                layout[0].Add(Slot(C, m, 0, 1));
                layout[0].Add(Slot(P, m, 1, 1));
                layout[0].Add(Slot(W, m, 2, 99));
                layout[0].Add(Slot(L, null, 0, 0));
            }
            else if (m.Count == 2)
            {
                // Players on steps 1-3 only; the claw (step 4) stays the bot's (it would hide the view).
                layout[0].Add(Slot(C | P, m, 0, 1));
                layout[0].Add(Slot(W, m, 1, 1));
                layout[0].Add(Slot(L, null, 0, 0));
            }
            else
            {
                layout[0].Add(Slot(C | P | W, m, 0, 1));
                layout[0].Add(Slot(L, null, 0, 0));
            }
        }

        for (int s = 0; s < count; s++)
        {
            // One team per slot; each player of a team gets his own machine (Carve / Paint / Wrap machine or claw;
            // lane i owns the toys of kind % machines == i).
            List<KeyValuePair<int, List<int>>> slots = layout[s];
            List<KeyValuePair<ElfTeam, List<int>>> machines = new List<KeyValuePair<ElfTeam, List<int>>>();
            for (int i = 0; i < slots.Count; i++)
            {
                // Opposite lines: the Paint step of both screens is one team (each machine paints every other toy).
                ElfTeam team = OppositeLines ? _teams.Find(t => t.Steps == slots[i].Key) : null;
                if (team == null) { team = new ElfTeam { Steps = slots[i].Key }; _teams.Add(team); }
                List<int> members = slots[i].Value;
                if (members.Count <= 1) machines.Add(new KeyValuePair<ElfTeam, List<int>>(team, members));
                else foreach (int member in members) machines.Add(new KeyValuePair<ElfTeam, List<int>>(team, new List<int> { member }));
            }

            // Machines packed left to right on their screen (after the spawner on screen 1, before the bin on the last).
            int n = machines.Count;
            float from = s == 0 ? 4.4f : 0.6f; // screen 1: clear of the spawner machine
            float to = s == count - 1 ? _endX - Quarter(s) * _screenWidth - 0.3f : _screenWidth - 1.6f;
            float[] left = new float[n], right = new float[n];
            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                bool loader = (machines[i].Key.Steps & L) != 0;
                int m = machines[i].Value.Count;
                float half = loader ? 1.3f : 1.6f;
                if (!loader) { left[i] = right[i] = half + 0.5f; }
                else
                {
                    int leftCount = loader ? m : Mathf.Max(m == 0 ? 1 : 0, (m + 1) / 2);
                    int rightCount = loader ? 0 : m / 2;
                    left[i] = half + leftCount * ELF_SPACING;
                    right[i] = loader ? 2.5f : half + rightCount * ELF_SPACING;
                }
                total += left[i] + right[i];
            }
            float scale = Mathf.Min(1f, (to - from) / total);
            float gap = Mathf.Max(0f, (to - from - total) / (n + 1));
            float cursor = Quarter(s) * _screenWidth + from + gap;
            for (int i = 0; i < n; i++)
            {
                ElfTeam team = machines[i].Key;
                bool loader = (team.Steps & L) != 0;
                float x = cursor + left[i] * scale;
                cursor += (left[i] + right[i]) * scale + gap;
                float half = loader ? 1.3f : 1.6f;
                List<int> members = machines[i].Value;
                float[] offsets = new float[members.Count];
                for (int m = 0; m < members.Count; m++)
                {
                    int k = loader ? m : m / 2;
                    float side = loader || m % 2 == 0 ? -1f : 1f;
                    offsets[m] = side * (half + ELF_SPACING * 0.5f + k * ELF_SPACING) * scale;
                }
                ElfStation station = new ElfStation();
                station.Team = team;
                station.Lane = team.Machines.Count; // set again below once the team is complete
                station.Build(this, _stations.Count, team.Steps, members, x, _world, _beltY, offsets, TakeSceneStation(team.Steps));
                for (int m = 0; m < station.Members.Count; m++)
                    _byTrampoline[station.Members[m]] = new KeyValuePair<ElfStation, int>(station, m);
                team.Machines.Add(station);
                _stations.Add(station);
            }
        }
        // Lane = share of the toys (kind % machines), only when the team has 2+ machines (-1: the machine takes every toy).
        foreach (ElfTeam team in _teams)
            for (int i = 0; i < team.Machines.Count; i++) team.Machines[i].Lane = team.Machines[i].BaseLane = team.Machines.Count > 1 ? i : -1;
        UpdateChains();
        // Scene machine groups are templates (cloned per machine): hide them.
        if (_sceneMachines != null)
            foreach (string name in SCENE_STATIONS)
            {
                Transform template = _sceneMachines.Find(name);
                if (template != null) template.gameObject.SetActive(false);
            }
    }

    static readonly string[] SCENE_STATIONS = { "Carve", "Paint", "Wrap", "Load" };

    /// <summary>Copy of the machine group placed in the scene for these steps (---- Machines ----/Carve, Paint, Wrap,
    /// Load; the loader always uses Load): one copy per machine, so a step with 2 players gets 2 identical machines.
    /// Null to build it from the prefabs.</summary>
    Transform TakeSceneStation(int steps)
    {
        if (_sceneMachines == null) return null;
        string name = (steps & ElfToy.LOAD) != 0 ? "Load" : SCENE_STATIONS[ElfStation.FirstStep(steps)];
        Transform template = _sceneMachines.Find(name);
        if (template == null) return null;
        Transform copy = Instantiate(template.gameObject, template.parent).transform;
        copy.name = name;
        return copy;
    }

    static KeyValuePair<int, List<int>> Slot(int steps, List<int> players, int from, int max)
    {
        List<int> members = new List<int>();
        if (players != null)
            for (int i = from; i < players.Count && members.Count < max; i++) members.Add(players[i]);
        return new KeyValuePair<int, List<int>>(steps, members);
    }

    /// <summary>Uses the decor of the scene (ElfWorkshop): belt height, spawn point, belt tiles past the end of the line
    /// hidden; adds the bin at the end of the line.</summary>
    void SetupWorkshop()
    {
        // Map: the straight workshop for 1 screen, the ring for 2-4 screens. Each map is a
        // root with ElfWorkshop in the scene (Layout field); the other maps are hidden.
        ElfPath.Layout layout = _screens.Count > 1 ? ElfPath.Layout.Ring : ElfPath.Layout.Straight;
        _workshop = null;
        foreach (ElfWorkshop w in FindObjectsByType<ElfWorkshop>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (w.Layout == layout || (_workshop == null && w.Layout == ElfPath.Layout.Straight)) _workshop = w;
        if (_workshop != null && _workshop.Layout != layout) layout = ElfPath.Layout.Straight; // map missing: straight
        ElfPath.Current = layout;
        // Ring / terraces: the path follows the map's Belt object (moved or turned in the scene with its tiles).
        ElfPath.Origin = layout != ElfPath.Layout.Straight && _workshop != null && _workshop.Belt != null
            ? new Pose(_workshop.Belt.position, Quaternion.Euler(0f, _workshop.Belt.eulerAngles.y, 0f)) : Pose.identity;
        foreach (ElfWorkshop w in FindObjectsByType<ElfWorkshop>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            w.gameObject.SetActive(w == _workshop);
        // Lights and snow of the straight map belong to it.
        foreach (string name in new[] { "---- Lighting ----", "---- Outside Snow ----" })
        {
            GameObject straightOnly = GameObject.Find(name);
            if (straightOnly != null) straightOnly.SetActive(layout == ElfPath.Layout.Straight);
        }
        _endX = (Quarter(_screens.Count - 1) + 1) * _screenWidth - 2f;
        if (_workshop != null)
        {
            _world = _workshop.transform;
            bool straight = layout == ElfPath.Layout.Straight;
            _beltY = straight ? BeltTop(_workshop) : _workshop.BeltTopY;
            // 1 screen: the line runs to the right edge of what the camera shows (the bin just inside it).
            if (straight && _screens.Count == 1) _endX = _straightLineEnd > 0f ? _straightLineEnd : Mathf.Max(12f, VisibleBeltEnd() - 2.4f);
            if (straight && _workshop.Belt != null && _workshop.Belt.childCount > 0) _beltFrontZ = ElfArt.GetBounds(_workshop.Belt.gameObject).min.z;
            if (_workshop.SpawnPoint != null) _spawnX = straight ? _workshop.SpawnPoint.position.x : _workshop.SpawnS;
            if (_workshop.Belt != null)
            {
                foreach (Transform tile in _workshop.Belt)
                {
                    // Tiles past the end of the line hidden (curved maps: by the path distance stored by the builder).
                    int index = tile.GetSiblingIndex();
                    bool keep = !straight && _workshop.TileS != null && index < _workshop.TileS.Length ? _workshop.TileS[index] < _endX - 0.5f : ElfArt.GetBounds(tile.gameObject).min.x < _endX - 0.5f;
                    tile.gameObject.SetActive(keep);
                    if (!keep || _workshop.BeltMaterial == null) continue;
                    foreach (Renderer r in tile.GetComponentsInChildren<Renderer>())
                    {
                        Material[] mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            if (mats[i] != _workshop.BeltMaterial) continue;
                            if (_beltMaterial == null) _beltMaterial = new Material(_workshop.BeltMaterial);
                            mats[i] = _beltMaterial;
                        }
                        r.sharedMaterials = mats;
                    }
                }
            }
        }
        else
        {
            Debug.LogWarning("ElfGame: no ElfWorkshop in the scene (menu Elves Workshop/Build Workshop In Open Scene).");
            _world = new GameObject("---- Workshop (missing) ----").transform;
            ElfArt.Prim(PrimitiveType.Cube, _world, new Vector3(_endX * 0.5f, _beltY * 0.5f, 0f), new Vector3(_endX + 2f, _beltY, 1.6f), new Color(0.2f, 0.2f, 0.22f), "Belt");
        }
        // Machines placed in the scene (menu Elves Workshop/Add Machines To Open Scene): their x is set by the layout.
        GameObject machines = GameObject.Find("---- Machines ----");
        _sceneMachines = machines != null ? machines.transform : null;
        Transform sceneBin = _sceneMachines != null ? _sceneMachines.Find("Bin") : null;
        if (sceneBin != null)
        {
            _bin = sceneBin;
            PlaceOnPath(sceneBin, _endX + 1.15f, new Vector3(0f, sceneBin.position.y, sceneBin.position.z));
        }
        else if (_assets != null && _assets.BinPrefab != null)
        {
            _bin = Instantiate(_assets.BinPrefab, _world, false).transform;
            PlaceOnPath(_bin, _endX + 1.15f, Vector3.zero);
        }
        if (_bin != null && _binScale > 1.001f)
        {
            // Bigger bin (the falling toys landed on its rim, half on the belt end): wider and longer around its centre,
            // same height (its near wall goes under the belt end).
            Bounds before = ElfArt.GetBounds(_bin.gameObject);
            _bin.localScale = Vector3.Scale(_bin.localScale, new Vector3(_binScale, 1f, _binScale));
            Bounds after = ElfArt.GetBounds(_bin.gameObject);
            _bin.position += new Vector3(before.center.x - after.center.x, 0f, before.center.z - after.center.z);
        }
        if (_workshop != null)
        {
            Transform spawner = _workshop.transform.Find("SpawnerPivot/SpawnerMachine") ?? _workshop.transform.Find("SpawnerMachine");
            if (spawner != null) { _spawner = spawner; _spawnerPop = new ElfSquash(spawner, -0.14f); }
        }
        // Indoor light only: the sun (directional lights) and the sky reflections would light the room from outside.
        // Decor that may block a camera (ElfOccluders): everything of the map but its floor and belt.
        if (_workshop != null)
        {
            Transform floor = _workshop.transform.Find("Floor");
            foreach (Renderer r in _workshop.GetComponentsInChildren<Renderer>(true))
            {
                Transform t = r.transform;
                if ((_workshop.Belt != null && t.IsChildOf(_workshop.Belt)) || (floor != null && t.IsChildOf(floor)) || (_bin != null && t.IsChildOf(_bin)) || IsSpawner(t)) continue;
                _decor.Add(r);
            }
        }
        foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (light.type == LightType.Directional) light.enabled = false;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.74f, 0.66f, 0.62f);
        RenderSettings.reflectionIntensity = 0.35f;
    }

    /// <summary>Part of the toy spawner machine (on the line: never hidden as decor).</summary>
    static bool IsSpawner(Transform t)
    {
        for (; t != null; t = t.parent) if (t.name.StartsWith("Spawner")) return true;
        return false;
    }

    static void PlaceOnPath(Transform t, float s, Vector3 local)
    {
        Pose p = ElfPath.At(s);
        t.SetPositionAndRotation(p.position + p.rotation * local, p.rotation);
    }

    /// <summary>Top of the belt as placed in the scene (highest point of the belt tiles), so the belt can be moved freely;
    /// ElfWorkshop.BeltTopY when there are no tiles.</summary>
    static float BeltTop(ElfWorkshop workshop)
    {
        float top = float.MinValue;
        if (workshop.Belt != null)
            foreach (Renderer r in workshop.Belt.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
        return top > float.MinValue ? top : workshop.BeltTopY;
    }

    bool UseRealDisplays()
    {
        if (Application.isEditor) return _editorDisplayPerScreen;
        if (_forceTiledDisplays || HasArg("-elfTiled")) return false;
        // Build: one window per display the configuration uses (PleyoConfigDisplays: UseMultiScreen + a player on it, like
        // the template's MultiScreenManager). Without UseMultiScreen everything is tiled in the main window.
        int maxDisplay = 0;
        for (int i = 0; i < _screens.Count; i++)
            if (PleyoConfigDisplays.IsUsedDisplay(_screens[i].Key)) maxDisplay = Mathf.Max(maxDisplay, _screens[i].Key);
        return maxDisplay > 0;
    }

    /// <summary>One perspective camera + HUD per screen, each framing its 20 m of the workshop: side by side they
    /// look like one long workshop.</summary>
    void BuildViews()
    {
        MMCameraPlayer[] splitCameras = FindObjectsByType<MMCameraPlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < splitCameras.Length; i++)
        {
            Camera splitCamera = splitCameras[i].GetComponent<Camera>();
            if (splitCamera != null) splitCamera.enabled = false;
        }

        bool real = UseRealDisplays();
        // Only the displays with players in the config are activated (never a monitor or touch screen without a player).
        if (real && !Application.isEditor) PleyoConfigDisplays.ActivateUsedDisplays("ElvesWorkshop");
        int count = _screens.Count;
        int columns = count <= 1 ? 1 : 2;
        int rows = count <= 2 ? 1 : 2;
        Sprite[] stepIcons = ElfIcons.ToySteps();
        // Map with Dark Santa: the tutorial also shows his trap box and the black gift.
        Sprite[] trapIcons = _darkSanta && _workshop != null && _workshop.GetComponentInChildren<ElfSplineWalker>() != null ? ElfIcons.Traps(_hazardPrefab) : null;
        _camShake = new float[count];
        for (int s = 0; s < count; s++)
        {
            int displayId = Application.isEditor ? s : _screens[s].Key;

            Rect rect = new Rect(0f, 0f, 1f, 1f);
            if (!real && count > 1)
            {
                int column = s % columns, row = s / columns;
                float w = 1f / columns, h = 1f / rows;
                rect = rows == 1 ? new Rect(column * w, 0.25f, w, 0.5f) : new Rect(column * w, 1f - (row + 1) * h, w, h);
            }

            GameObject camObject = new GameObject($"Screen{s}_Camera");
            camObject.transform.SetParent(_world, false);
            Camera cam = camObject.AddComponent<Camera>();
            cam.fieldOfView = 35f;
            cam.rect = rect;
            cam.targetDisplay = real ? displayId : 0;
            cam.depth = 10 + s;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.08f, 0.07f);
            float cx = Quarter(s) * _screenWidth + _screenWidth * 0.5f;
            // Ring / terraces: each camera aims at the middle of its own machines (they are packed after the spawner on
            // screen 1 and before the bin on the last one, so the screen centre is off). Straight: screens side by side.
            if (ElfPath.Current != ElfPath.Layout.Straight)
            {
                float min = float.MaxValue, max = float.MinValue;
                // Centred on the players' machines (a claw run by the bot alone stays out of the framing).
                bool anyPlayer = false;
                foreach (ElfStation station in _stations) if (ScreenOf(station.MachineX) == s && station.Members.Count > 0) anyPlayer = true;
                foreach (ElfStation station in _stations)
                    if (ScreenOf(station.MachineX) == s && (!anyPlayer || station.Members.Count > 0)) { min = Mathf.Min(min, station.MachineX); max = Mathf.Max(max, station.MachineX); }
                if (min <= max) cx = (min + max) * 0.5f;
            }
            // Same framing on every layout, in the belt frame (ring: outside looking in; terraces: in front of and above
            // its row).
            Pose view = ElfPath.At(cx);
            Pose gamePose = GamePose(cx);
            camObject.transform.SetPositionAndRotation(gamePose.position, gamePose.rotation);
            _cameraPoses.Add(new Pose(camObject.transform.position, camObject.transform.rotation));
            _viewS.Add(cx);
            UniversalAdditionalCameraData urp = camObject.AddComponent<UniversalAdditionalCameraData>();
            urp.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            urp.renderPostProcessing = true;
            _cameras.Add(cam);
            // The scene has no active audio listener (template cameras off): screen 1's camera hears the music.
            if (s == 0 && FindAnyObjectByType<AudioListener>() == null) camObject.AddComponent<AudioListener>();

            GameObject hudObject = new GameObject($"Screen{s}_Hud", typeof(RectTransform));
            hudObject.transform.SetParent(camObject.transform, false);
            ElfHud hud = hudObject.AddComponent<ElfHud>();
            hud.Build(cam, QuitGame);
            List<int> screenPlayers = _screens[s].Value;
            string[] letters = new string[screenPlayers.Count];
            Color[] colors = new Color[screenPlayers.Count];
            for (int p = 0; p < screenPlayers.Count; p++) { letters[p] = GetPlayerLetter(screenPlayers[p]); colors[p] = GetPlayerColor(screenPlayers[p]); }
            hud.BuildTutorial(letters, colors, stepIcons, trapIcons);
            // Decor between this camera and its part of the line is hidden for it only.
            _occluders.Build(cam, _decor, OccluderTargets(Quarter(s) * _screenWidth + 1f, Mathf.Min((Quarter(s) + 1) * _screenWidth, _endX + 1f)));
            _huds.Add(hud);
        }
    }



    /// <summary>Gameplay points of the line between path distances from and to (belt, machines, elves, sleighs, boards):
    /// the decor cutting the rays from a camera to them is hidden for that camera.</summary>
    List<Vector3> OccluderTargets(float from, float to)
    {
        List<Vector3> targets = new List<Vector3>();
        for (float ts = from; ts < to; ts += 2f)
        {
            foreach (float h in new[] { 0.3f, 4f, 8f }) targets.Add(ElfPath.Point(ts, new Vector3(0f, _beltY + h, 0f)));
            targets.Add(ElfPath.Point(ts, new Vector3(0f, 1f, -2.5f))); // sleighs, boards
        }
        return targets;
    }

    /// <summary>1-screen map: x of the right edge of the camera view along the belt (16:9 display).</summary>
    float VisibleBeltEnd()
    {
        Pose cam = GamePose(_screenWidth * 0.5f);
        float tanH = Mathf.Tan(35f * 0.5f * Mathf.Deg2Rad) * 16f / 9f;
        Quaternion inverse = Quaternion.Inverse(cam.rotation);
        float lo = _screenWidth * 0.5f, hi = 120f;
        for (int i = 0; i < 30; i++)
        {
            float x = (lo + hi) * 0.5f;
            Vector3 local = inverse * (new Vector3(x, _beltY, 0f) - cam.position);
            if (local.z > 0.1f && local.x / (local.z * tanH) < 1f) lo = x; else hi = x;
        }
        return lo;
    }
    /// <summary>Game pose of a screen camera aiming at path distance s, from the map's camera setting.</summary>
    Pose GamePose(float s)
    {
        Pose view = ElfPath.At(s);
        if (ElfPath.Current == ElfPath.Layout.Straight)
            return new Pose(view.position + view.rotation * _straightCameraPosition, view.rotation * Quaternion.Euler(_straightCameraRotation));
        return new Pose(view.position + view.rotation * new Vector3(0f, _ringCamera.x, _ringCamera.y), view.rotation * Quaternion.Euler(_ringCamera.z, 0f, 0f));
    }
    void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        GameObject go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<StandaloneInputModule>();
    }
    #endregion
}
