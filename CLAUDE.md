# MMElvesWorkshop — Claude Code guide

Unity 6000.3.9f1 project in C#, rendered with URP. It is built by Pleyo for an international team, on the
`com.pleyo.template` package.

Shared Pleyo knowledge (language, player tracking and coordinate spaces, the read-only template and its API, coding
conventions, Unity CLI workflow) is in `CLAUDE_PLEYO_TEMPLATE.md`, imported here. That file is kept in sync by the
template at each Editor load: never edit it here. This file only holds what is specific to MMElvesWorkshop.

@CLAUDE_PLEYO_TEMPLATE.md

## Game

Elves' Workshop: MM co-op, 1-8 players on 1-4 screens, 2 min (10 s tutorial + 3 s countdown + 120 s). One assembly
line across all screens (one 3D scene, one camera per screen side by side): Carve, Paint, Wrap, Load the sleigh.
A team = a step (Carve / Paint / Wrap / Load). Since 2026-11-24 each Carve / Paint / Wrap player has his own machine
(ElfTeam.Machines; 2 players = lanes 0 / 1, each owning every other toy, shown by a colored ring under the toy only on that player's screen; a
player may process the other lane's toy only while its owner is inactive); any landing fires his machine. The claw (Load) too: one claw per player (2026-11-25).
(older note: the claw was one synced machine: all its active players had to land within 0.5 s (any landing counts;
no high-jump condition, decided with the user on 2026-11-24). A toy passing a station unprocessed is "unfinished" for
good once it passed the last machine of its step. Score = finished gifts in the sleigh; unfinished gifts loaded = fun
stat. Crown = team with most toys. More toys when steps have 2 machines (`ElfGame.SpawnFactor`). No robots: an absent
player's machine runs on its own (own lane only), only his "Jump to play" pill shows.

- Maps (`ElfPath`): the gameplay is 1D (distance s along the belt; screen k = s in [k x 20, (k + 1) x 20)); `ElfPath.At(s)`
  gives the belt frame (toys, machines, sleighs, boards, bin, cameras go through it). 1 screen = Straight map
  (`---- Workshop ----`); 2-4 screens = `ElfGame._multiLayout`: Ring (`---- Workshop Ring ----`, round hall around a big
  tree, cameras outside looking in: `_ringCamera`) or Terraces (`---- Workshop Terraces ----`, one row per screen, 6 m
  higher and 16 m deeper each, ramps between rows, each camera between its row and the previous one:
  `_terraceCamera`). The curved path follows the map's `Belt` object (position + yaw, `ElfPath.Origin`): move the Belt
  with its tiles to move the gameplay and cameras. Menus `Elves Workshop/Build Ring Map / Build Terraces Map In Open Scene` rebuild them (edits
  lost; tile distances in `ElfWorkshop.TileS`). The curved maps are inactive in the editor; ElfGame shows the right
  root. Sleighs ignore the straight map's sleigh height on the curved maps (flat floor).
- Station layout per screen count: see the `ElfGame` class summary. A station with no active player is run by a bot
  (no character, only the absent players' "Jump to play" pills); the claw loads on its own with 3 screens, and with 1 screen / 3
  players. Each screen holds 20 m of the line, 25 m for 1 screen / 3 players (4 stations). Camera of each screen:
  `ElfGame` fields `_cameraHeight` / `_cameraZ` / `_cameraPitch` (set by the user on 2026-11-24: 8.6 / -19.18 / 10.9),
  x = center of its screen. Belt height = top of the belt tiles as placed in the scene (the belt can be moved).
  Invisible close cross: mouse click in the top right 100 x 100 px of the window (`ElfGame.Update`).
- Toy spacing = 2-5 beats of the config BPM, slower when players bounce slower.
- Code: `Assets/Pleyo/ElvesGame/Scripts`. `GameScene` holds `ElfGame` (field `_assets` = `ElfAssets.asset`); the
  template split screen is disabled there (the game has its own cameras / HUD).
- Editable scene: `GameScene/---- Workshop ----` (`ElfWorkshop`) holds the decor for 4 screens (x 0..80): Furniture
  Cute floor (Wood_4) and walls (Gradient_Red), Christmas Pack decor, EKstudio conveyor tiles (5 m, the line of N
  screens ends at N x 20 - 2; tiles past it are hidden at runtime), spawner machine (EKstudio Machn_2) and
  `SpawnPoint`. It is an instance of `Prefabs/Workshop.prefab` (the developer's edited version): `Elves Workshop/Build Workshop In Open Scene` puts that prefab back, `Save Workshop As Prefab` (or Overrides > Apply All) stores scene edits in it.
- Machines in the scene: `GameScene/---- Machines ----` holds prefab instances placed for 4 screens: `Carve`, `Paint`,
  `Wrap` (child `Machine`), `Load` (children `ClawMachine`, `Sleigh`, `Label` anchor) and `Bin`. At runtime each
  group is moved to its station x (the layout depends on players / screens); everything else (local offsets,
  rotation, scale, added objects) is kept. A loader always uses `Load`; Carve + Paint on one machine uses `Carve`;
  unused groups are hidden. A missing group is built from the prefabs. Menu `Elves Workshop/Add Machines To Open
  Scene` recreates only the missing ones. Elves and their buttons stay generated (count and colors per player).
- Lighting: `GameScene/---- Lighting ----` (menu `Elves Workshop/Add Lighting To Open Scene`, only if missing): per
  screen two wall lamps (Furniture Cute Light_11 + warm point light) and two warm fill lights in front of the line, no
  shadows; plus the scene `Directional Light`. Ambient color is set by `ElfGame.SetupWorkshop`.
- Effect: `ElfSparkle` prefab (Flash + Stars particles, `UI/Sparkle.png`, `Materials/Sparkle.mat`) played by
  `ElfArt.Sparkle` when a machine transforms a toy (carve, paint, wrap), tinted with the step color.
- Prefabs (editable, `Assets/Pleyo/ElvesGame/Prefabs`): `ElfMachine` (gantry across the belt, toys pass under the
  head; runtime anchors Piston, Stripe, Lights = one sync light per player on the front post, Label), `ElfClaw`
  (anchors Arm / Claw / Cable), `ElfSleigh` (Pile, Counter), `ElfBin` (colliders: missed toys fall in with physics),
  `ElfButton` (Cap sinks at each landing). `Elves Workshop/Rebuild Assets and Prefabs` refills `ElfAssets.asset` and
  creates only the missing prefabs (delete one to rebuild it).
- Elves: ithappy Cute Characters like MM Skipping Rope (part meshes per letter, Hat_41 + jacket in the player color,
  procedural pointy ears, `Animation/ElfKid.controller` + Mixamo clips copied from Skipping Rope). Toys: raw block
  (EKstudio BoxWooden) -> Toy_05 / Toy_03 alternately (unpainted wood until Paint) -> Christmas Present_00x.
- Solo player on a station: piston in the player color; Paint / Wrap recolor the main color of the toy / gift to the
  player color (`ElfArt.ToyMaterial`: palette texture recolored by hue, main colors computed by the builder into
  `ElfAssets.CarvedMainColors` / `PresentMainColors`, presents ignore their bow). The transformed toy glows with the
  jump buttons (emission + light, `ElfToy.Glow`). Jump
  buttons light up (emission + small light) when their machine transforms a toy; socket stretched to the floor.
- Snow: `GameScene/---- Outside Snow ----` (menu `Elves Workshop/Add Snow To Open Scene`), just in front of
  `Walls/Outside` (no noise in depth, or the flakes drift in front of the wall).
- Score boards (`ElfBoards`, world-space wood + paper): one team board per sleigh of the claw row (line order left to
  right, Load on the sleigh under the claw); gifts / unfinished boards on the belt front, in the widest free spaces of
  each screen half.
- Load: claw in front of the belt (camera side, turned 180°), drops straight toward the camera into a row of sleighs
  (`Load/Sleigh` = template, scale 1), one per team, empty at start; a full sleigh (16 gifts) slides left, an empty one
  pops in under the claw and the leftmost shrinks away. Camera defaults 12 / -24 / 20° (scene values set the same).
- Elves + buttons stand on top of their machine, side by side (only mode since 2026-11-25): on the bottom of its `Head`
  (hidden) if the template has one, otherwise on the top of `Machine`, above the piston. The claw station keeps its elves behind the belt.
- Presence: an absent player's elf is hidden (only its "Jump to play" pill stays); 10 s without a jump = inactive, the
  elf fades out; his machine then runs on its own. Hairstyles limited
  to the ones that stay under the hat.
- HUD: MM Skipping Rope style (white rounded cards, Fredoka font copied to `Fonts`, `UI/RoundedRect.png`): timer top
  center; bottom row on wooden boards with a paper sheet (`UI/WoodPanel.png`, `UI/Paper.png`, generated) = gifts card + unfinished card (icon `UI/GiftIcon.png` rendered by the builder) + one square per
  team (step, letters, score; yellow = leading team); tutorial / results card, big outlined countdown. No station
  titles in 3D.
- Inputs: MM sensors / recordings (InputMethod 3, 5) and Kinect (4) via `MyMMPlayer` -> `ElfInput`; touch (7, 8) and
  dev keys (1..9, 0, -, = : players A..L jump; Space: all) in `ElfGame`.
- Texts FR / EN in `ElfLoc` (config `Lang`).

## Project layout (`Assets/Pleyo`)

Created by the template menu `Pleyo/New Project/Setup Camera MM Game` (one folder per theme, holding all its assets).

- `Managers/GameManager` — `MyGameManager : MMGameManager` (states driven by template overrides: `GameLoading_*`,
  `GamePlaying_*`, `GameOver_*`); `Prefab/-- MM Managers Variant --` (variant of the template's `-- Managers --`:
  `MyGameManager` instead of `PleyoStationGameManager` / `MMGameManager`, `PleyoMMSensors` instead of `PleyoSensors`,
  `LeaderboardData` disabled, `ScenesDataManager` maps `PleyoStation_MM_Game` to `GameScene`).
- `Managers/Players` — `MyMMPlayer : PleyoMMPlayer`; `Prefab/PlayerPrefab` (only `MyMMPlayer` at creation).
- `Managers/SplitScreen` — `Prefab/SplitScreenWithDynamicWidth Variant` (variant of the template's split screen, with
  the post-processing below); `Prefab/IndividualUi_NEWVersion Variant` (per-player HUD, variant of the template's
  `ExempleOfIndividualUi_NEWVersion`, set as `UIScreenContainerManager.IndividualPlayerUiInterfacePrefab`). Put the
  game's own per-player UI in this variant.
- `PostProcessing` — `PleyoGlobalVolumeProfile` (URP Volume profile: Bloom, ACES Tonemapping, Color Adjustments, Lift
  Gamma Gain) and `PleyoGlobalPostProcessing` (Post Processing Stack v2 profile).
- `Scenes/HomeLoadingPage.unity` — splash / home page, copy of the template's `HomeLoadingPage_TemplateDefault`
  (`-- LoadingPage Managers --`). Its `ScenesDataManager` maps `PleyoStation_MM_Game` to `GameScene`; its
  `NextSceneInfos` goes automatically to `PleyoStation_MM_Game` on load, through MoreMountains' `LoadingScreen`.
- `Scenes/GameScene.unity` — main game scene.
- Build Settings order: `HomeLoadingPage`, `GameScene`, then template scenes `PleyoOverlay` (version overlay, loaded
  additively by the managers' `Version` object), `LoadingScreen` (MoreMountains, used by `MMLoadScene`),
  `Template_QuitScene` (`Quit_Scene`). Play from `HomeLoadingPage` to test the full flow.

`Assets/Packages/com.pleyo.template/...` may hold empty folders created by Odin Inspector for its config: leave them.

## Scene setup

- `GameScene` hierarchy, groups separated by `---- <Group> ----` objects: Managers (`-- MM Managers Variant --`),
  Cameras (`SplitScreenWithDynamicWidth Variant`), Environment (`Directional Light`), Gameplay (`PlayerSpawnPoint`).
- Players: `PlayerSpawnPoint/PlayerTrampo0..11` (instances of `PlayerPrefab`), one per trampoline 0..11; PlayerId from
  `PleyoMMSensors.TrampolineId_to_PlayerId` (trampolines 0..5 → 0, 2, ..., 10; 6..11 → 1, 3, ..., 11), each on its
  player layer (6 + PlayerId, menu `Pleyo/Setup Player Layers`).
- KinectManager: `-- MM Managers Variant --/PleyoConfiguration/PossibleSensors/PleyoKinectSensor/KinectAssetParent_EnableOnStartIfNeeded/KinectController`
  (frames at the template defaults).
- Development without a camera: set `Kinect4Azure_Cam_ID0` to Play Recording with a `.kinect` file from
  `C:\pleyo_installations\Recording\` (write here which one).
- Localization: `%USERPROFILE%\AppData\LocalLow\Pleyo\PleyoData\ConfigurationFile\Localization_ElvesWorkshop.csv` (named after the productName, ElvesWorkshop since 2026-12-01; was Localization_MMElvesWorkshop.csv)
  (machine file, outside the project; created from the template's default by the setup menu).
- Enter Play Mode reloads the domain (Enter Play Mode Options = none). Don't disable domain reload: the template and
  Pleyo DLL statics / singletons are never reset otherwise (NullReferenceException on
  `PleyoNetwork_Interface.instance` / `PleyoDLL_Interface.instance` from the second Play on).
- Active Input Handling = Both: the template uses the legacy Input Manager and the Input System (MoreMountains does not
  compile with the Input System only).
- Close button (top right) and FPS counter (bottom right): the template's `FpsAndQuitButton` prefab, instantiated on
  each screen by `UIContainer_ScreenID`. They follow `"DebugMode"` in
  `C:\pleyo_installations\ConfigurationFile\ConfigurationFileExtended.json`: debug off → quit button alpha 1/255 (still
  clickable) and FPS text hidden (FPS only logged every 10 s); debug on → both visible.
- Known console noise at every Play: "D1 / D2 is not available" (`Kinect4Azure_Cam_ID1/ID2` with no device). Not
  caused by game code.

## Post-processing

In `SplitScreenWithDynamicWidth Variant`:

- `Global Volume` (URP `Volume`, global, profile `PleyoGlobalVolumeProfile`): what is actually rendered under URP. The
  12 player cameras have URP post-processing on (`UniversalAdditionalCameraData.renderPostProcessing`).
- `PostProcess` (Post Processing Stack v2 volume, layer 18 `PleyoPostProcessing`, profile `PleyoGlobalPostProcessing`)
  and the cameras' `PostProcessLayer` come from the template; the player cameras also render layer 18. PPv2 is not
  rendered by URP: change the look in the URP profile.

## Flow (2026-11-25)
- Tutorial (10 s, `ElfHud.BuildTutorial`): one card with the rules, the unfinished gift picture, a time gauge and one
  chip per player of the screen, checked once the player jumped; a player who does not jump stays inactive until his
  first jump (AFK delay reset at the end of the tutorial). Then the 3 s countdown.
- End (`ElfGameEnd.cs`): big 3-2-1 over the last 3 s of play, "Time's up!" pause, fade to white, the line (machines,
  claws, sleighs, boards, belt, spawner, bin, toys) is swapped for a podium of the teams at the centre of screen 1 seen
  by every screen through screen 1's game camera, round gauge 8 s, iris close, quit. No template leaderboard.
- Indoor light only: directional lights are switched off at runtime, flat ambient, low sky reflections.
- Splash (3.5 s, before the tutorial): logo `ElfAssets.Logo` (empty: the title in big letters), each camera glides down
  to its game view. Tutorial pictures rendered at start by `ElfIcons` (studio at y -1000: the screen's machine template
  with an elf on its button, toy stages box > carved > painted > gift).
- Ring / terraces: each camera aims at the middle of its screen's machines (not the screen centre). Decor cutting a
  camera's view of its line is hidden for that camera only (`ElfOccluders`, forceRenderingOff per camera).
- Toys: carved toys and gifts scaled so their largest side matches the raw box.
- UI: one wood board per player on the belt front, in front of his machine (letter, his score); gifts / unfinished on a
  white HUD card (top left, with the timer); team boards stay on the sleighs.
- Ring / terraces (several screens): each claw stands behind the belt (tree side) with one sleigh behind it, its player
  on his button on top of it (arm joint); no UI on the sleighs (team boards and counters only with 1 screen). The 1-screen
  map keeps the claw on the camera side with the sleigh row and its boards.
- Gift pile (`ElfGameLine.cs`, ring / terraces): the claws throw each gift in an arc onto `ElfGame._giftSocle` (scene:
  `---- Workshop Ring ----/GiftSocle`, the user's cylinder), stacked in sunflower layers; no sleighs then.
- Countdown: the belt is pre-filled with ghost toys (75% transparent copies of the materials), transformed on their
  own by the machines they pass, not playable; at "Go!" they become normal toys, so every machine has toys at once.
- Juice (`ElfSquash`): the machine / claw squashes a little when an elf lands on it; the toy spawner pops (stretch then
  squash) with a light burst at each box. Ring camera 7.4 / -19.62 / 7°; player boards at 0.0065 m/px (clear the floor).
- Mood lighting (`ElfGameLight.cs`, runtime, `ElfGame._moodLighting`): warm spot per team, three-colour ambient (dim
  cool top, warm floor), garlands x4 emission + bloom (threshold 1: white HUD cards don't bloom), moonlit glass / sky
  with small blue lights at the windows (12 max), vignette, linear haze 35-90 m. Settings on ElfGame (Lighting).
- Lights: a narrow spot above each player (`_playerSpotIntensity`), a wide one only above a team with no player. The
  socle spot is the user's (`---- Workshop Ring ----/Lights/Spot Light`, tuned 2026-11-26: y 12, 62°, 45, soft shadows).
- Gift pile: grid cells, every other layer shifted half a cell and narrower (stepped pyramid), filled from the centre;
  each parked gift aligned and scaled to the layer height (0.66).
- Event (`ElfGameEvent.cs`): twice per game (at ~28-40% and ~65-76% of the play) the spawner malfunctions for
  10-15 s: shakes / wobbles (`ElfSquash.SetShake`), sparks, red flashing light, boxes x2.2 faster, big message.
- Ending on ring / terraces: no podium; one camera for every screen (from screen 1's side), the teams on the floor in
  front of the socle (front-left / front-right, best ranks in the middle), all facing it, a big "gifts delivered" label
  above the pile; no jumps from game over (celebration). (Older note: each team on its screen's side, rank /
  step / score labels turned to each camera as it renders; every camera moves in on the socle. 1 screen: podium.
- Malfunction also shakes the belt object and flickers every light (restored after), the title shakes and flashes
  (`ElfHud.SetBigShake`). Music (`ElfGameAudio.cs`): `_mainMusic` = Assets/Xmas_Christmas_Song_Loop (pitch 1.2 during a
  malfunction), `_endMusic` (empty for now) crossfades in at the white fade.
- 2026-11-26: audio listener added on screen 1's camera (the scene had none: no sound); end music =
  Mobile Games Bundle/.../Music_Box/Loop/MUSC_Toy_MusicBox_JingleBells_Loop_1. Malfunction: belt tiles sway sideways out
  of phase, toys hop (`ElfToy.Jolt`), lights turn red in waves, screen shake (`EventShake`); light camera shake on each
  landing of the screen's players. End: one camera, a straight row of elves in front of the socle (gap in the middle),
  HUD board `UI/CeremonyBoard.png` (cut out of the user's picture by `ElfImageTools.CutOutWhite`) with the gifts and the
  unfinished gifts; round gauge top right.
- Sounds (`ElfGameSfx.cs`): ElfGame > Sounds (SFX): one entry per action (clip, volume, pitch variation) + master volume;
  defaults picked from the project's packs (Christmas / Comedy Cartoon / Collectibles). 12 pooled 2D sources + 1 loop.
- Ceremony: `---- Workshop Ring ----/Ceremony Camera` (pose + FOV used by every screen; renders to Display 8 in the
  editor, disabled in game) and `Décors cérémonie` (children shown only at the end), both on ElfGame (End ceremony).
- Toys: ElfGame > Toys: box height (m) and a scale per stage (carved, painted, gift). The button glows a little (30%)
  at each jump, fully when the machine transforms a toy.
- 2026-11-26 (late): ears placed in the elf's frame (were in world axes: off the head on turned stations); hairstyles
  Female_03 / Female_09 skipped (through the hat). Malfunction at fixed play times (`_malfunctionTimes` 45, 90 s), 15 s
  full + 1.5 s ramps (`MalfunctionStrength` drives shake, tremor, spawn rate, music). Ceremony spots in the scene
  (`---- Workshop Ring ----/Ceremony Spots/Team N/Elf N`, `ElfSpotGizmo` boxes; Team 1 = winners). Player light per elf
  (ElfGame > Player light, live, per-player overrides by letter order). Blinking garlands: shader `Elves/LedBlink` +
  `Materials/LedBlink.mat`, menu `Elves Workshop/Make Blinking Garlands In Open Scene` (mesh copies in `Generated/`
  with the bulb half in vertex colour red).
- 2026-11-26 (night): terraces map removed (ElfPath: Straight / Ring only; 2-4 screens = ring). 1-screen camera =
  `_straightCameraPosition` + `_straightCameraRotation` (live in Play, like Ring Camera). Ceremony objects now per map on
  ElfWorkshop (CeremonyCamera / CeremonySpots / CeremonyDecor): ring (socle) and straight (`---- Workshop ----`, in
  Workshop.prefab); a map with camera + spots gets the ceremony instead of the podium.
- Opening: no camera move any more; the iris opens on the splash logo (1.3 s), the tutorial card fades in / out.
  1-screen line: ends at the right edge of the camera view (`VisibleBeltEnd`, bin just inside) unless
  `_straightLineEnd` > 0; first machine from x 4.4 (clear of the spawner).
- 1-screen sleighs: one at start, the next when it is full, at most `_maxSleighs` (4) in the row (the oldest leaves);
  each sleigh carries a count board (`ElfBoards.CountBoard`); no team boards / gold counter any more. Ceremony camera
  followed every frame during the ceremony (movable in Play). `Materials/CandyStripes.mat` (+ Textures/CandyStripes.png).
- Santa (`---- Workshop ----/Decor/Santa`): `Animation/SantaIdle.controller` (idle look-around, listen, wave, in turn),
  no root motion; in Workshop.prefab. Button socket stretched down to the machine top. Loading: black screen (closed
  iris), no text card; the iris opens on the logo at the splash.
- Gift UI V1 = vertical gauge on the right (`ElfHud.BuildStats`): fills toward `_giftGoal` (60), count on top, unfinished
  under it (the top-left card is gone). Tutorial pictures animated (elf machine hops, toy stages light up in turn, gift
  wobbles), texts auto-sized. Button socket reaches the slab under the piston rod (`_socketFloorY`).
- Gift gauge removed: two small white squares next to the timer (gift + count, grey gift "?" + count). Player boards:
  score only, player colour, thick black outline. Sleigh boards smaller, number bigger. Malfunction title 72% size,
  80% opaque. 1-screen ceremony: the sleighs full of gifts stay (moved out of the hidden claw station).
  Build: HomeLoadingPage, GameScene, PleyoOverlay, LoadingScreen, Template_QuitScene; Unity splash off (checked 2026-11-26).
- Dark Santa (antagonist, `---- Workshop ----/Decor/Dark_Santa`, ithappy Santa): materials `DarkSanta_Cloth` (palette
  copy, red -> near black) on coat / hat / pants / gloves / shoes, `DarkSanta_Beard` (white -> dark grey) on beard /
  mustache / hair, evil face only; `Animation/DarkSanta.controller` (Idle / Walk, bool "Walking"); `ElfSplineWalker`
  walks him along `Dark Santa Event/Dark Santa Path` (`ElfSpline`: children = points, gizmos, Catmull-Rom).
  Hazard placeholder `Prefabs/HazardBox.prefab` (dark box, big red LED blinking, `ElfBlinkLed`), an inactive copy in
  `Dark Santa Event`. Event logic itself not written yet.
- Dark Santa event (`ElfGameDarkSanta.cs`, maps with an ElfSplineWalker): at `_darkSantaTime` (45 s of play) he walks
  his spline to the belt, faces it, laughs, a box pops in his hands and flies onto the belt (`_darkSantaBoxes` = 2,
  `_darkSantaInterval` 3.5 s), then he walks the spline back. Box = `ElfToy.MakeHazard` (HazardBox model, black gift
  when wrapped): only Wrap may take it; claw bot never loads it unwrapped, 25% wrapped (`BotLoads`); never "unfinished",
  no owner ring. Loaded in a sleigh: beep, LED panics, after 1 s a glass tube comes down from the ceiling left of the row,
  slides over that sleigh, widens, sucks all its gifts (Gifts / Unfinished counts go down), goes back up. The malfunction
  waits while Dark Santa is on stage. Sounds: DarkSantaLaugh (pitch 0.7), HazardDrop, HazardLoaded, Vacuum.
- Dark Santa polish: looping copies of his idle / walk clips (`Animation/DarkSanta_Idle.anim`, `DarkSanta_Walk.anim`;
  the pack's clips do not loop); box as wide as the raw boxes; room lights blink red while he is on stage
  (`Tremor(level, 0)`: lights only); tube = cartoon plastic (glass body, yellow bands, red nozzle with glowing bulbs,
  lights inside), a puff when it shows up / leaves, sucked gifts keep their size with a light trail; tutorial panel 3
  shows the unfinished gift, the trap box and the black gift ("Unfinished gift or trap = don't load it!") on maps
  with Dark Santa.
- Dark Santa round 3: tube bands and nozzle black (glass kept); comes down through the roof (`RoofBreak`: debris +
  dust, 2.5 s, same when it leaves), hesitates over the sleighs (~1 s, falling soot `Soot`) then aims along the belt
  tangent at the sleigh's current bounds; slower suck (1.6 s per gift, 0.18 s apart). Hazard toy can be crafted:
  carved = black sitting robot with red eyes (`BuildRobot`), painted = robot in the player colour (purple if shared);
  aura of purple / black motes on every stage (`AddAura`). Bots load it with `BotLoadChance` = 25 % per step done
  (rolled once, `BotRoll`). Event title DARK_SANTA ("Dark Santa is here!") over the players when he reaches the belt.
- Dark Santa round 4: blob shadow under him (`ElfSplineWalker.BlobShadow`: the indoor lights cast none); hazard
  painted before being carved = the box (Body / Panel) in the painter's colour; the hazard hops on the belt (squash on
  landing); beacon on every stage (`ElfToy.Beacon`: antenna, big red LED, strong blinking point light; the box's own
  LED is hidden); boxes land in a gap of the belt (`FreeBeltS`); 4 s minimum between boxes; one tube at a time
  (`_vacuumQueue`: the same tube goes on to the next loaded sleigh). Test `_darkSantaDesaturate` (`ElfGameGrey.cs`):
  global Volume saturation -100 while he is on stage; hazards, elves, button caps and player boards move to layer 19
  "DarkSantaColor", drawn again after post-processing by two Render Objects features of `Settings/PC_Renderer`
  (DarkSantaColorOpaque / Transparent, enabled only during the effect).
- Dark Santa round 5: "Dark Santa is here!" and the grey scene start when he reaches the 3rd point of his spline
  (`ElfSplineWalker.Progress`); after his visit the hazards left (belt, claw, sleighs) stop blinking
  (`ElfToy.StopBeacon`); thick purple trail on the thrown box (`ElfArt.Trail`). Ceremony / podium team labels ("Wrap",
  "Paint"...) hidden until a better UI. The player letter is no longer a badge over the elf: a white disc with the
  letter in the player colour in front of the jump button (`LetterBadge`). Light trail in the player colour behind the
  elves while in the air. Bin at the end of the belt scaled by ElfGame `_binScale` (1.45, x / z around its centre) so
  the falling toys no longer land on its rim. ElfIcons ignores TrailRenderers when framing.
- Dark Santa round 6: Dark Santa is now a black ghost (`Decor/Dark_Ghost`, Prefabs/DarkGhost.prefab): Creative
  Characters base skeleton (Base_Mesh.fbx, its own parts hidden) + Mascot_008 (ghost, material DarkGhost: palette
  recoloured, white -> black, black eyes -> red, slight emission) + Pants_001 + Shoe_Sneakers_009, with the
  DarkSanta.controller clips (humanoid), ElfSplineWalker on the same path, scaled to Santa's height. Only those files
  were taken from the pack (Assets/ithappy/Creative_Characters: Meshes, Materials/Color.mat, Textures/Textures.png).
  Old `Decor/Dark_Santa` kept, inactive. Player letter: white, lying flat on the front half of the button cap
  (`CapLetter`, follows the cap, stretched in depth for the low camera). The vacuum tube stays in colour in the grey
  scene.
- Dark ghost round 7: black body (base `Body`, DarkGhost_Body) and black shoes (DarkGhost_Shoes) under 80% see-through
  clothes (DarkGhost sheet: texture alpha 0.2, red eyes opaque; DarkGhost_Clothes pants alpha 0.2); `ElfGhostSmoke`
  (dark puffs around the body, world space, ElfArt.SmokeMaterial). Player letter back in the centre of the cap.
  Tube bulbs saturated red. Roof break / soot: dark smoke and red embers instead of the star sparkles. Grey scene:
  the alarm red is lost by the saturation (URP applies it after the color filter), so a second volume with green /
  blue ColorCurves (after the saturation) pulses the picture red with the alarm waves (`_redVolume`).
- Round 8: Ceremony Spots made of single points (no Elf children) = one point per character in rank order (1-screen
  map: Spot 1..3); groups (Team N / Elf N) still work (ring map). The Dark Santa event is now "le méchant" (title
  "Le méchant arrive !" / "The villain is here!", inspector headers; code names unchanged). Santa event
  (`ElfGameSanta.cs`): `Decor/Santa_Event` (Santa model, DarkSanta.controller, happy face) has an ElfSplineWalker with
  Role = Santa on `Santa Event Path` (the villain's walker has Role = Villain; events find theirs with FindWalker). At
  `_santaTime` (70 s, waits for the villain / a malfunction, and they wait for him) he walks to the belt, "Ho ho ho!"
  (sound SantaLaugh, title SANTA), drops golden gifts for `_santaDuration` (10 s) wherever a gap is free near him
  (FreeBeltS strict), while big soft golden stars fall over the belt (`_goldenStarsRate`). Golden gift
  (`ElfToy.MakeGolden`): deep gold box, gold wrap, small warm halo light, local golden star particles kept in the claw
  and the sleigh; counts 2 in Gifts and on the sleigh board once finished (the vacuum removes 2).
- Round 9: thrown boxes (villain and Santa) appear in front of the character at hand height (belly + half the held
  box), never inside the body. Claw grabbed again before its arm was back: the arm swings back fast from where it is
  (`_grabFromYaw` / `_grabFromY`) instead of jumping. 2-4 screens (gift pile on the socle): a loaded trap sends the
  tube straight down above the socle; it circles the pile once, then sucks the last PILE_VACUUM (15) gifts thrown
  (`_pileCount` goes back so the spots fill again). Ring map: `Santa_Event (1)` -> `Santa Event Path`, `DarkGhost (1)` ->
  `Villain Path` (4 points each, to be redrawn). `ElfSplineWalker.AppearFade` (on the ring ghost): hidden until the
  event, fades in in a burst of dark smoke before walking, fades out after the way back.
- Round 10: socle pile gifts bigger (ElfGame `_pileGiftScale`, 1.6: cells and layers scale with it, up to 24 layers).
  `ElfSplineWalker.AppearByTube` (ring ghost, with Appear Fade): the villain's glass tube breaks through the roof above
  the first point of his path (Villain Path: right of the spawner machine, inside the ring), widens (TubeWidth), he
  falls out of it (dark smoke, landing squash) and it goes back up; at the end he is sucked up into a tube there
  (spins, shrinks) and the tube leaves (TubeAppear / TubeVanish / TubeLeave).
- Round 11: villain by tube: "The villain is here!" (and the grey) 2 s before his tube comes down. His smoke
  (ElfGhostSmoke, DarkBurst) is purple and kept in color in the grey scene (villain walker + `ElfSplineWalker.Bursts`
  on the DarkSantaColor layer). Tube more visible: lighter purple glass (alpha 0.55, purple emission), neon purple
  rings between the black bands, purple lights inside. Malfunction: belt tiles also rock from side to side (one end
  up, the other down, out of phase) on top of the sideways sway (`_tileRestRotation`).
- Round 12: Santa intro (2-4 screens, `ElfGameSantaIntro.cs`), between the tutorial and the countdown (adds
  SantaIntroSeconds = `_santaIntroSpeech` + 4.6 s to the intro): Fireplace_pipe_001 chimney (`_chimneyPrefab`) comes
  down over the socle, one copy of the Santa (Role Santa walker) per screen drops on the socle facing its camera, seen
  only by it (beginCameraRendering toggles renderers), "Ho ho ho!" (SantaLaugh, else the villain's clip at pitch 1),
  SantaIntro.controller (WaveHello then idle); `ElfHud.SetSpeech` bubble over the belt (SANTA_HELP + gift icon) for
  `_santaIntroSpeech` s, then Santa goes back up the chimney and the bubble spins / shrinks into it.
  Round 13: chimney flipped (white end down), Santa x1.3, white smoke when he drops / goes back up (slower: 0.9 s / 1.8 s), cartoon chimney bulge (ChimneyBulge), lights other than the socle's dimmed to 25% meanwhile (DimLightsForSanta, player lights via _lightDim).
  Round 14: ceremony (2-4 screens): CeremonySanta comes down his chimney beside the socle (lights dimmed, smoke, bulge), lights back, SANTA_THANKS bubble 6 s, dances (SantaCelebrate.controller, looping Santa_Celebrate.anim) until the end. End board smaller (W 640) with a bigger score (320%).
  Round 15: 1-screen Santa intro / ceremony at scene points 'Santa Intro Spot' / 'Santa Ceremony Spot' (children of the workshop; SantaPoint). Villain = alien: DarkGhost.prefab rebuilt with Mascot_007 (Color.mat), green skin body (DarkGhost_Body), face, no gloves / pants / shoes; villain theme green (smoke, bursts, aura, trail, tube glass / neon / lights), tube bands and nozzle chrome.
  Round 16: role switch (ElfGameSwitch.cs, once at _switchTime 60 s, waits for the other events and they wait for it): belt flow ramps to 0 (_switchRamp, _flow scales belt / toys / spawn), 'Switch stations!', each screen's elves turn, crouch and jump to the next station (last -> first: big leap), stations rebuilt with ElfStation.SetMembers (scores follow the players), boards / player lights / _byTrampoline rebuilt, belt ramps back. Alien: smoke alpha 0.22, 1-screen alien arrives by tube at the single point of its path (no walk); UFO beam (green cone mesh, floor glow, spot light) while he floats down / is lifted up.
  Round 17: 1-screen Santa Intro Spot left by the spawner machine (2, 0, -4.2). Volumes from MM_SkippingRope (CordeSounds.asset): music 0.35, sfx master 0.8, Jump 0.175, Land 0.45, Join 0.3, Missed 0.6, GiftDelivered 0.15, UnfinishedLoaded 0.5, Spawn 0.45, Countdown / Go / TimeUp 0.9, Ceremony 1. 1 screen: players on steps 1-3 only (claw = bot, also with 1-2 players), the role switch skips the claw there.
  Round 18: background Santas (decor SantaIdle Santa, waiting event Santa) hidden while another Santa is on stage (SetBackgroundSantas: intro, golden event, ceremony; the decor one without smoke, hidden from the start when there is an intro and back once the intro Santa left); warm spot light on the intro / ceremony Santas (SantaSpot); FindWalker also finds a hidden waiting Santa.
  Round 19: ghost toys prefilled while loading and still until the countdown (_lineFrozen: no hitch); template GameDuration set after setup (includes Santa intro); ceremony results last 11.5 s with Santa (PodiumSeconds); crown pops in / out (TickCrown); smooth turn during the seat switch; top light + front spot on Santas (also the golden-event Santa at the belt). ElfVideoCapture (editor tool: Screen cameras -> JPG frames at fixed fps, tiled for several screens; ffmpeg to mp4). Builds: Builds/ElvesWorkshop/ElvesWorkshop.exe (productName ElvesWorkshop, no MM prefix), from a saved copy of the open GameScene.
  Round 20: spawner waits while a toy sits at its spot (thrown boxes / golden gifts no longer overlap new boxes); FreeBeltS keeps clear of the spawner and uses the belt flow; Santa top light under the chimney mouth, in front (chimney not lit).
  Round 21: elves' celebration re-applied every frame (KeepCelebrating: the Animator loses its parameters when re-enabled). 2-4 screen ceremony: one straight row across the view level with the socle centre (no elf hides another), gap for the pile, best ranks in the middle, Santa at the end of the left side; step / scale fitted to the camera width (ROW_STEP, SANTA_SLOTS, _ceremonyScale). 4-screen tests: 8 players, 2 per screen (trampoline C on screen 1); base config unchanged.
  Round 22: camera focus (ElfGameCameraFocus.cs, 2-4 screens with socle): each screen camera rises (_focusRise) and turns / dives toward Santa's intro (socle), the visible villain, the golden Santa or the vacuum over the socle, at most _focusMaxTurn (35) degrees from its game direction, blended over _focusSeconds, then back. Speech bubble spins as it shrinks.
  Round 23: Santa intro with 2-3 screens: a camera whose neighbour quarter of the ring is free watches from there (IntroCamOffset, +-quarter of the ring path), travels there at the intro start (IntroCamTravel 1.6 s) and back sideways along the ring when Santa leaves (2.8 s); each intro Santa faces that spot. Cameras without a free neighbour keep the focus turn.
  Round 24: 2 screens on the ring (ElfGameOpposite.cs, _oppositeLines): lines face to face (screen 2 on the 3rd quarter: Quarter(), ScreenOf, _endX), teams: screen 1 carve x2 + paint, screen 2 paint + wrap x2 + claw bot (one Paint team over both screens, lanes); belt speeds up x_gapSpeed (4) in the empty quarters (SpeedMult). Ring cameras centre on the players' machines (a bot-only claw is left out). Intro free-quarter offset uses the quarters.
  Round 25: ring golden event (ElfGameSantaChimney.cs): no Santa spline / waiting Santa on the ring; the chimney comes down over the socle, one upside-down Santa per camera leans out to the chest, waves (SantaIntro.controller) and goes back in; golden gifts fly from the chimney (bulge + smoke each) in an arc with a golden trail to the belt start (_goldenFlight 1.8 s, _goldenFlightScale 1.8) for _santaDuration; cameras focus on the chimney (_chimneyFocus).

  Round 26 (2026-12-01): 2 screens with uneven players (4 + 3, 3 + 4, 4 + 4...), ring opposite lines: 4+3 = screen 1 carve x2 + paint x2, screen 2 paint + wrap x2 + claw bot (the one Paint team has 3 machines). Toys now carry Kind = spawn rank % 60 (ElfToy.KINDS) and a machine of a team with N machines owns the toys with Kind % N == its lane (ElfStation.OwnsKind): before, Kind was 0 / 1, so a 3rd machine of a team (3 Paint, 3 Wrap...) owned nothing and never worked unless its teammates were away. Role switch with uneven screens: the bigger team is spread over fewer machines (2 players share a machine) and one machine of the other screen stays bot-run (by design, Spread). Test options of a build (ElfGameTest.cs): -elfTiled, -elfAutoplay, -elfShots <folder> [seconds] (+ config via -config <Base64>, InputMethod 1). Build: Unity 6000.3.9f1 has no IL2CPP module here: Mono build (project backend unchanged).  Round 27 (2026-12-01): displays from the config (template 5.4.16, lock 2c6e7de): ElfGame.BuildViews activates the screens with PleyoConfigDisplays.ActivateUsedDisplays (never a monitor or touch screen without a player in the config) and UseRealDisplays only counts displays the config uses (without UseMultiScreen: tiled in the main window). The template loading shows on every used display (log lines [PleyoDisplays]).
  Round 28 (2026-12-01): panoramic end scene. With N screens the SantaFlight scene is ONE continuous view: all screen cameras sit at the flight camera pose and screen k of N gets an off-axis projection (ElfGameFlight.UpdateSantaFlight: Matrix4x4.Perspective with m02 = 2 * (k - (N-1)/2), reset at the end), so every depth lines up across the seams (same sky, horizon, fog, lights; the vignette is switched off during the flight, SetVignettes). ElfSantaFlight.Configure(N, aspect), called when the scene is loaded (before its lights are put off): copies of Houses / Decor / String Lights / SnowMound* repeated sideways by the width of the houses + VillageGap (copies of the existing assets, the chimneys of the copies get gifts), Hills copied from 3 screens, Ground and Snow widened, path x stretched to enter just off the left of screen 1 and leave just off the right of screen N (same margins as with 1 screen), no camera lean when N > 1. Duration: speed over the houses = 1-screen speed * (1 + SpeedPerExtraScreen * (N-1)): 7.0 / 8.9 / 10.0 / 10.7 s for 1 / 2 / 3 / 4 screens. Rectilinear projection: the outer screens of 3-4 look stretched at their outer edge (inherent to a flat continuous view). Screens are taken in config order left to right. Test: -elfEnd <seconds> (ends the play), log line "ElfFlight: start screens=N duration=...", captures with -elfTiled -elfAutoplay -elfShots <folder> 1.25 (tiles = screens, stitch them side by side). Version 0.1.7.
