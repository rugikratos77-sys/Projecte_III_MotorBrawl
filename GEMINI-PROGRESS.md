# MotorBrawl Development Progress (`features/gemini-2026-12-04`)

## Step 0: Upgrade Project to Unity 2022.3.62f3

### What Changed
- Upgraded project from Unity **2020.3.14f1** to **2022.3.62f3 LTS** (Apple Silicon) via headless `-accept-apiupdate` re-import.
- Updated `Projecte_III/Packages/manifest.json` to Unity 2022.3.62f3 verified package versions:
  - `com.unity.render-pipelines.universal`: `10.5.1` -> `14.0.12`
  - `com.unity.shadergraph`: added explicitly at `14.0.12`
  - `com.unity.inputsystem`: `1.0.2` -> `1.14.0` (auto-regenerated `QuadControls.cs`)
  - `com.unity.test-framework`: `1.1.27` -> `1.1.33`
  - `com.unity.textmeshpro`: `3.0.6` -> `3.0.7`
  - `com.unity.timeline`: `1.4.8` -> `1.7.7`
  - `com.unity.collab-proxy`: `1.5.7` -> `2.7.1`
  - `com.unity.ide.visualstudio`: `2.0.9` -> `2.0.22`, `com.unity.ide.vscode`: `1.2.3` -> `1.2.5`
  - Removed obsolete preview toolchain `com.unity.toolchain.win-x86_64-linux-x86_64` (`0.1.21-preview`).
- URP 14 upgrade & material audit (`BuildScript.AuditProject`):
  - Active renderer `Assets/Renderer/ToonShader.asset` auto-upgraded to URP 14 `UniversalRendererData` (`m_AssetVersion: 2`), and `Assets/UniversalRenderPipelineGlobalSettings.asset` was generated.
  - Audited all **162 materials**: **0 broken**, **0 Built-in/Legacy**.
  - Noted 68 pre-existing missing script references on inactive legacy `UI/ListsSet/Garage_Lists 1..4` objects in `Current Building Scene.unity` (left untouched per no-delete rule).
- Runtime compatibility fixes for Unity 2022.3 / Input System 1.14 / Apple Silicon macOS:
  - `GlobalMenuInputs.cs`: initialized all 8 `KeyData` fields safely and guarded `Inited()` with `controlData.Length > 0` to prevent frame-1 `NullReferenceException` / `IndexOutOfRangeException`.
  - `SettingsMenuScript.cs`: fixed `Update()` guard to `if (inputs == null) return;`.
  - `InputSystem.cs`, `CameraScript.cs`, `ParticleController.cs`: initialized `QuadControls` in `Awake()` (for `InputSystem`) and added `OnDestroy()` `Disable()` + `Dispose()` cleanup required by Input System 1.14.
  - `Parsec/GameManager.cs`: added `CheckParsecNativeAvailable()` runtime guard so the x86_64-only `parsec.bundle` does not crash `Current Building Scene` on Apple Silicon ARM64 (Parsec remains functional on x86_64/Windows).
- Added `Assets/Editor/BuildScript.cs` (`BuildScript.BuildMacOS`, `BuildScript.AuditProject`) and Unity Test Framework suites under `Assets/Tests/EditMode/` and `Assets/Tests/PlayMode/`.

### Behaviour / Visual Notes
- Parsec native hosting is unavailable when running natively on Apple Silicon ARM64 because the bundled `parsec.bundle` is x86_64-only; local play works cleanly, and standalone online multiplayer will be added in Step 5.
- Pre-existing `Main Camera` setup in `Current Building Scene` and `ProceduralMapSceneTest` has `ParsecStreamFull` (`OnAudioFilterRead`) alongside both `AudioListener` and `AudioSource`, emitting a non-fatal Unity audio warning on load.

### How to Test
- Open the project in Unity `2022.3.62f3` or launch `~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`.
- Navigate `Menu` -> `Play` -> `Current Building Scene` -> join/ready -> `ProceduralMapSceneTest` Deathmatch round.

### Verification Results
- Headless compile check: **0 compile errors** (`error CS` count = 0).
- EditMode tests (`Assets/Tests/EditMode`): **2/2 passed** (`BuildSettings_HasExpectedEnabledScenes`, `RenderPipeline_IsUniversalRenderPipeline_AndAllMaterialsValid`).
- PlayMode tests (`Assets/Tests/PlayMode`): **2/2 passed** (`MenuScene_LoadsWithCoreMenuComponents`, `DeathmatchRound_FullFlowAndExistingItemsWork`).
- macOS Universal (`x86_64` + `arm64`) build: **Succeeded** (0 errors) at `~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`; verified app launches and runs cleanly.

---

## Feature 1: Hot Potato Game Mode

### What Was Built
- **`MotorBrawl.Core` (`Assets/scripts/Core/`)**:
  - `GameModeConfig.cs`: persistent `PlayerPrefs`-backed match configuration (`MatchMode.Deathmatch` / `MatchMode.HotPotato`, `HotPotatoExplosionRule.EliminateHolder` / `HotPotatoExplosionRule.LoseLife`, bomb duration `10s / 15s / 20s`, pass cooldown `0.75s`).
  - `HotPotatoEngine.cs`: deterministic rule engine handling random bomb assignment, symmetric car-collision bomb transfer with bounce-back cooldown, fall-respawn retention (infinite respawns without dropping the bomb), detonation under either rule, automatic next-bomb start, and last-player-standing winner detection.
- **Hot Potato Runtime & UI (`Assets/scripts/HotPotato/`)**:
  - `MainMenuModeSelectorUI.cs`: interactive Game Mode panel on `Menu` (mouse click or Left/Right on `Play` toggles `Deathmatch` <-> `Hot Potato`; when Hot Potato is selected, exposes `On Boom: Eliminate Holder / Lose 1 Life` and `Bomb Timer: 10s / 15s / 20s` buttons) plus a compact mode pill at top-center of `Current Building Scene`.
  - `HotPotatoManager.cs`: auto-bootstrapped via `HotPotatoBootstrap.cs` when entering `ProceduralMapSceneTest` in Hot Potato mode; sets `infiniteLifes = true` on vehicles so falling off the map gives infinite respawns while keeping the bomb, drives top-center HUD banner + progress bar + urgent 3-second countdown beeps, handles bomb explosions (SFX + burst + upward launch + HUD life sync + elimination), and integrates cleanly with `RoundManager`.
  - `HotPotatoBombVisual.cs`: stylized 3D bomb mounted above the holder's car (`vehicleChasis`) with pulsing body, glowing fuse spark, danger halo ring (cyan flash during pass cooldown), billboarded world-space countdown label, and explosion particle burst.
- **Integrations**:
  - `VehicleTriggerAndCollisionEvents.cs`: notifies `HotPotatoManager` on player-vs-player collisions (including during Gravity Chaos chain collisions) and on fall respawns.
  - `PlayersHUD.cs`: updated `UpdateLifes` to safely update all heart icons across multi-life drops (e.g., 3 -> 0 in Eliminate Holder mode).
  - `IA.cs`: AI bots holding the bomb actively chase the nearest rival; non-holders evade nearby bomb holders.
  - `PlayerData.cs` / `PlayersManager.cs`: added `OnDestroy` unsubscription from `SceneManager.sceneLoaded`.

### How to Test in Game
1. Launch the game (`Menu` scene). In the bottom-right **GAME MODE** panel, click `< DEATHMATCH >` (or press Left/Right while Play is focused) to switch to `< HOT POTATO >`.
2. Optionally toggle **On Boom: Eliminate Holder** / **Lose 1 Life (3 Lives)** and **Bomb Timer** (`10s / 15s / 20s`).
3. Click **Play**, join/ready in `Current Building Scene` (remaining slots fill with CPU bots), and start the match.
4. Confirm: a 3D bomb with countdown timer appears on a random car and in the top HUD banner; ramming another car passes the bomb (with a brief cyan cooldown aura preventing instant bounce-back); falling off the map respawns the car still holding the bomb without losing lives; when the timer reaches 0, the holder explodes (eliminated or -1 life per setting) and a new bomb starts until one winner remains.

### Verification Results
- Headless compile check: **0 compile errors**.
- EditMode tests: **6/6 passed** (added 4 Hot Potato engine tests: passing + cooldown, fall retention, EliminateHolder flow, LoseLife flow).
- PlayMode tests: **4/4 passed** (added `MainMenu_HasModeSelectorAndSwitchesToHotPotato` and `HotPotatoArena_PassCooldown_FallKeepsBomb_AndDetonationEliminates`).
- macOS build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors).

---

## Feature 2: Two New Items (Shockwave & Gravity Chaos)

### What Was Built
- **Pure Physics & State Logic (`Assets/scripts/Core/`)**:
  - `ShockwaveCalculator.cs`: distance-falloff radial velocity calculator (`ComputeFalloff`, `ComputePushVelocity`) ensuring closer rivals receive strictly stronger knockback while targets outside radius receive zero push.
  - `GravityChaosEngine.cs`: 2-second singularity pull state machine (`Idle` -> `Pulling` -> `Exploded`), swirling inward pull velocity calculator (`ComputePullVelocity`), and randomized 3D launch velocity generator (`ComputeRandomLaunchVelocities`).
- **Custom URP 14 Distortion Shaders (`Assets/Resources/Shaders/`)**:
  - `MotorBrawl_ShockwaveDistortion.shader` (`MotorBrawl/URP/ShockwaveDistortion`): transparent URP shader sampling `_CameraOpaqueTexture` (`SampleSceneColor`) with an expanding radial shockwave ring, ripple refraction, and cyan electric Fresnel crest.
  - `MotorBrawl_BlackHoleDistortion.shader` (`MotorBrawl/URP/BlackHoleDistortion`): transparent URP shader rendering a pitch-black event horizon, swirling gravitational lensing via `_CameraOpaqueTexture`, and a glowing violet-orange accretion photon ring.
- **Modifier Behaviours & Box/HUD Integration**:
  - `Assets/scripts/Modifiers/ShockwaveModifier.cs`: radial blast around the car pushing all nearby rivals (ignoring self) with brief knockback lock so `SpeedRegulation` doesn't cancel knockback, plus animated URP distortion dome and 64-particle electric ring burst.
  - `Assets/scripts/Modifiers/GravityChaosModifier.cs`: spawns `GravityChaosSingularity` pulling **all active cars on the map (activator included)** toward one point for 2.0 seconds (allowing natural chain collisions and Hot Potato bomb swaps via `OnCollisionEnter`), with inward-sucked vortex particles, then detonates launching all cars in random directions.
  - Plugged both `SHOCKWAVE` and `GRAVITY_CHAOS` into `RandomModifierGet.ModifierTypes`, `Modifiers_Data.asset`, and `PlayersHUD.cs` (auto-loading generated 256×256 HUD icons `Shockwave_Icon.png` and `GravityChaos_Icon.png` from `Assets/Resources/Sprites/UIImages/`).

### How to Test in Game
1. Start any match (Deathmatch or Hot Potato) and drive through pickup modifier boxes.
2. Roll **Shockwave** (electric cyan ring icon) or **Gravity Chaos** (purple black-hole icon) — or trigger via Inspector ContextMenu (`SetShockwaveModifier` / `SetGravityChaosModifier`).
3. Press any item-fire key/arrow to activate:
   - **Shockwave**: watch the expanding refractive dome + energy burst push nearby cars outward (closer cars fly much harder).
   - **Gravity Chaos**: watch the lensing black hole suck particles and every car (yours included) into the center for 2 seconds (clashing cars swap the bomb in Hot Potato), then explode launching everyone in random directions.

### Verification Results
- Headless compile & shader check: **0 compile errors**, **0 shader errors**.
- EditMode tests: **8/8 passed** (added `Shockwave_ForceFallsOffMonotonicallyWithDistance`, `GravityChaos_PullsTowardCenterForTwoSeconds_ThenExplodesWithRandomLaunches`).
- PlayMode tests: **7/7 passed** (added `ShockwaveModifier_PushesCloserRivalHarderThanFartherRival`, `GravityChaosModifier_PullsAllCarsThenExplodesAndLaunches`, `ArenaBoxSystem_IncludesShockwaveAndGravityChaosIconsAndActivation`).
- macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors, 10.6s).

---

## Feature 3: Cosmetics — Unlockable Hats

### What Was Built
- **Core Catalog & Persistent JSON Save (`Assets/scripts/Core/CosmeticHats.cs`)**:
  - 7 hat definitions (`No Hat`, `Traffic Cone` [default], `Top Hat` [1 match], `Viking Helmet` [3 eliminations], `Propeller Cap` [3 matches], `Royal Crown` [1 win], `Champion Halo` [3 wins]).
  - `CosmeticProgressStore`: evaluates unlock thresholds, prevents equipping locked hats, persists stats and per-player equipped hats locally as JSON at `Application.persistentDataPath/motorbrawl_cosmetics.json` (with custom-path constructor for isolated tests).
- **3D Primitive Hats & Car Mounting (`Assets/scripts/Cosmetics/CarHatAttachment.cs`)**:
  - Builds all 6 procedural 3D hats from Unity primitives with zero colliders (Traffic Cone with reflective stripe, Top Hat with crimson ribbon, Viking Helmet with curved ivory horns, Propeller Cap with speed-reactive spinning blades, Royal Crown with jewel spires, levitating animated Champion Halo).
  - Mounts cleanly to `vehicleChasis/CosmeticHatMount` (`y = 1.38`), sitting neatly below the Hot Potato bomb (`y = 2.25`).
- **Lobby Hat Picker & Progression Tracking (`Assets/scripts/Cosmetics/`)**:
  - `HatPickerLobbyUI.cs`: auto-bootstrapped in `Current Building Scene` with 4 quadrant `< P# Hat: Name >` selectors (live preview on each player's car), a bottom stats footer (`Matches | Wins | KOs | Hats`), and a **HATS & UNLOCKS** modal listing unlock criteria and live progress.
  - `CosmeticProgressionTracker.cs`: hooks into `RoundManager.OnRoundFinished` and `VehicleTriggerAndCollisionEvents.OnPlayerEliminated` (including Hot Potato eliminations) to record stats, save unlocks, and pop a `"NEW HAT UNLOCKED: ..."` celebration toast.

### How to Test in Game
1. Enter `Current Building Scene` (player/color selection screen).
2. Use the `<` / `>` hat buttons in any player quadrant to switch between `No Hat` and `Traffic Cone` and see it immediately appear on the car roof.
3. Click **HATS & UNLOCKS** in the bottom bar to view all 7 hats and unlock thresholds.
4. Play a match (win or get eliminations); watch the unlock toast appear and return to `Current Building Scene` (even after restarting the game) to equip newly unlocked hats (`Top Hat`, `Royal Crown`, `Viking Helmet`, etc.).

### Verification Results
- Headless compile check: **0 compile errors**.
- EditMode tests: **10/10 passed** (added `HatUnlockThresholds_MatchesWinsAndEliminationsUnlockCorrectHats`, `CosmeticProgress_PersistsToJsonAndReloadsCleanly`).
- PlayMode tests: **8/8 passed** (added `LobbyHatPicker_EquipsAndAttaches3DHatOntoCarAcrossArenaTransition`).
- macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors, 4.95s).

---

## Feature 4: Better Visuals with URP Shaders & Post-Processing

### What Was Built
- **Custom URP 14 Shaders (`Assets/Resources/Shaders/`)**:
  - `MotorBrawl_CarToonOutline.shader` (`MotorBrawl/URP/CarToonOutline`): 3-step cel-shaded toon car shader with crisp cartoon specular patch, warm Fresnel rim light, lightweight inverted-hull ink outline (`SRPDefaultUnlit` pass), and URP ShadowCaster pass.
  - `MotorBrawl_ItemBoxGlow.shader` (`MotorBrawl/URP/ItemBoxGlow`): holographic translucent pickup box shader with glowing Fresnel silhouette, crisp neon UV border frame, and scrolling energy scanlines.
  - Plus `MotorBrawl_ShockwaveDistortion.shader` and `MotorBrawl_BlackHoleDistortion.shader` built in Feature 2 (all 4 verified with zero shader compile errors).
- **Visual Polish Runtime (`Assets/scripts/Visuals/`)**:
  - `CarToonStylizer.cs`: upgrades player vehicle materials to `MotorBrawl/URP/CarToonOutline` while preserving exact `Cars_*` material names (keeping `UseGradientMaterials` / `PlayersHUD` colors intact) and caching generated materials so zero allocations happen per frame.
  - `VisualPolishManager.cs` & `VisualPolishBootstrap.cs`: enables URP post-processing on scene cameras and spawns a lightweight global URP `Volume` (fast-mode Bloom `threshold=0.95, intensity=0.42`, ACES Tonemapping, subtle ColorAdjustments contrast/saturation, subtle Vignette) tuned for smooth 4-player local performance. Press **`F8`** in-game to toggle enhanced visuals on/off.
- **Performance Fix (`BoxModifierScript.cs`)**:
  - Replaced `BoxModifierScript`'s per-frame `new Material(mesh.material)` allocation leak with a single cached `ItemBoxGlow` material instance destroyed cleanly in `OnDestroy()`.

### How to Test in Game
1. Launch `Menu`, enter `Current Building Scene`, and start a match in `ProceduralMapSceneTest`.
2. Observe the comic-book ink outlines + 3-band cel shading + rim highlights on all 4 cars, the glowing holographic pickup boxes, ACES + subtle Bloom lighting, and the refractive Shockwave / Black Hole effects.
3. Press **`F8`** at any time to toggle enhanced visuals (toon outlines + post-processing) off and on to compare.

### Verification Results
- Headless compile & shader check: **0 compile errors**, **0 shader errors** across all 4 custom URP shaders (`ShaderUtil.ShaderHasError == false`).
- EditMode tests: **14/14 passed** (added 4 parameterized URP shader validation tests).
- PlayMode tests: **9/9 passed** (added `VisualPolish_AppliesUrpPostProcessingAndToonOutlineToCarsPreservingMaterialNames`).
- macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors, 12.4s).

---

## Feature 5: Standalone Online Multiplayer (Independent of Parsec)

### Packages Added (Free Official Unity Registry, Verified for 2022.3.62f3)
- `com.unity.netcode.gameobjects`: `1.12.0`
- `com.unity.transport`: `1.5.0`

### What Was Built
- **Protocol, Discovery & Serialization (`Assets/scripts/Core/OnlineProtocol.cs`)**:
  - `LanDiscoveryProtocol` (`MBRAWL1|...` beacon encoder/decoder with delimiter sanitization) & `ServerListRegistry` (endpoint upsert/deduplication and stale-entry expiry).
  - `OnlineLobbyState` (4-slot room state, match mode, Hot Potato settings, hats, ready states) and compact binary packets (`OnlineInputPacket`, `OnlineWorldSnapshot`, `OnlineItemEventPacket`).
- **UDP LAN Discovery (`Assets/scripts/Online/LanDiscoveryService.cs`)**:
  - Real `UdpClient` LAN broadcast advertiser & background listener on port `47777` (also sends to `127.0.0.1` so two instances on the same Mac discover each other immediately).
- **Netcode Session & Match Sync (`Assets/scripts/Online/`)**:
  - `OnlineMultiplayerManager.cs`: `DontDestroyOnLoad` controller wrapping Unity's `NetworkManager` + `UnityTransport` (`StartHost`, `StartClient`, `Disconnect`, `HostStartMatch`), lobby sync via NGO `CustomMessagingManager`, and coordinated `Current Building Scene` -> `ProceduralMapSceneTest` arena launch.
  - `OnlineMatchSync.cs`: host-authoritative 30 Hz gameplay bridge — remote clients stream inputs (`WASD` + arrow item keys) into the Host's remote-input vehicle pipeline (`PlayerInputs.parsecP`), Host broadcasts 30 Hz world snapshots (positions, rotations, lives, hats, Hot Potato bomb holder/timer, winner) plus reliable Shockwave / Gravity Chaos FX triggers, and clients smoothly interpolate vehicles (`isKinematic = true`).
  - `OnlineMenuUI.cs` & `OnlineMultiplayerBootstrap.cs`:
    - Main Menu **ONLINE MULTIPLAYER** button alongside Local **Play**, opening the full Server Browser & Connection modal (**Host Game** with LAN IP readout, auto-refreshing **LAN Server List** with one-click **JOIN**, **Direct IP Connect**, and **Connected Room Lobby** with hat selection, ready toggle, mode switcher, and **START MATCH**).
    - Also surfaces a quick **ONLINE (LAN / DIRECT IP)** button in `Current Building Scene` while preserving the existing Parsec path intact/switchable.

### How to Test in Game
1. Launch `~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app` (you can run two copies on the same Mac mini or across two machines on LAN).
2. Local play still works identically via **Play**.
3. Click **ONLINE MULTIPLAYER** on the Main Menu:
   - Instance A: choose a Room Name and mode (`Deathmatch` or `Hot Potato`), click **HOST GAME**.
   - Instance B: see Instance A appear automatically in **LAN SERVER LIST** and click **JOIN** (or enter Host IP / `127.0.0.1` + port `7777` under **DIRECT IP CONNECT** and click **CONNECT BY IP**).
   - Both instances can pick hats and toggle ready; Host clicks **START MATCH** to launch the synchronized match (remaining slots fill with CPU bots).

### Verification Results
- Headless compile & shader check: **0 compile errors**, **0 shader errors**.
- EditMode tests: **18/18 passed** (added 4 Online protocol, LAN discovery, lobby state, and binary packet round-trip tests).
- PlayMode tests: **11/11 passed** (added `MainMenu_HasOnlineMultiplayerUI_AndCanOpenServerBrowser` and `OnlineHost_StartsViaNetcode_DiscoversOverLanLoopback_AndDisconnectsCleanly`).
- macOS Universal (`x86_64` + `arm64`) build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors, 13.8s); verified standalone app startup cleanly.

---

## Next Optional Step (Proposed Plan — Awaiting Confirmation): Feature 6 Level Editor
1. **Level Schema (`MotorBrawl.Core/CustomLevelData.cs`)**: JSON-serializable tile/piece list (road segments, boost pads, modifier box spawners, hazard obstacles, 4 spawn points, arena bounds, metadata: title, author, version).
2. **In-Game Level Editor Scene/Overlay (`Assets/scripts/LevelEditor/`)**: top-down/angled free camera, grid snapping, piece palette (road tiles, jumps, boost pads, oil/puddle/barrel hazards, item boxes, spawn markers), rotate/delete/undo, instant **Playtest** in Deathmatch or Hot Potato, and local JSON save/load.
3. **Online Upload/Download**: configurable HTTP REST endpoint client (`UnityWebRequest` with JSON upload/list/download + local folder export/import fallback so sharing works even without a hosted backend, plus a lightweight optional self-hosted/free-tier relay API spec).

---

## Live Playtest Bugfix: Controllers Across Scenes & Procedural Road / Camera Freeze

### Root Causes Found (from `Player-prev.log`)
1. **Controllers stopped working after leaving Menu**:
   - `InputSystem.controls` is `static`, and `InputSystem.OnDestroy()` was disposing it when the previous scene unloaded (`Menu` -> `Current Building Scene` -> `ProceduralMapSceneTest`), killing all controller and keyboard input.
   - `PlayerInputs` (inside `DontDestroyOnLoad` `PlayersManager`) kept a stale reference to the destroyed `Current Building Scene` `InputSystem`.
   - `InputSystem.GetActiveControllerData()` hardcoded `deviceId == 1` (Keyboard) and `deviceId == 2` (Mouse), which misclassifies/drops gamepads on macOS + Input System 1.14 when device IDs shift.
2. **Camera stopped and broke the game**:
   - `NavMesh-StartRoad.asset` was baked in Unity `2020.3.14f1`, logging `Failed to create agent because there is no valid NavMesh` on Unity `2022.3.62f3`.
   - `GenerateNewTile.CalculateNewTile()` threw `NullReferenceException` when calling `navMesh.UpdateNavMesh(navMesh.navMeshData)` on the first tile trigger, aborting road spawning and halting `CameraNavFollowScript`.

### Fixes Implemented
- `InputSystem.cs`: reference-counted `activeInstances` so `static QuadControls` is only disposed when the last instance unloads, added `EnsureControls()` guards everywhere, replaced hardcoded `deviceId == 1/2` checks with proper `Keyboard`/`Mouse`/`Gamepad` type detection, deduplicated devices, and allowed joining with Gamepad Start / South (A/Cross) / RT.
- `PlayerInputs.cs` & `GlobalMenuInputs.cs`: re-acquire `InputSystem` automatically across scene loads and refresh controller list on hot-plug (`InputSystem.onDeviceChange`).
- `GenerateNewTile.cs` & `SpawnTileWithCollider.cs`: rebuild runtime Unity 2022.3 `NavMesh` on scene start, fix `GetNewRoad` boundary condition + recursive `NewSpawn` lookup, run tile coroutines on `GenerateNewTile` itself, and guard `UpdateNavMesh` with `BuildNavMesh()` fallback.
- `CameraNavFollowScript.cs`: re-bind `NavMeshAgent` after NavMesh rebuild (`EnsureAgentOnNavMesh`), check horizontal XZ checkpoint distance (`< 1.5m`) so height offsets never stall checkpoints, skip eliminated players in speed calculation, and fall back to smooth checkpoint following if the NavMesh is mid-rebuild.
- `PlayerVehicleScript.cs`: commented out per-frame `Debug.Log` spam that was writing ~4 MB/min to `Player.log`.

### Verification Results
- EditMode tests: **18/18 passed**.
- PlayMode tests: **13/13 passed** (added `Controllers_SurviveSceneTransitions_AndGamepadJoinsAndDrives` and `ProceduralRoadAndCamera_NavMeshRebuildsAndSpawnsFiveTilesWithoutStopping`).
- macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors, 6.8s).

---

## macOS Xbox Series X|S USB Controller Fix (`GameController.framework` Bridge)

### Root Cause
- On modern macOS, Apple's DriverKit driver (`com.apple.gamecontroller.driver.XboxGamepad`) claims USB-C Xbox Series X|S controllers (`0x045E / 0x0B12`, product `"Controller"`) and exposes them through `GameController.framework` (`GCController`) rather than standard HID layouts recognized by Unity 2022.3's `IOHIDManager` backend (which reported 0 gamepads).

### Fix
- Added a tiny open-source Objective-C native macOS plugin (`Assets/scripts/Misc/Inputs/Native/MotorBrawlGCBridge.m`) compiled as a Universal (`arm64` + `x86_64`) dylib at `Assets/Plugins/macOS/libMotorBrawlGCBridge.dylib`.
- Added `Assets/scripts/Misc/Inputs/MacOSGameControllerBridge.cs` which polls `GCController.controllers()` on `InputSystem.onBeforeUpdate` and injects live sticks, triggers, bumpers, D-pad, face buttons, and Start/Select into Unity Input System as full `Gamepad` devices (deduplicating against any native Unity gamepads).
- Verified live inside `MotorBrawl.app`: `[MacOSGameControllerBridge] Bridged macOS GameController #0 ('Controller') as Unity Gamepad (deviceId=5)` + 18/18 EditMode and 13/13 PlayMode tests passing.

---

## Live Playtest Bugfix: Procedural Road / Camera Stop, TutorialWindow Gamepad Dismiss & Item NREs

### Root Causes Found
1. **NavMesh-dependent camera movement & missed road triggers**:
   - `CameraNavFollowScript` relied on `NavMeshAgent` over Unity 2020-baked `NavMesh-StartRoad.asset` + `Void_*` road tiles containing road holes, and road generation depended on a `SpawnTileWithCollider` trigger that could miss or fail mid-turn, halting the camera and stopping road spawning.
   - `CameraNavFollowScript` was the sole user of `NavMeshAgent` in the project.
2. **TutorialWindow froze game on controller-only play**:
   - `TutorialWindow.cs` ramped `Time.timeScale` down to `0.000001f` at match start and only checked legacy `Input.anyKey`, so pressing buttons on an Xbox controller (bridged via Unity's New Input System) could not dismiss the tutorial overlay.
3. **Runtime NREs in `Player.log`**:
   - `RandomModifierGet.FixedUpdate()` threw `NullReferenceException` when pressing item/face buttons while holding `ModifierTypes.NONE` or when HUD references were absent (`74x` in live playtest).
   - `VehicleTriggerAndCollisionEvents.Update()` threw `NullReferenceException` if a car fell/exited camera while `HUD` was hidden (e.g. during round transition or tutorial).

### Fixes Implemented
- `CameraNavFollowScript.cs`: disabled `NavMeshAgent` in `Awake()`/`Start()`, drove `Target` smoothly along ordered road centerline checkpoints with look-ahead curve smoothing, and added distance-based proactive look-ahead spawning (`EnsureRoadAhead()` keeping `>= 110m` / ~3 tiles spawned ahead regardless of straight 2-checkpoint vs turn 24–29-checkpoint tiles).
- `GenerateNewTile.cs`, `RoadData.cs`, `SpawnTileWithCollider.cs`: replaced fragile async coroutine/NavMesh rebuilds with synchronous `SpawnNextTileImmediate()`, removed unused `using UnityEditor;`, pre-spawned 2 tiles on start, normalized `RoadData.spawnRates` lazily in `Awake()`/`GetRoadType()`, safely retired old tiles only after camera is `>= 85m` past (`tilesMargin = 5`), and disabled legacy trigger double-spawning.
- `TutorialWindow.cs`: added Input System gamepad/keyboard/mouse button checks (`Gamepad.all`) so any controller button dismisses the tutorial overlay and restores `Time.timeScale = 1`.
- `RandomModifierGet.cs`, `PlayersHUD.cs`, `VehicleTriggerAndCollisionEvents.cs`: added defensive null guards for `NONE` modifiers, HUD lookup, decal cleanup, and audio playback.
- `CameraAndControllerRegressionTests.cs`: upgraded `ProceduralRoadAndCamera_NavMeshRebuildsAndSpawnsFiveTilesWithoutStopping` to a 30-window continuous endurance check verifying automatic multi-tile road spawning, zero stalls, zero checkpoint teleports, and `> 40m` look-ahead every step.

### Verification Results
- EditMode tests: **18/18 passed** (0.09s).
- PlayMode tests: **13/13 passed** (8.80s, 0 compile errors, 0 unexpected runtime exceptions).
- macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors).

---

## Balance Adjustment: Gravity Chaos (Black Hole)
- **Activator immunity**: `GravityChaosModifier` now excludes the activating car from pull, control lock, and explosion launch, spawning the singularity centered on rival cars (or ahead of the caster).
- **Much shorter, balanced duration & forces**: `GravityChaosEngine.DefaultPullDuration` shortened from `2.0s` to `0.65s`, post-detonation lock reduced from `0.65s` to `0.20s`, pull speed tuned (`24 -> 18`), and launch speeds moderated (`24-38 -> 13-21` horizontal, `9-16 -> 4-7.5` upward) so it disrupts rivals crisply without wiping the whole pack off the moving road.
- Updated EditMode & PlayMode tests (`NewItemsEditModeTests`, `NewItemsPlayModeTests`) to enforce brief duration and activator immunity.

---

## Live Playtest Bugfix: First-Spawn Car Pose (Unity 2022 PhysX) & Duplicate Controller on Round Finish
- **First-spawn placement restored** (`InitPlayerManager.cs`, `PlayerData.cs`, `DeathScript.cs`):
  - Root cause: in Unity 2022.3 (`Physics.autoSyncTransforms == false`), `InitPlayerManager.SetInitPoses()` updated `Transform` without syncing `Rigidbody.position`/`Rigidbody.rotation` or calling `Physics.SyncTransforms()`, causing PhysX to snap all 4 cars back to their backwards (180°), crooked lobby poses on the first physics tick.
  - Fix: sync `Rigidbody.position`/`rotation`, zero linear/angular velocity, reset child local transforms + wheels root, and call `Physics.SyncTransforms()` in `PlayerData.OnSceneLoaded`, `InitPlayerManager.SetInitPoses`, and `DeathScript` respawns. Verified visually via rendered frame capture and automated assertion (`FirstSpawn_PlacesAllFourCarsAtOriginalGridPositionsFacingForward`).
- **Duplicate controller on round finish fixed** (`InputSystem.cs`, `PlayerInputs.cs`):
  - Root cause: unjoined CPU slots polled `GetActiveControllerData()` mid-race against `ProceduralMapSceneTest`'s fresh `InputSystem` (empty `activatedControllers`), claiming Player 0's active gamepad and saving a duplicate `PlayerInputData1 = 5` in `PlayerPrefs`, which then auto-spawned Player 2 with the same controller when returning to the lobby after a round.
  - Fix: restrict local device claiming strictly to the lobby (`Current Building Scene`, non-AI slots), add cross-scene `IsDeviceAlreadyClaimed(deviceId)` checking both `activatedControllers` and persisted `PlayersManager` `PlayerInputs`, reject duplicate `GetControllerData()` lookups, and auto-clear stale duplicate `PlayerPrefs` entries. Verified by `FinishRound_RestartToLobby_DoesNotDuplicateSameControllerToSecondPlayer`.

---

## Balance & Smart CPU AI Upgrade: Nerfed Shockwave + Smarter Bots
- **Shockwave ("expansive wave") nerfed** (`ShockwaveCalculator.cs`, `ShockwaveModifier.cs`):
  - Radius reduced by >50%: `16m -> 7.5m` (close-range tactical blast instead of covering the entire road width).
  - Push speeds and knockback duration moderated (`maxPush 34 -> 22`, `minPush 8 -> 5`, `upward 8 -> 4.5`, `knockbackOverrideTime 0.55s -> 0.35s`) and visual ring/particles matched to the tighter `7.5m` reach.
- **Much Smarter CPU AI** (`SmartAiPlanner.cs`, `IA.cs`, `CameraNavFollowScript.GetLookAheadPoint`):
  - **Curve anticipation**: CPUs follow upcoming procedural road checkpoints (`GetLookAheadPoint`) instead of staring solely at `Target`, smoothing throttle in sharp turns and spreading across lanes naturally.
  - **Void-hole, edge, obstacle & hazard avoidance**: 5-angle multi-depth zero-GC physics probes detect `VoidObstacle` holes, missing road edges, solid walls/obstacles, and `Oil`/`Painting`/`Sand`/explosions, steering cleanly into safe open lanes.
  - **Fixed legacy reverse bug & stuck recovery**: removed the old `localDir.z > 15 -> reverse` bug (CPUs now sprint full throttle when catching up to the camera!) and added automatic reverse+counter-steer unstuck recovery if pinned against an obstacle.
  - **Opportunistic pickups & mode-aware combat**: hunts nearby safe Item Boxes (`BoxModifierScript`) and `Boost Pad`s, pressures/rams nearby rivals in Deathmatch, and velocity-leads chases or picks lateral escape lanes in Hot Potato.
  - **Smart item usage & fixed aiming**: fixed the old inverted `IAUp`/`IADown` aim bug and evaluates all 8 modifiers contextually (Shockwave only inside close range, Gravity Chaos when rivals are clustered, Boost only on clear road, Oil only when chased from behind, Plunger/Paint Gun aimed accurately at rivals).
  - **Smooth proportional steering & heading-aligned velocity clamping**: eliminates jerky oscillation and works uniformly on 0°/90°/180°/270° turns.
- Added `SmartAiEditModeTests` (3 new EditMode tests) and `SmartCpuBots_FollowProceduralRoadForwardWithoutErrors` (PlayMode test).

---

## Visual Style Overhaul: Full-Scene Hand-Drawn Cartoon ("A DRAWING" Style)
- **Upgraded `MotorBrawl/URP/CarToonOutline`** (`Assets/Resources/Shaders/MotorBrawl_CarToonOutline.shader`):
  - High-key vibrant 2-tone cel shading with razor-sharp ink cutoff (`_ShadowFeather = 0.012`), bright saturated cool-tinted cartoon shadows (no crushed black shadows), subtle view fill so car fronts stay bright in the lobby, hard-edged cartoon specular glint, and grazing inner contour ink.
  - Replaced tiny object-space extrusion with **screen-space clip-space pixel-consistent black ink outlines** (`_OutlinePixels = 4.2` on hero cars, `3.8` on wheels/hats, `2.8` on buildings/props) so ink outlines stay bold and crisp at every camera distance and object scale.
- **Added `MotorBrawl/URP/WorldToonCel`** (`Assets/Resources/Shaders/MotorBrawl_WorldToonCel.shader`):
  - Matching bright flat-painted cel shading without inverted-hull z-fighting for roads, sidewalks, grass, and ground planes, neutralizing `LowPolyMegapolis_MAIN 1`'s greenish tint so asphalt stays crisp comic slate-gray with bright white lane markings.
- **Full-Scene & Dynamic Procedural Road Stylization** (`VisualPolishManager.cs`, `CarToonStylizer.cs`, `CarHatAttachment.cs`, `GenerateNewTile.cs`):
  - Automatically stylizes cars, wheels, cosmetic hats, buildings, awnings, trees, fences, obstacles, and roads across every scene AND every dynamically spawned procedural road tile via `GenerateNewTile.OnTileSpawned` (using shared cached materials for high FPS and zero leaks).
  - Switched URP post-processing to `TonemappingMode.Neutral` with vibrant cartoon saturation (`+24`), lifted exposure (`+0.16`), soft shadows (`shadowStrength = 0.40`), and bright trilight cartoon ambient fill (`F8` toggles cleanly between Cartoon and Original visuals).
- Verified visually via Lobby + Arena GPU renders and updated EditMode (`22/22`) + PlayMode (`16/16`) suites.

---

## Illumination & Visual Beauty Upgrade (Golden-Hour Cartoon Lighting + 4x MSAA + Crisp Shadows)
- **URP Rendering Quality** (`UniversalRenderPipelineAsset.asset`, `VisualPolishManager.cs`):
  - Enabled **4x hardware MSAA** + **FXAA** on cameras so ink outlines and silhouette edges render silky-smooth without pixel jaggies.
  - Upgraded directional shadow map to **4096** with tight **95m** shadow distance (`3` cascades `0.16 / 0.42`) so building, awning, tree, and car cast shadows are razor-sharp and graphic instead of blurry low-res blobs.
- **Warm Golden-Hour Sun vs Cool Sky-Blue Cel Shadows** (`MotorBrawl_CarToonOutline.shader`, `MotorBrawl_WorldToonCel.shader`, `VisualPolishManager.cs`, `CarToonStylizer.cs`, `CarHatAttachment.cs`):
  - Replaced flat overhead lighting with angled afternoon golden sunshine (`Euler(44°, -42°, 0°)` in Arena, warm 3/4 front key `Euler(32°, 152°, 0°)` in Lobby), paired with rich luminous periwinkle-blue cel shadows (`(0.55, 0.64, 0.88)`), deep navy-indigo ink outlines (`(0.07, 0.06, 0.12)`), warm sunny rim glow + cool sky bounce rim, subtle painterly ground variation, soft sunny blue aerial perspective fog (`70–220m`), and warm golden bloom + `WhiteBalance` (`+8`) + soft navy-tinted vignette (`0.10`).
- Verified visually with GPU renders of both Lobby and Arena (`22/22` EditMode, `16/16` PlayMode).

---

## Steam-Quality Map Tile Makeover (Stylized Track, Painted Meadow Grass & Procedural Tile Dressing)
- **Stylized Road & Limestone Promenade Shader** (`Assets/Resources/Shaders/MotorBrawl_StylizedTrack.shader`):
  - Remaps murky gray asphalt into rich satin arcade blue-charcoal tarmac with world-space painted grain, sunlit grazing sheen, and razor-sharp cream-white lane dashes.
  - Transforms dull gray sidewalks (in Linear color space) into sunlit European cream-limestone promenades with crisp procedural paving-stone seams and luminous periwinkle-blue cel cast shadows.
- **Hand-Painted Meadow Turf Shader** (`Assets/Resources/Shaders/MotorBrawl_StylizedGrass.shader`):
  - Replaces flat green ground planes (both the outer terrain AND every per-tile `Tile_10` grass mesh) with wind-swept sunlit lime/emerald/clover stepped cel grass, painted grass-blade tufts, and pastel meadow wildflowers (white daisies, buttercups, coral blossoms).
- **Procedural Tile Beautifier** (`Assets/Scripts/Visuals/ProceduralTileBeautifier.cs`, wired in `VisualPolishManager.cs`, synced with `F8` toggle):
  - **Seamless Racing Curbs**: uniform arc-length-resampled alternating red & cream-white racing rumble curbs hugging both road edges on straight AND curved tiles (computing exact inner/outer arc lengths and neutralizing mirrored `-1` scale on `LeftTurn` prefabs for zero gaps and zero Z-fighting).
  - **Oriented Mediterranean Rooftop Makeovers**: aligns inset colorful roof decks (terracotta, coastal turquoise, ochre, cream, coral rose, sky-slate) pixel-perfectly to every building mesh's true local bounds & yaw rotation (straight & curved), furnished with non-overlapping 4-quadrant skylights, cute AC vents, café patio umbrellas, and flower planters.
  - **Hero Starting Grid**: 2-row checkered start/finish strip, widened lane starting boxes around `InitPos 1..4`, overhead red/gold/navy racing gantry with glowing start lights, and twin retro streetlamps flanking the start line.
  - **Roadside Life & Readability**: glowing amber-on-navy curve-warning chevron signs (`<<` / `>>`) mounted along the outer rim of turn tiles, retro glowing streetlamps, colorful sidewalk flower boxes, fluffy multi-puff cartoon trees on open meadow grass, festive overhead pennant bunting on select straight tiles, and floating golden ambient sun-mote particles.
- **Verification Results**:
  - EditMode tests: **24/24 passed** (including shader compilation checks for `StylizedTrack` and `StylizedGrass`).
  - PlayMode tests: **16/16 passed** (including `VisualPolishPlayModeTests` verifying `StylizedTrack`, `StylizedGrass`, and `SteamTileBeautifier` + GPU visual inspection of both starting grid and curved turn tiles).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors).

---

## Full Steam-Grade Cartoon UI Overhaul & Integration
- **Shared Cartoon Arcade UI Theme Kit** (`Assets/Scripts/Visuals/CartoonUITheme.cs`):
  - Procedurally generates crisp anti-aliased 9-sliced rounded cards, capsule pills, circular medallions, thick deep-navy comic ink borders (`#111526`), hard offset comic drop shadows, diagonal hazard-stripe fuse bars, cohesive sunny arcade palette (`CreamCard`, `NavyPanel`, `SunGold`, `ArcadeBlue`, `HotOrange`, `Emerald`, `CoralRed`), full-glyph crisp bold typography, and juicy unscaled-time spring hover/select/press animation (`CartoonButtonJuice`).
- **Integrated Game Mode UI** (`MainMenuModeSelectorUI.cs`):
  - Main Menu: compact auto-sizing cream-and-navy comic card with floating `GAME MODE` header ribbon, vibrant blue (`DEATHMATCH`) / fiery orange (`HOT POTATO`) pill switcher, and smooth expansion for Hot Potato Explosion Rule & Fuse Timer pills (zero wasted empty box).
  - Lobby (`Current Building Scene`): sleek top-center arcade ribbon with inline Hot Potato rule & fuse toggles.
- **Integrated Lobby Hat Customization & Visual Unlocks Gallery** (`HatPickerLobbyUI.cs`, `PlayerMenuInputsPressed.cs`):
  - Re-anchored from broken 2×2 quadrants to the exact **4 vertical car bay columns** (`x = 0.125, 0.375, 0.625, 0.875`), sitting seamlessly underneath each player's `< PLAYER 1..4 >` color picker bar and cleanly above the `PRESS START` button.
  - Added per-player gamepad/keyboard **Up/Down** hat cycling right inside the lobby (plus null-safe `PlayerMenuInputsPressed.Inited()`).
  - Redesigned the Hats & Unlocks modal into a 2-column visual card grid with numbered colored badges, `OWNED` / progress pills, and clean bottom trophy ribbon.
- **Showstopper Hot Potato Bomb Fuse HUD** (`HotPotatoManager.cs`):
  - Top-center cartoon bomb fuse dashboard with fiery `HOT POTATO | ELIMINATION` header ribbon, animated wobbling bomb medallion with pulsing sparking flame, team-colored holder medallion (`P1–P4`), bold action callout, pulsing countdown timer, chunky diagonal-striped burning fuse bar with riding spark tip, pass celebration scale pop, and subtle urgent red perimeter edge glow during the final 3.5s.
- **Online Multiplayer UI Makeover** (`OnlineMenuUI.cs`):
  - Glossy emerald cartoon entry pill on Main Menu (bottom-left) and cleanly docked `ONLINE (LAN / IP)` pill to the left of the Parsec icon in Lobby (zero overlap), plus full cartoon comic redesign of the Server Browser, Host/Direct IP cards, and Connected Online Room slot cards.
- **Full Built-In Scene UI Beautification** (`SceneUIBeautifier.cs`, hooked via `VisualPolishManager.cs`):
  - Main Menu (`Play`/`Settings`/`Credits`/`Exit` comic drop shadows + hover springs, stylized Credits & Settings panels).
  - Lobby: replaced giant car-blocking `PRESS START OR CLICK` text with sleek scale-compensated navy-and-gold join badges above each car so all 4 cars & 3D hats stay unobstructed; polished `< PLAYER 1..4 >` color bars, bottom `PRESS START` pills, Back button, and Parsec button.
  - Arena: upgraded all 4 `PlayersHUD` cards into compact rounded cream comic bars with team-colored square item slots, crisp `P1–P4` circular corner medallions, and shaded life icons; upgraded Tutorial prompt pill (auto-hiding on dismiss), Countdown, Pause Menu, Settings, and gold-trimmed Victory / Finish Round screen.
- **Verification Results**:
  - EditMode tests: **24/24 passed**.
  - PlayMode tests: **17/17 passed** (including live GPU UI capture verification across all 7 screens: Main Menu Deathmatch, Main Menu Hot Potato, Online Modal, Lobby, Hats Gallery Modal, Arena Hot Potato HUD, and Victory Screen).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors).

---

## Live Playtest Polish: Lobby Color/Hat Controller Switching, Roof-Mounted Hats & Isotropic Vehicle Speed
- **Lobby Controller Up/Down Row Switching** (`ChangeColor.cs`, `HatPickerLobbyUI.cs`):
  - Per-player `LobbyFocusRow` (`Color` vs `Hat`): pressing **Up/Down** on gamepad or keyboard moves focus between each player's `< PLAYER X >` Car Color bar and Hat bar (with golden border highlight, scale pop, and `HAT < >` active badge), while **Left/Right** cycles whichever row is currently focused (and mouse clicks remain direct on both rows).
- **3D Cosmetic Hats Mounted Cleanly Above Car Roof** (`CarHatAttachment.cs`, `HotPotatoBombVisual.cs`, `SceneUIBeautifier.cs`):
  - Replaced hardcoded `localPosition.y = 1.38f` with dynamic chassis-mesh local-bounds roof measurement (`ComputeRoofMountLocalPosition`), raised all hat part bases strictly above `y = 0`, raised the Hot Potato bomb mount to `y = 3.05f` (keeping the ground aura ring at wheel level) so it floats cleanly above tall hats, and nudged unjoined lobby prompt badges higher (`y = 0.842`) to stay clear of tall hats.
- **Direction-Invariant Vehicle Velocity** (`PlayerVehicleScript.cs`):
  - Fixed the legacy world-axis `SpeedRegulation()` bug (`velocity.x > vehicleMaxSpeed || velocity.z > vehicleMaxSpeed`) that made diagonal driving up to 41% faster than straight driving and snapped velocity/zeroed Y on axis crossings.
  - Replaced with Euclidean horizontal magnitude clamping (`PlayerVehicleScript.ClampHorizontalVelocity`), unit horizontal forward acceleration, gentle cornering velocity alignment while on throttle, and isotropic air drag in `FallFunction()`.
- **Verification Results**:
  - EditMode tests: **24/24 passed**.
  - PlayMode tests: **19/19 passed** (including chassis-local hat roof-clearance check, end-to-end virtual Gamepad `LobbyGamepad_UpDownSwitchesBetweenColorAndHat_AndLeftRightSwapsActiveRow` confirming active `Player1..4` binding instead of inactive legacy `Garage_Lists 1..4`, and `VehicleSpeedRegulation_ProducesIdenticalMaxSpeedAtEveryHeadingAngle` across all 24 headings `0°..345°`).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors).


---

## Black Hole Trigger-Position Spawn & Competitive Mode: Crown Rush (+ Competitive League RP)
- **Black Hole Trigger-Position Spawn** (`Assets/Scripts/Modifiers/GravityChaosModifier.cs`):
  - Updated `ComputeSingularityCenter` so the Black Hole singularity spawns directly at the triggering player's exact world position (`triggerPos.x`, `triggerPos.y + 1.4f`, `triggerPos.z`) instead of the centroid of rival cars, while preserving activator immunity and fast balanced `0.65s` pull duration.
  - Updated `NewItemsPlayModeTests.GravityChaos_PullsRivalsThenLaunches_WhileExcludingActivator` to verify singularity XZ matches the activator's exact trigger position within `0.05f`.
- **Competitive Game Mode — Crown Rush** (`Assets/Scripts/Core/CrownRushEngine.cs`, `Assets/Scripts/CrownRush/CrownRushManager.cs`, `Assets/Scripts/CrownRush/CrownRushVisual.cs`):
  - **High-Replayability Competitive Loop**: fast continuous respawns (`infiniteLifes = true`, zero waiting on sidelines), loose **3D Golden Crown** with golden beacon light pillar spawning ahead on the moving road (auto-repositions ahead if scrolled past), **+4 pts/sec** while holding the Crown, **+8 STEAL BONUS** on ramming the Crown carrier (`0.85s` anti-ping-pong steal shield), **+12 KO BOUNTY** for knocking any rival off the track (credited for rams, Dash, Shockwave, and Black Hole within a `4.0s` attacker window; knocking off the Crown holder also drops the Crown!), **Final 20s 2X Points Sprint** (doubling hold ticks, steals, and KO bounties for dramatic comebacks), and **Sudden Death Overtime** on ties at `0:00`.
  - **Persistent Competitive League & RP Progression** (`Assets/Scripts/Core/CompetitiveRankStore.cs`):
    - Saves locally to `Application.persistentDataPath/motorbrawl_competitive.json`.
    - **6 Competitive Leagues**: **Bronze** (`0+`), **Silver** (`1100+`), **Gold** (`1300+`), **Platinum** (`1550+`), **Diamond** (`1850+`), and **Champion** (`2200+`).
    - Awards per-match RP by placement (`1st: +32` + escalating **Win Streak Bonus** up to `+15` + steal/KO hustle bonus; `2nd: +12`; `3rd: -6`; `4th: -14`), tracking peak RP, best streak, wins, steals, KOs, and best score.
  - **Full UI, AI & Online Integration**:
    - `GameModeConfig.cs` & `MainMenuModeSelectorUI.cs`: 3-mode cycling (`DEATHMATCH` -> `HOT POTATO` -> `CROWN RUSH`) via button click or Left/Right on Play; selecting Crown Rush reveals royal-purple styling, your live **Competitive League & RP/Streak badge**, and configurable **Target Score (`75 / 100 / 150 PTS`)** in both Main Menu and Lobby.
    - `CrownRushManager.cs`: top-center Cartoon Championship Scoreboard HUD with live match clock, carrier callout, 4 color-coded live score bars (`P1–P4`), animated event toasts, and a bottom-docked **Competitive League Podium Card** on Victory showing Tier Badge, RP delta, promotion banner, progress bar to next League, and full `#1–#4` match standings (while also hooking into `RoundManager.FinishRoundWithWinner` so cosmetic hat unlock progression fires cleanly).
    - `IA.cs`: Crown Rush CPU AI sprints for loose Crown pickups, hunts and intercepts Crown carriers with velocity lead, and weaves laterally + uses defensive items when carrying the Crown.
    - `OnlineMenuUI.cs` & `HotPotatoBootstrap.cs`: full `MatchMode.CrownRush` display labels and automatic arena bootstrap.
- **How to Test in Game**:
  1. On the Main Menu (or Lobby top bar), switch **GAME MODE** to `< CROWN RUSH >` (notice your live League & RP pill + configurable Target Score `75 / 100 / 150 PTS`).
  2. Enter an arena match: grab the gleaming **3D Golden Crown** ahead on the road, hold it to tick `+4 pts/s`, ram rivals or knock them off with Shockwave/Black Hole for `+8 Steal` / `+12 KO Bounty`, feel the **Final 20s 2X Points** clutch sprint, and inspect your **Competitive League RP & Promotion Card** on the Victory screen.
  3. Trigger a **Black Hole (Gravity Chaos)** item and confirm the vortex spawns right at your car's trigger position while leaving you immune.
- **Verification Results**:
  - EditMode tests: **29/29 passed** (added 5 Crown Rush & Competitive Rank Store unit tests).
  - PlayMode tests: **21/21 passed** (updated Black Hole trigger-position assertion + added 2 Crown Rush end-to-end PlayMode tests + verified GPU-rendered Menu, Arena Crown Rush HUD, and Victory Competitive League screenshots).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors).


---

## Crown Rush Pacing Tuning & Play-Triggered Full-Screen Game Mode Selection Menu
- **Longer, More Exciting Crown Rush Matches** (`CrownRushEngine.cs`, `GameModeConfig.cs`, `CrownRushManager.cs`):
  - Raised default Target Score from `100` to **`250 PTS`** with configurable presets **`200 / 250 / 350 / 500 PTS`** (bumped PlayerPrefs key to `_v2` so existing installs upgrade immediately instead of staying on `100`).
  - Extended default championship clock from `90s` to **`150s` (`2:30`)** with a **`FINAL 30s SPRINT! | 2X POINTS`** comeback window.
- **Play-Triggered Full-Screen Game Mode Menu** (`MainMenuModeSelectorUI.cs`, `MenuFunctions.cs`, `MainMenuManageInputs.cs`):
  - Removed the floating bottom-right corner mode widget from the Main Menu so the title screen stays clean and uncluttered.
  - Pressing **Play** (mouse click or keyboard/gamepad Accept) now opens a full-screen 3-card **SELECT GAME MODE** showcase menu (`DEATHMATCH`, `HOT POTATO`, and `CROWN RUSH`) with golden active-card framing, rules summaries, inline rule/target-score toggles, and live Competitive League RP & next-tier progress bar right inside the Crown Rush card.
  - Full Gamepad/Keyboard/Mouse navigation (`Left/Right` switch mode, `Up/Down` cycle rules/goal, `A / Enter` or `PLAY <MODE> >` launches into Garage Lobby, `B / Esc` or `< BACK` returns cleanly to Main Menu), with 1-frame open guard to prevent accidental double-accept.
  - Kept the compact top-center mode ribbon inside `Current Building Scene` (Lobby).
- **Verification Results**:
  - EditMode tests: **29/29 passed** (updated Crown Rush target score presets, `150s` duration, and Final 30s sprint tests).
  - PlayMode tests: **21/21 passed** (verified pressing `Play` opens the Game Mode Menu, cycles modes/options, and closes cleanly + visually inspected GPU renders of the clean Main Menu, 3-card Select Game Mode Menu, and updated `250 PTS / 2:30` Crown Rush Arena HUD).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors).


---

## Post-Match Lobby Hat Fix & Full Menu Navigation Overhaul
- **Fixed Hat Selection After Returning to Lobby From a Finished Match** (`LoadSceneManager.cs`, `HatPickerLobbyUI.cs`, `InactiveScreensManager.cs`):
  - Root cause: `LoadSceneManager.ChangeSceneCoroutine` called deferred `Destroy(playersManager)` right before synchronous `SceneManager.LoadScene("Current Building Scene")`, so `HatPickerLobbyUI.Start()` bound `_playersManager`, `_playerInputs`, and `_carHats` to the dying old `DontDestroyOnLoad` `PlayersManager` (leaving them `null` on the next frame!).
  - Fixed at both root and consumer: `LoadSceneManager` now synchronously untags (`tag = "Untagged"`) and deactivates (`SetActive(false)`) all old `PlayersManager` instances before `Destroy()` + `LoadScene()`, and `HatPickerLobbyUI` self-heals bindings (`EnsureLobbyBindings()`) to prefer the active Lobby scene's `PlayersManager` and re-attach `CarHatAttachment` + `PlayerInputs` whenever needed.
  - Also fixed a 4-player lobby `IndexOutOfRangeException` in `InactiveScreensManager.SetNewCar()` when `playersInited` reaches `4`.
- **Fixed Lobby Return-to-Menu Button & All Menu Navigation Bugs**:
  - **Lobby Back Button** (`BackButtonScript.cs`): clicking the top-left Back button now returns to `Menu` on a single click (no hidden 2-second hold required!); also supports pressing `Esc` or Gamepad `B / Circle` (with a `0.35s` scene-entry grace period and modal awareness so `Esc / B` closes Hats Gallery or Online Server Browser first without leaving the Lobby), cleanly disconnecting Online/Parsec sessions.
  - **Scene Transitions** (`LoadSceneManager.cs`, `FinishRoundMenu.cs`, `RoundManager.cs`, `InitCutscene.cs`): guarded against duplicate `ChangeScene` calls, stopped competing fade coroutines, switched fades to `Time.unscaledDeltaTime` + `yield return null` (preventing permanent black-screen freeze when transitioning from paused/slow-mo Victory), called `roundManager.StopTimescale()` before reloading, added a `0.45s` anti-accidental-skip grace window on the Victory screen, and skipped replaying the 9-second `InitCutscene` when returning to Main Menu so buttons are immediately responsive.
  - **Main Menu, Settings, Credits & Pause Menu** (`MainMenuManageInputs.cs`, `MenuFunctions.cs`, `SettingsMenuScript.cs`, `InGameMenu.cs`, `OnlineMenuUI.cs`, `DoneButtonScript.cs`, `ChangeColor.cs`, `PlayerMenuInputsPressed.cs`):
    - Fixed first-open `NullReferenceException` in `SettingsMenuScript.Init()` (`EnsureOptions()` in `Awake()` + `Init()`), added `Escape` close support and null-safe `playerManaging`.
    - Synced `MenuFunctions.ActiveCredits()` with `MainMenuManageInputs.menuState = CREDITS`, added same-frame double-submit debounce, and blocked Main Menu / Lobby inputs from bleeding behind open Online or Hats Gallery modals.
    - Fixed `InGameMenu` Pause screen so mouse clicks work even when Pause was opened with a controller, added Gamepad `B / Decline` to resume Pause, and wrapped Parsec/Audio calls safely.
- **Verification Results**:
  - EditMode tests: **29/29 passed**.
  - PlayMode tests: **23/23 passed** (added `PostMatch_ReturnToLobby_AllowsChoosingHatsByControllerAndMouse` and `LobbyBackButton_ReturnsToMenu_AndAllMainMenuSubmenusNavigateCleanly`).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors).


---

## Randomized Safe Road Respawn & Crown Rush Immunity Guard
- **Randomized Safe Road Respawn** (`VehicleTriggerAndCollisionEvents.cs`):
  - Replaced fixed `centerRespawn.position` respawns with `PickRandomSafeRespawnPosition()`, sampling randomized offsets across all 4 road lanes (`±5.4m` lateral, `-2.5m..+5.5m` longitudinal relative to `CameraObjective`) on every fall, camera-exit, or flip recovery.
  - Validates each candidate with a downward ground raycast (flat drivable road only — rejects cliffs and rooftops), overlap check (rejects void holes, death zones, and solid walls/buildings), and car-spacing preference (`> 3.1m` from active cars) so cars spread naturally across the track without stacking at the center.
- **No Crown Acquisition During Respawn Immunity** (`CrownRushManager.cs`):
  - Added `IsPlayerImmune(int playerId)` checking `VehicleTriggerAndCollisionEvents.inmunity` (3-second blinking ghost state after respawn).
  - Blocked immune players from both picking up the loose Golden Crown (`CheckLooseCrownPickup` + `TryPickupLooseCrown`, showing a subtle status toast when driving over it while immune) and stealing the Crown on collision (`NotifyPlayerCollision`), until immunity expires.
- **Verification Results**:
  - EditMode tests: **29/29 passed**.
  - PlayMode tests: **25/25 passed** (added `RespawnPosition_IsRandomizedAcrossRoad_AndNotAlwaysCenter` and `CrownRush_ImmunePlayerCannotPickupOrStealCrown_UntilImmunityEnds`).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors).


---

## Drop Held Item on Death, Lobby-Aligned Online Multiplayer & Dual-Instance macOS Support
- **Drop Held Item on Player Death Across All Modes** (`PlayersHUD.cs`, `VehicleTriggerAndCollisionEvents.cs`, `HotPotatoManager.cs`):
  - Added `PlayersHUD.LoseHeldModifier()` to stop any active mid-roll coroutine, hide the HUD modifier icon, and call `player.ResetModifiers()`.
  - Invoked on every fall / camera-exit death (regardless of `infiniteLifes`, covering Deathmatch, Hot Potato, and Crown Rush) as well as Hot Potato bomb detonations.
- **Lobby-Only, Lobby-Aligned Online Multiplayer UI** (`OnlineMultiplayerBootstrap.cs`, `OnlineMenuUI.cs`, `SceneUIBeautifier.cs`):
  - Removed `OnlineMenuUI` from `Menu` so the Main Menu stays clean; Online Multiplayer now lives exclusively inside the Players Lobby (`Current Building Scene`).
  - Hid the non-functional legacy Parsec globe button on macOS so the emerald **`ONLINE PLAY (LAN / IP)`** pill aligns flush at the top-right (`y = -14`) matching the center `GameModePanel` & top-left Back Button (and switches to **`HOSTING ROOM (X/4)`** / **`ONLINE ROOM (X/4)`** when active).
  - Redesigned the Connected Online Room panel into **4 side-by-side vertical player bay columns (`PLAYER 1..4`)** matching the Players Lobby aesthetic, mirroring connected Hats live onto the 3D Lobby cars and syncing Game Mode changes automatically from the Lobby top bar.
- **2-Instance Same-Mac Online Multiplayer Hardening** (`LanDiscoveryService.cs`, `OnlineMultiplayerManager.cs`, `OnlineMatchSync.cs`):
  - Enabled BSD/macOS **`SO_REUSEPORT`** (`0x0200`) on the LAN discovery UDP socket so two `MotorBrawl.app` instances running on the same Mac bind port `47777` simultaneously and auto-discover each other.
  - Enabled `Application.runInBackground = true` so unfocused Host/Client windows keep simulating and networking smoothly when placed side-by-side.
  - Reused the active Lobby `PlayersManager` directly on online match start, added Host fallback local driving controls (`WASD` / Arrows / Gamepad) when Host launches straight from the Online modal, added Gamepad input support on remote Clients, and synced `RoundFinished` to Clients cleanly.
- **Verification Results**:
  - EditMode tests: **29/29 passed**.
  - PlayMode tests: **26/26 passed** (added `OnlineUI_AbsentOnMainMenu_PresentInLobby_AndOpensServerBrowser` and `PlayerDeath_LosesHeldModifierItem_EvenInInfiniteLivesModes`, plus visually inspected GPU renders of the uncluttered Main Menu, Lobby top-bar alignment, and 4-column Online Room Lobby).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors) and verified launching 2 simultaneous windowed instances for live LAN/Direct-IP multiplayer testing.


---

## Full Host-Authoritative Online Arena Synchronization (Map Tiles, Camera, Cars, Wheels & All 3 Modes)
- **Root Causes Fixed**:
  - Previously, each machine randomly generated a different procedural road/obstacle sequence, `TutorialWindow` froze `Time.timeScale = 0.000001` on the unfocused Client (halting `Time.deltaTime` network timers and interpolation), Client's `CameraObjective` wasn't synced from Host, Client's `VehicleTriggerAndCollisionEvents` fought Host snapshots, Client's sibling `wheelsModels` were left behind on the start line, and Crown Rush / Car Colors / Ghost Immunity / HUD Item Icons were not mirrored from Host.
- **Host-to-Client Authoritative Architecture** (`OnlineProtocol.cs`, `GenerateNewTile.cs`, `OnlineMultiplayerManager.cs`, `OnlineMatchSync.cs`, `HotPotatoManager.cs`, `CrownRushManager.cs`):
  - **Exact Procedural Road Replication (`MsgTileSpawned` + `MsgClientArenaReady`)**: Host generates road tiles and streams every `{ SequenceIndex, PrefabName, Position, Rotation, ObstacleSeed }` reliably; late-loading Clients signal `MsgClientArenaReady` and receive an immediate replay of all already-spawned tiles so both screens share the exact same road turns and obstacles.
  - **Auto-Dismiss Tutorial & Unscaled Sync Ticks**: Auto-dismisses `TutorialWindow` on arena load in online matches and runs all 30 Hz snapshot/input loops and visual interpolation on `Time.unscaledDeltaTime`.
  - **Authoritative 30 Hz `OnlineWorldSnapshot` (`Host -> Clients`)**:
    - Syncs `CameraObjective` (`CameraTargetPos`, `CameraTargetRot`) so Client's camera is locked to Host (`CameraNavFollowScript` disabled on Client).
    - Syncs all 4 cars (`Position`, `Rotation`, `Velocity`, `Lives`, `Active`, `Immune` ghost blinking, `ColorIndex` paint material, `HatId`, `ModifierType` HUD icon) AND keeps each car's sibling `wheelsModels` rig locked and spinning with the body while disabling Client-side local physics/falls/items.
    - Drives BOTH `HotPotatoManager.ApplyNetworkSnapshot(...)` and `CrownRushManager.ApplyNetworkSnapshot(...)` (3D Golden Crown loose/mounted position, scores `P1..P4`, clock, Final 30s 2X / Overtime ribbon) plus `RoundFinished` Victory directly from Host's authoritative data.
  - Added early-frame `player == null` guard in `VehicleTriggerAndCollisionEvents.OnCollisionEnter` and clean match-state reset when returning from Online Arena to Lobby.
- **Verification Results**:
  - EditMode tests: **29/29 passed** (expanded `OnlineWorldSnapshot` & `OnlineTileSpawnPacket` binary round-trip tests).
  - PlayMode tests: **27/27 passed** (added `OnlineMatchSync_HostSnapshotAndTilePacket_MirrorCameraCarsWheelsAndCrownRushOnClient`).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors), launched 2 fresh windowed instances side-by-side.


---

## Fix F-003: End-to-End Online Client Car Color & Cosmetic Hat Synchronization
- **Root Causes Fixed**:
  - `CosmeticProgressionTracker.Start()` previously overwrote every car's hat on Arena load with local `CosmeticProgressStore.Shared.GetEquippedHat(i)`, clobbering synced remote hats before Host broadcast its first `OnlineWorldSnapshot`.
  - `OnlineMultiplayerManager.SendClientLobbyUpdate` / `OnReceiveLobbyUpdate` only transmitted `(Hat, Ready)` and omitted `ColorIndex`; `OnlineMenuUI` lacked an online color selector and only mirrored hats onto 3D Lobby cars; `TransitionToOnlineArenaCoroutine` never applied `slot.ColorIndex` materials before loading the Arena; and `PlayersHUD` cached `mainColor` once on `Start()` without live online color updates.
- **Changes**:
  - **`OnlineProtocol.cs` (`MotorBrawl.Core`)**: Added `OnlineLobbyUpdatePacket` (`Hat`, `Ready`, `ColorIndex` with legacy 2-byte fallback), optional `colorIndex` on `OnlineLobbyState.AssignClient`, and `OnlineLobbyState.EnsureDistinctBotColors(int paletteCount)`.
  - **`OnlineCarColorUtility.cs`**: Unified sorted 12-color car paint catalog (Flat + Gradient + `CarToonStylizer` toon shader support), display names, swatch colors, and `ResolveCarColorIndex` / `ApplyColorToCar`.
  - **`OnlineMultiplayerManager.cs` & `OnlineMenuUI.cs`**: Captures local Lobby color & hat on Host/Client start, sends `ColorIndex` + `Hat` + `Ready` on connect (with first-snapshot race guard), adds a live `< COLOR >` selector and synced color badges to the Online Room modal, mirrors both car colors and 3D hats onto Lobby cars, syncs edits from local `ChangeColor` / `HatPickerLobbyUI`, and applies all 4 slots' colors and hats before Arena transition.
  - **`CosmeticProgressionTracker.cs`, `OnlineMatchSync.cs`, `PlayersHUD.cs`**: Preserves authoritative `LobbyState` hats on online Arena load, mirrors Host `ColorIndex` & `HatId` via `OnlineCarColorUtility`, and updates `PlayersHUD.ApplyPlayerColor(...)` live on Clients.
- **Verification Results**:
  - Headless compile check: **0 compile errors**.
  - EditMode tests: **30/30 passed** (added `OnlineLobbyUpdatePacket_AndDistinctBotColors_PreservePlayerColorsAndHats`).
  - PlayMode tests: **28/28 passed** (expanded `OnlineMatchSync_HostSnapshotAndTilePacket_MirrorCameraCarsWheelsAndCrownRushOnClient` and added `OnlineClientSync_MirrorsCarColorsAndHatsInLobbyAndPreservesThemInArena`).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors, 7.5s) and verified clean launch play-test with zero runtime exceptions.


---

## Memory Leak Fix (< 1 GB Budget) & Fix F-006 (Short-Range Black Hole + Visible Aura)
- **Catastrophic Memory Leak Fixed (50 GB -> ~463 MB Stable RSS)**:
  - **`VehicleTriggerAndCollisionEvents.cs`**: Fixed a per-frame native `Material` leak in `Update()` (`carRender.material != defaultMat` instantiated a cloned `Material` on every car every single frame, then overwrote it with `defaultMat`, leaking ~2,800+ `Material` objects/sec at uncapped FPS); switched all reads/writes to `carRender.sharedMaterial`.
  - **`RuntimeMemoryAndFrameBudget.cs`, `QualitySettings.asset`, `UniversalRenderPipelineAsset.asset`**: Added a persistent runtime budget guard enforcing VSync / 60 FPS focused & 30 FPS background cap (eliminating 700+ FPS background churn), lean texture mipmap streaming (`256 MB`) & `8 MB` async upload buffer, `2x MSAA`, `2048` main shadow map, `512` cookie atlas, and periodic soft/hard memory cleanup (`480 MB` soft / `768 MB` hard guard).
  - **Exhaustive Material & Lifecycle Audit**: Fixed material/dictionary leaks and added `OnDestroy` cleanup or shared material caching across `ClearObstaclesCameraRaycast.cs`, `MoveTexture.cs`, `PlayersHUD.cs`, `ExplosionScript.cs`, `PlayerThrowPlunger.cs`, `PlayerVehicleScript.cs`, `CarHatAttachment.cs`, `HotPotatoBombVisual.cs`, `CrownRushVisual.cs`, `ShockwaveModifier.cs`, `GravityChaosModifier.cs`, `ProceduralTileBeautifier.cs`, `VisualPolishManager.cs`, `OnlineMatchSync.cs`, `OnlineCarColorUtility.cs`, `OnlineMultiplayerManager.cs` (capped `_hostSpawnedTiles` history), and `DecoSpawnerScript.cs`.
- **Fix F-006 (Short-Range Black Hole + Visible Range Aura)**:
  - **`GravityChaosEngine.cs`, `GravityChaosModifier.cs`, `IA.cs`, `SmartAiPlanner.cs`**: Nerfed Gravity Chaos black hole to a short absorption radius (`DefaultPullRadius = 11f` horizontal XZ) so only nearby rivals inside the range are absorbed and launched (activator and far rivals remain completely unaffected), added a glowing translucent ground disk (`BlackHoleAuraFill`), crisp 48-segment perimeter ring (`BlackHoleAuraRim`), and subtle 3D forcefield dome (`BlackHoleAuraDome`) with full `OnDestroy` material cleanup, and aligned CPU AI item evaluation to the new short range.
- **Verification Results**:
  - EditMode tests: **30/30 passed** (`NewItemsEditModeTests` verifies `DefaultPullRadius <= 12f` and zero pull outside range).
  - PlayMode tests: **29/29 passed** (`MemoryBudgetPlayModeTests` verified **0 leaked Materials** `186 -> 186` and **0.0 MB growth** across 120 arena frames; `NewItemsPlayModeTests` verified nearby-only pull/launch, far-rival immunity, and visible aura).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors); live standalone macOS RSS measured at **455.4 MB (t=3s) -> 464.8 MB (t=8s) -> 463.3 MB (t=13s)** with zero errors in `Player.log`, then exited cleanly (`0` running instances).


---

## Fix F-007 & F-008: Restore Lobby Music/SFX Across Scene Transitions & Redesign Map Obstacle Warning Signs
- **F-007 (Lobby Music & SFX Silent After Transition)**:
  - **Root Cause**: `AudioManager.Awake()` previously guarded `if (instance == null)` without clearing `instance` in `OnDestroy()`. During `SceneManager.LoadScene("Current Building Scene")` from `Menu`, the new scene's `AudioManager.Awake()` ran while `Menu`'s dying `AudioManager` was still alive (`instance != null`), skipping registration; `Menu`'s `AudioManager` was then destroyed, leaving `AudioManager.Instance` null for the entire Lobby (breaking `MenuMusic_OST` and all Lobby SFX).
  - **Fix**: Updated `AudioManager.cs` so each newly loaded scene's `AudioManager` claims `Instance` cleanly (only deduplicating same-scene duplicates), added `OnDestroy()` cleanup, fallback `FindObjectOfType<AudioManager>()` in `Instance`, unmute/loop/listener guards, and null-safe `PlayOnAwake.cs`, `SetVolume.cs` (`Mathf.Max(value, 0.0001f)` preventing `-Infinity` dB), and `CheckIfRoomCreated.cs` (`Awake()` Parsec guard).
- **F-008 (Prettier Map Obstacle Warning Signs)**:
  - Replaced `Assets/Resources/Sprites/UIImages/HUD/warningSign.png` with a custom 512×512 anti-aliased cartoon-arcade hazard badge (InkNavy comic border, crimson-orange bevel rim, SunGold gradient face with glossy top highlight arc, bold tapered `!` with cream halo, and hard drop shadow).
  - Upgraded `MapWarningInstance.cs`, `MapWarningObstacle.cs`, `BarrelScript.cs`, and `VoidObstacleScript.cs` with proper back-to-front uGUI layering (expanding radar pulse ring + radial glow halo behind the 512×512 badge + comic obstacle label pill `"BARREL!"` / `"BOMB!"` / `"HOLE!"`), juicy elastic spring pop-in/wobble/pop-out animation, and top-edge viewport clamping.
- **Verification Results**:
  - Headless compile check: **0 compile errors**.
  - EditMode tests: **30/30 passed**.
  - PlayMode tests: **31/31 passed** (added `LobbyAudio_PlaysMusicAndSfx_AfterSceneTransitions` and `MapWarningSign_SpawnsStylizedCartoonBadgeWithGlowRingAndLabelPill`).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors, 13.2s) and verified clean launch play-test with zero runtime exceptions.


---

## F-009 (Road Mode vs Circular Derby Arena Across All Modes) & F-010 (Car Selector Audio Fix)
- **F-009 (Road Mode vs Circular Derby Arena)**:
  - **`GameModeConfig.cs` & `OnlineProtocol.cs`**: Added `ArenaMapType` (`Road`, `DerbyArena`) persisted in `PlayerPrefs`, synced in `OnlineLobbyState`, and selectable independently across Deathmatch, Hot Potato, and Crown Rush.
  - **UI Selectors (`MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`, `OnlineMultiplayerManager.cs`)**: Added `ROAD MODE` / `DERBY ARENA` toggle buttons in the Main Menu Mode Selection modal (also `Tab` / Gamepad `LB`/`RB`), Players Lobby top bar, and Online Room Host controls.
  - **Circular Derby Arena (`DerbyArenaEngine.cs`, `DerbyArenaManager.cs`, `HotPotatoBootstrap.cs`, `GenerateNewTile.cs`)**: Floating 52m-diameter circular sky-stadium deck (`DerbyArenaDeck` tagged `"Road"` with `MeshCollider`), 512×512 procedural crimson/gold hazard danger rim + center bullring medallion, 8 decorative outer stadium beacons, elevated full-arena stadium camera, radial 4-car spawn ring facing center, periodic pickup modifier boxes (`ObjectRoll.prefab`), and rotating arena obstacles (Explosive Barrels, Rolling Barrels, Slippery Puddles, and Cartoon Spring Bumper Pillars) with redesigned F-008 warning signs.
  - **Gameplay & AI Integration (`VehicleTriggerAndCollisionEvents.cs`, `IA.cs`, `CrownRushManager.cs`)**: Added punchy ring-out collision shove impulse, instant cliff fall-off detection (`y <= -6.5f`) + safe interior circular respawns, Crown Rush center-medallion loose crown spawn, Hot Potato support, and edge-safe Derby AI steering (`DerbyArenaEngine.ComputeDerbyAiGoal`).
- **F-010 (Car Selector / Lobby Audio & OST Fix on Windows/x86_64 & macOS)**:
  - Fixed `Parsec/GameManager.Awake()` so on Windows/x86_64 (`parsecNativeAvailable == true`) it respects `PlayerPrefs("RoomCreated")` instead of leaving `ParsecStreamFull` (`OnAudioFilterRead`) enabled on `Main Camera`; updated `CheckIfRoomCreated.Awake()` to disable `Main Camera`'s unused clip-less `AudioSource` when not streaming Parsec; forced 2D `spatialBlend = 0`, synced `MainAudioMixer` volumes from `PlayerPrefs` in `AudioManager.Awake()`, and added a Lobby `MenuMusic_OST` fallback in `AudioManager.Start()`.
- **Verification Results**:
  - Headless compile check: **0 compile errors**.
  - EditMode tests: **32/32 passed** (added `DerbyArenaEditModeTests` and aligned `NewItemsEditModeTests` with `5.0f` Black Hole radius).
  - PlayMode tests: **34/34 passed** (added 3 `DerbyArenaPlayModeTests` tests, aligned `NewItemsPlayModeTests`, and expanded `LobbyAudio_PlaysMusicAndSfx_AfterSceneTransitions`).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-04/MotorBrawl.app`): **Succeeded** (0 errors, 7.5s) and verified clean launch play-test with zero runtime exceptions.


---

## Fix F-011: Restore Full-Arena Movement in Upper Derby Arena (`TopCollider` / `CamLimits` & Ground Detection)
- **Root Causes Found**:
  1. **`Target/CamLimits/TopCollider` active in upper Derby Arena**: `ProceduralMapSceneTest.unity` has a legacy Road Mode `TopCollider` trigger spanning `z = +10.6..+17.7` right across the superior/north half of the circular Derby Arena. `DerbyArenaManager.HideLegacyRoadAndCameraLimits()` previously only disabled objects tagged `"CamLimit"`, leaving `"TopCollider"` active so `VehicleTriggerAndCollisionEvents.OnTriggerStay()` continuously pushed cars backward (`Vector3.back`) whenever they entered the upper arena.
  2. **Wheel ground detection gated on local `ControlData`**: `PlayerVehicleScript.Update()` previously only evaluated `WheelCollider.GetGroundHit(...)` (`touchingGround`) inside `if (inputs.ControlData != null)`, causing vehicles without a local `ControlData` binding (remote online players or bots) to stay stuck in airborne drag (`FallFunction`) instead of accelerating forward.
- **Fixes Implemented**:
  - **`DerbyArenaManager.cs`**: Disabled `Target/CamLimits` immediately in `Awake()` and in `HideLegacyRoadAndCameraLimits()`, disabled all colliders under `Target`, deactivated all `"CamLimit"` and `"TopCollider"` tagged objects and any stray `RoadData` tiles, and set `deckCol.convex = true` on `DerbyArenaDeck` for consistent 360-degree `WheelCollider` contact.
  - **`VehicleTriggerAndCollisionEvents.cs`**: Guarded legacy Road Mode `CamLimit` and `TopCollider` handlers in `OnTriggerStay()` with `if (!MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive)`.
  - **`PlayerVehicleScript.cs`**: Moved `touchingGround` evaluation (`InmunityCheck()` + `wheelCollider[i].GetGroundHit(...)`), wheel pose updates, and `RigidbodyConstraints.None` unlock outside `if (inputs.ControlData != null)`, guarding only front-wheel steering input checks on `ControlData` / `parsecEnabled`.
- **Verification Results**:
  - Headless compile check: **0 compile errors**.
  - EditMode tests: **32/32 passed**.
  - PlayMode tests: **35/35 passed** (added `DerbyArena_DisablesTopColliderAndCamLimits_SoCarsMoveFreelyInUpperArena` verifying `TopCollider` & `CamLimits` inactive, `touchingGround == true`, and forward driving/acceleration across the upper Derby Arena at `z = +11.5..+14+`).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-05/MotorBrawl.app`): **Succeeded** (0 errors, 7.2s).


---

## Fix F-012: Spectacular Exaggerated Derby Arena Overhaul (Dynamic Camera, Stadium Events, Derby-Only Speed/Handling & Supercharged Items)
- **Pulled Latest Branch Commits**: Fast-forwarded `features/gemini-2026-12-04` (`219d9055..1a02c1d6`) including unified `PlayerVehicleScript.ApplyMovement` and updated `CrownRushEngine.DefaultTargetScore = 150`.
- **Dynamic Centroid + Auto-Zoom Camera & Impact Shake** (`DerbyArenaEngine.ComputeDynamicCameraRig`, `DerbyArenaManager.UpdateDynamicDerbyCamera`):
  - Tracks the live horizontal center point (centroid) of all active cars on the Derby Arena (ignoring cars deep in the fall void) instead of staying fixed at `(0,0)`, smoothly zooming in during close-up brawls (`22m` height) and pulling out as cars scatter (`41m` height) with matching dynamic FOV and arcade impact screen shake.
- **Spectacular Multi-Layered Floating Colosseum & Rotating Chaos Events** (`DerbyArenaManager.cs`):
  - Upgraded stadium visuals with checkered colosseum deck texture, glowing animated cliff rim energy ring, floating cyan under-thruster halo, 8 floodlight towers with sweeping translucent volumetric spotlight cones, 4 built-in forward-boosting Turbo Boost Pads, and 4 permanent corner Super Pinball Bumpers.
  - Added 4 rotating Chaos Events (`SpinningSweeper` retractable rotating hazard beams, `BoxFrenzy` rapid box rain, `TurboOverdrive` supercharged pads + center speed ring, `BombardmentBarrage` telegraphed falling bombs) with a non-overlapping cartoon Event Banner HUD, plus pop-up Spring Jump Pads and cliff-edge Ring-Out firework bursts (all runtime assets tracked in `_ownedAssets` and destroyed cleanly in `OnDestroy`).
- **Exaggerated Derby-ONLY Car Handling & Supercharged Items** (Road Mode 100% untouched):
  - `PlayerVehicleScript.cs` & `VehicleTriggerAndCollisionEvents.cs`: Derby-only `1.42x` top speed, `1.65x` acceleration, `1.75x` turning torque, `1.65x` turn rate, `7.5` lateral grip (vs `2.8` Road), `2.6x` dash ram, stronger ring-out shoves, and airborne impulse preservation in `FallFunction()`.
  - Supercharged all 8 items exclusively in Derby Mode (`ShockwaveModifier` 1.75x range/1.65x force, `GravityChaosModifier` 2.6x pull radius `13m`/1.65x launch, `BoostModifierScript` 1.55x speed, `SaltoBomba` 1.35x jump/2.1x radial outward ring-out slam, `Spatula`/`SpatulaIgnition` 1.55x giant visual/2.0x reach multi-rival fling, `plungerInstance` 1.6x speed/1.8x range/2.6x yank, `OilGunScript` 1.8x drops/1.75x force/1.5x size, `PaintGunScript` 1.8x fire rate/1.75x force/1.6x size) plus Derby AI range awareness (`IA.cs`).
- **Verification Results**:
  - EditMode tests: **33/33 passed** (aligned CrownRush target test with `150` and added `DerbyArenaEngine_DynamicCameraFollowsPlayerCentroid_ZoomsWithSpread_AndExaggeratedMultipliersApply`).
  - PlayMode tests: **37/37 passed** (added dynamic centroid/zoom/stadium/Chaos Event test and Derby-vs-Road isolation test; `MemoryBudgetPlayModeTests` confirmed **0 leaked materials** `266 -> 266`).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-07/MotorBrawl.app`): **Succeeded** (0 errors), live RSS `412.8 -> 464.1 MB`, zero errors in `Player.log`, exited cleanly.



---

## Fix F-013: Cohesive UI & Visual Asset Refinement (Proportions, Style Unification & Layout)
- **Replaced Clashing UI Artwork to Match MotorBrawl's Existing Artistic Direction**:
  - `Shockwave_Icon.png` & `GravityChaos_Icon.png`: Replaced blurred neon gradient orbs with crisp 512×512 pure-white monochrome cartoon line-art icons (`textureType: Sprite`, mipmaps disabled) matching MotorBrawl's 6 original modifier icons (`SaltoBomba`, `boost`, `whiteOilGunIcon`, `whitePaintGunIcon`, `whitePlungerIcon`, `spatulaIcon`).
  - `exitButton.png`: Upgraded jagged 200×200 icon to razor-sharp 512×512 antialiased X ring and framed modal close buttons as crisp `CoralRed` circular comic badges (`StyleCircularIconButton`) instead of erasing the icon.
  - `Tutorial.png`: Replaced harsh pitch-black placeholder with a cohesive 1920×1080 MotorBrawl Cartoon Arcade controls card featuring `MODERNA_` headers, cream keycap/controller sub-cards, directional chevrons, power-up icon badges, and a reserved bottom slot for the golden start prompt pill.
- **Proportion-Aware Core UI Kit (`CartoonUITheme.cs`)**:
  - Added dedicated `CompactBarFillSprite` / `CompactBarBorderSprite`, dynamic `ResolveBoxSpritesAndPpu` 9-slice PPU scaling (eliminating crushed borders and blobby progress bars), `StyleProgressBar`, `EnsurePreserveAspect`, `NormalizeCanvasScaler` (`matchWidthOrHeight = 0.5f` unified across all root & overlay canvases), `StyleCircularIconButton`, crisp small-text shadow thresholds, and `CartoonButtonJuice.RefreshBaseScale()`.
- **Screen-by-Screen Proportion, Alignment & Coherence Fixes (`SceneUIBeautifier.cs`, `PlayersHUD.cs`, `MainMenuModeSelectorUI.cs`, `HatPickerLobbyUI.cs`, `OnlineMenuUI.cs`, `HotPotatoManager.cs`, `CrownRushManager.cs`, `DerbyArenaManager.cs`)**:
  - **Main Menu**: Normalized `gameTitle BgImage` (`preserveAspect`, uniform scale) and `MainMenuButtons` (`Menu_Button.png` true 3.31:1 proportion, centered labels, even spacing); unified **Settings** (aligned Volume/OST/SFX sliders with spinning gear handles, uniform `SCREEN MODE` & `RESOLUTION` rows with `margin = Vector4.zero`, zero bottom clipping) and **Credits** (centered text, floating golden header ribbon, crisp circular X close).
  - **Mode Select Modal**: Widened single-line `PLAY ... >` button, golden active map border, crisp `MiniRankFill` progress bar, and balanced symmetric Lobby header sub-rows.
  - **Garage Lobby**: Normalized top-left `Back Button` (`166×58` aligned at `y=-14` mirroring `ONLINE PLAY`), aligned all 4 `PRESS START OR CLICK` pills dead-level, fixed 3:1 `ChangeColor` (`PLAYER 1..4`) & 2:1 `DoneBttn` (`PRESS START`) non-uniform scale distortion and footer overlap, and fixed `OnlineMenuUI` `BACK` button gutter clearance & unified golden modal borders.
  - **Arena HUD, Tutorial, Pause & Victory**: Moved `PlayersHUD` inside right margin (zero edge clipping), enforced `preserveAspect` on all item & car life icons and trimmed `DeadHUD` to `408×98` + crisp skull; disabled frozen legacy `Normal`-time Animators on `GameStartTutorial` and `FinishRoundMenu`; centered `InGameMenu` inside a golden-framed `PAUSED` card with clean dark dim backdrop; normalized Victory `Next Game`/`Exit` buttons and trophy spacing above `WinText` & Crown Rush League card; auto-hid top mode dashboards while Tutorial, Pause, or Victory modals are active.
- **Verification Results**:
  - Visually inspected 14 live Metal-rendered UI screenshots before & after across every screen and modal.
  - EditMode tests: **33/33 passed**.
  - PlayMode tests: **38/38 passed** (added `VisualCoherenceAndProportions_EnforcesAspectRatiosUniformScalesAndCohesiveIcons`; `MemoryBudgetPlayModeTests` confirmed **0 leaked materials** `268 -> 268`).



---

## Fix F-014 & F-015: Derby Arena Rapid Abundant Item Boxes & Smash Bros-Style Car Knockback
- **F-014 (Abundant, Rapid-Fire Derby Item Boxes — `DerbyArenaEngine.cs`, `DerbyArenaManager.cs`)**:
  - Raised Derby Arena initial box burst from `3` to `8` (`StarterBoxCount = 8`), simultaneous active box cap from `6` to `16` (`MaxActiveBoxes = 16`), and cut spawn interval from `2.8s` to `0.85s` (dropping 2 boxes per tick whenever active boxes `< 8`).
  - Upgraded `BoxFrenzy` Chaos Event to burst `8` bonus boxes instantly, drop 2 boxes every `0.40s`, and expand the cap to `24` active crates across the 52m circular colosseum (`minSpacing = 2.4f`, `maxRadius = 20.5f`).
- **F-015 (Smash Bros-Style Directional Car-on-Car Knockback in Derby Mode — `DerbyArenaEngine.cs`, `PlayerVehicleScript.cs`, `VehicleTriggerAndCollisionEvents.cs`)**:
  - Added directional `DerbyArenaEngine.ComputeSmashKnockbackImpulse(...)` weighting attacker vs victim closing speeds so high-speed rams launch opponents violently (`21..44 m/s` horizontal + `7.8..11.5 m/s` Smash launch arc + `0.42..0.72s` flight stun) while imparting minimal recoil to the ramming car, and head-on clashes blast both cars apart symmetrically.
  - Added `PreCollisionVelocity` caching and `ApplyDerbyKnockbackStun(float)` in `PlayerVehicleScript.cs` so high-grip wheel steering and speed clamping do not immediately brake launched rivals on the next `FixedUpdate`.
  - Replaced dual-callback collision handling with a single-authority pair resolver (`player.playerNum < otherPlayer.playerNum`) in `VehicleTriggerAndCollisionEvents.OnCollisionEnter` with a 0.16s per-rival cooldown, direct airborne launch velocity, horizontal yaw-spin, scaled camera shake, crimson/gold spark bursts, and pitch-scaled impact SFX (Road Mode remains 100% untouched).
- **Verification Results**:
  - EditMode tests: **33/33 passed** (added F-014 box abundance & F-015 directional Smash knockback/recoil assertions in `DerbyArenaEditModeTests`).
  - PlayMode tests: **39/39 passed** (added `DerbyArena_SpawnsAbundantFrequentBoxes_AndAppliesSmashBrosCarKnockback`; `MemoryBudgetPlayModeTests` confirmed **0 leaked materials** `272 -> 272`).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-07/MotorBrawl.app`): **Succeeded** (0 errors, 11.0s), live RSS `458.5 -> 462.8 MB`, 0 running processes left after verification.


---

## Fix F-016: Plunger Throw Reliability, Visible Paint Pistol & Oil Slicks, Car Paint Coating & AI Oil Slipping
- **Plunger Throw & Tether Reliability (`PlayerThrowPlunger.cs`, `plungerInstance.cs`, `RandomModifierGet.cs`)**:
  - Replaced the broken `FromToRotation(-forward, dir)` 180-degree singularity and sideways/rear `-2.5f` downward Y slam with clean horizontal `Quaternion.LookRotation(aimDir, Vector3.up)` launches outside the shooter's car (`+aimDir * 2.15f + Vector3.up * 0.70f`).
  - Ignored collisions against ALL colliders in the shooter's hierarchy (not just `GetChild(0)`), cleaned up any leftover shrinking plunger on new throws so shots are never silently swallowed, enabled `CollisionDetectionMode.ContinuousDynamic` + brief level flight + forward `SphereCast` rival-latch assist, and made tether yank & shrink framerate-independent and null-safe.
- **Visible Cartoon Paint Splats & Oil Slicks + Car Paint Effect (`ModifierSplatVisuals.cs`, `FloorDecalScript.cs`, `PaintGunScript.cs`, `PaintBulletScript.cs`, `OilGunScript.cs`, `OilBulletScript.cs`, `Decals.cs`, `IgnoreMask.cs`)**:
  - Replaced the broken URP-10 depth-projection `Decals.shadergraph` spheres (which clipped to invisible under URP 14 and leaked native Materials via `IgnoreMask.cs`) with a zero-leak shared cartoon splat visual kit (`ModifierSplatVisuals`, 1 shared Oil slick material + 4 vibrant arcade Paint splat materials on a shared flat quad mesh, `Universal Render Pipeline/Unlit` transparent `renderQueue = 3050..3055`).
  - Fixed `Decals.IsValidFloorSurface` (no longer rejecting solid untagged road surfaces), fixed `Decals.CollidingWithPlayer` (comparing `PlayerVehicleScript` roots so bullets never self-hit), fixed broken world-space `dirDiff` in both `PaintGunScript` and `OilGunScript`, tuned Paint Pistol spray arc/speed so droplets coat both rival cars and the floor `3m..16m` ahead instead of overshooting off the Derby cliff, and snapped floor splats cleanly onto `groundY + 0.068f` (above `DerbyArenaSurfaceOverlay`).
  - Added `CarPaintCoatEffect` + `PlayerVehicleScript.ApplyPaintEffect(...)` so cars hit by Paint Pistol (or driving through floor paint) get visibly covered in 4 cartoon paint splatters on their hood/roof/sides plus sticky speed (`0.68x`) & steering (`0.50x`) drag, plus a ground splash under hit cars.
- **Real Oil Slipping & Spinout Physics for Both Players and AI Bots (`PlayerVehicleScript.cs`, `FloorDecalScript.cs`, `PuddleObstacleScript.cs`, `IA.cs`)**:
  - Added `PlayerVehicleScript.ApplyOilSlip(...)` applying genuine hydroplaning (`gripRate = 0.16f`, reduced traction `0.30x`) and continuous yaw spinout (not cancelled by `SpeedRegulation`'s `!left && !right` zero-yaw clamp or normal `vehicleMaxTorque` cap) for both human players and AI bots across Oil slicks and arena Puddles.
  - Updated `IA.cs` to lose precision counter-steer authority while `IsOilSlipping` (visibly fishtailing/spinning out on oil) while actively probing and steering around `"Oil"` slicks when detected ahead.
- **Verification Results**:
  - Headless compile check: **0 compile errors**.
  - EditMode tests: **33/33 passed**.
  - PlayMode tests: **42/42 passed** (added `ClassicItemsRegressionPlayModeTests`: 4-direction Plunger throw & rival latch/yank, Paint Pistol visible floor splats + car coating/slow, and Oil Gun visible slicks + AI bot spinout; `MemoryBudgetPlayModeTests` confirmed **0 leaked materials**).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-07/MotorBrawl.app`): **Succeeded** (0 errors, 7.2s).


---

## Fix F-017: Derby Arena Playability & Control Rebalance (Spacious Deck, Rim Grip & Paced Chaos)
- **Spacious Arena & Controllable Derby Handling (`DerbyArenaEngine.cs`, `PlayerVehicleScript.cs`)**:
  - Expanded circular Derby Arena from `26m` to `35m` radius (`70m` diameter, +81% playable area; `EdgeWarningInnerRadius = 29.5f`, `SafeInteriorSpawnRadius = 24.5f`, `CarSpawnRingRadius = 14.0f`, camera auto-zoom scaled to `24..46m`).
  - Rebalanced Derby-only car handling from twitchy hyper-speed (`1.42x` speed / `1.75x` torque) to crisp, super-planted arcade control (`1.16x` speed, `1.26x` acceleration, `1.30x` torque, `1.25x` max yaw rate, `10.0` lateral grip), plus a subtle outer-rim traction assist when driving normally on wheels (not stunned or oil-slipping) so cornering near the edge feels grippy without accidentally sliding off.
- **Paced Hazards, Inward-Biased Arena Props & Balanced Smash Knockback (`DerbyArenaEngine.cs`, `DerbyArenaManager.cs`)**:
  - Moderated boost pads (`20 m/s`, inward-biased if aimed at the cliff), jump pads (`10.5 m/s` forward / `12.0 m/s` hop, inward-biased near rim), and outer corner bumpers (`14.5` bounce, inward-biased into the brawl instead of punting into the void).
  - Spaced Chaos Events (`FirstChaosEventDelay = 16s`, `ChaosEventCooldown = 24s`, `ChaosEventDuration = 8s`), slowed `SpinningSweeper` (`98 -> 54 deg/s`, `13.5 m/s` knockback, shorter `14m` arms), slowed `BombardmentBarrage` (`2.45s` cadence, `1.55s` fall telegraph, `6.2m` radius), and reduced active obstacle cap (`7 -> 3`, `7.0s` interval) while keeping abundant well-spaced item boxes (`8` starter, `16` cap).
  - Tuned Smash Bros car-on-car knockback (`15..32 m/s`, `0.28..0.48s` stun) and Derby item multipliers (`1.25x..1.75x`) so hits feel punchy and rewarding near the edge without insta-wiping cars from the center of the arena.
- **Verification Results**:
  - Headless compile check: **0 compile errors**.
  - EditMode tests: **33/33 passed** (updated `DerbyArenaEditModeTests` with F-017 spacious deck, controllable speed, obstacle cap, Chaos cooldown, and balanced Smash knockback assertions).
  - PlayMode tests: **42/42 passed** (updated `DerbyArenaPlayModeTests`; `MemoryBudgetPlayModeTests` confirmed **0 leaked materials**).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-07/MotorBrawl.app`): **Succeeded** (0 errors, 6.8s).


---

## Fix F-018 (Continuous Item Box Spawning) & F-019 (Road-Mode Mediterranean Derby Arena Art Overhaul)
- **F-018 (Item Boxes Stopping After ~16 Pickups — `BoxModifierScript.cs`, `DerbyArenaManager.cs`)**:
  - **Root Cause**: `ObjectRoll.prefab` wraps the `BoxModifierScript` cube inside an empty parent `ObjectRoll` GameObject. On pickup, `BoxModifierScript` destroyed only `gameObject` (the child), leaving empty parent shells alive forever in `DerbyArenaManager._activeBoxes` until `_activeBoxes.Count == MaxActiveBoxes` permanently halted spawning.
  - **Fix**: Updated `BoxModifierScript` (`DestroyBoxCleanly`) to destroy the empty `ObjectRoll` wrapper parent when picked up (plus null-safe pickup particles/HUD lookup), and hardened `DerbyArenaManager.CleanupLists()` to prune & destroy any wrapper missing an active `BoxModifierScript` child.
- **F-019 (Derby Arena Visual Makeover Matching Road Mode's Sunny Mediterranean Style — `DerbyArenaManager.cs`, `ProceduralTileBeautifier.cs`)**:
  - Replaced debug-primitive sci-fi/neon visuals with Road Mode's exact shaders, architecture, and palette: 1024×1024 `MotorBrawl/URP/WorldToonCel` Grand Prix Piazza tarmac with cream-white dashed circular lanes, European cream-limestone center compass roundabout, and 48 raised 3D alternating Cherry-Red & Cream-White racing rumble curbs.
  - Built a Mediterranean cream-limestone retaining viaduct with terracotta cornice & 20 stone buttresses overlooking a sunlit `MotorBrawl/URP/StylizedGrass` hand-painted meadow valley & turquoise coastal cove far below (zero colliders).
  - Surrounded the perimeter with 6 sunlit meadow overlook terraces populated with cloned real `LowPolyMegapolis` Mediterranean village houses (from `Obstacle_Straight_1.prefab`, zero colliders, stylized with `VisualPolishManager`), Road-Mode fluffy cartoon trees, retro glowing arcade streetlamps, terracotta flower planters, café patio umbrellas, festive carnival pennant bunting, and floating golden sun-motes.
  - Restyled all Derby props to match Road Mode: stacked Motorsport Tire Barriers (red/cream/rubber), flush Grand Prix asphalt chevron boost strips, red/cream checkered stunt jump pads, and red/cream striped crossing-gate sweeper arms — all using cached materials for zero runtime leaks.
- **Verification Results**:
  - Headless compile check: **0 compile errors**.
  - EditMode tests: **33/33 passed**.
  - PlayMode tests: **43/43 passed** (added `DerbyArena_ItemBoxesKeepSpawningContinuouslyAfterManyPickups_AndUsesRoadModeArtStyle` verifying >20 pickups keep spawning boxes continuously plus `WorldToonCel`, `StylizedGrass`, 48 curbs, and real village houses; `MemoryBudgetPlayModeTests` confirmed **0 leaked materials**).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-07/MotorBrawl.app`): **Succeeded** (0 errors, 6.8s).



---

## Fix F-020 (Sculpted 3D Cartoon Hats), F-021 (0–3 AI Bot Option), F-022 (Derby Camera-Relative Throws) & F-023 (Derby Vertical Bomb Jump)
- **F-020 (Sculpted High-Detail Procedural Cartoon 3D Hats — `CarHatMeshFactory.cs`, `CarHatAttachment.cs`)**:
  - Replaced all Unity debug primitive hats (`Cube`, `Cylinder`, `Sphere`, `Capsule`) with a cached zero-leak procedural 3D mesh sculptor (`CarHatMeshFactory`) using smooth lathe surfaces, swept curved tubes, stitched multi-panel domes, twisted airfoil blades, scalloped Gothic crown arches, beveled bases, and flat-shaded faceted gems, all shaded in `MotorBrawl/URP/CarToonOutline` with crisp ink outlines and zero colliders:
    - **Traffic Cone**: curved-taper molded cone, beveled weighted rubber base with corner feet, and two snug reflective collars.
    - **Top Hat**: gently flared stove-pipe crown with rolled curl brim, glossy crimson satin ribbon band, and sculpted gold buckle.
    - **Viking Helmet**: riveted steel dome with raised brow rim, center crest ridge, nasal noseguard, brass horn sockets, and 14-segment sweeping curved ivory horns.
    - **Propeller Cap**: stitched 6-panel color-blocked baseball dome, curved visor bill, top spinner button, brass spindle, and spinning twisted airfoil propeller blades.
    - **Royal Crown**: flared 6-arch scalloped gold band, puffy crimson velvet cushion, cross-arches, orb finial, and faceted ruby/sapphire/emerald gems.
    - **Champion Halo**: double-braided golden torus ring with floating angled angel-wing feather pairs and orbiting faceted diamond sparkles.
- **F-021 (0–3 AI Players Option — `GameModeConfig.cs`, `OnlineProtocol.cs`, `DoneButtonManager.cs`, `PlayersManager.cs`, `RoundManager.cs`, `DerbyArenaManager.cs`, `OnlineMultiplayerManager.cs`, `MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`)**:
  - Added persisted & online-synced `GameModeConfig.AiPlayerCount` (`0..3`, default `3`) with `CycleAiPlayerCount`, `GetAiCountDisplayLabel`, and `ComputeTotalActivePlayers(humanCount, aiCount)`.
  - Added `AI BOTS: 0..3` / `OFF (0)` selectors in the Main Menu Mode Selection Modal, Garage Lobby header ribbon, and Online Room (Host browser + connected lobby), updating open-bay labels and syncing `OnlineLobbyState.AiPlayerCount` across Host & Clients.
  - Wired `DoneButtonManager`, `PlayersManager.OnSceneLoaded`, `RoundManager`, `DerbyArenaManager`, and `OnlineMultiplayerManager` so unused non-human slots beyond `AiPlayerCount` stay cleanly disabled (`SetActive(false)`, `iaEnabled = false`).
- **F-022 (Derby Camera-Relative Directional Item Throws — `DerbyArenaEngine.cs`, `RandomModifierGet.cs`, `PaintGunScript.cs`, `PlayerPaintGun.cs`, `OilGunScript.cs`, `PlayerOilGun.cs`, `BoostModifierScript.cs`)**:
  - Added `DerbyArenaEngine.ComputeCameraRelativeThrowDirection(...)` and routed human directional item throws (`PLUNGER`, `PAINT_GUN`, `OIL`, `BOOST`) through the active camera's horizontal looking direction in Derby Mode only (`GameModeConfig.IsDerbyArena && !player.iaEnabled`), leaving Road Mode and AI bot targeting completely unchanged.
- **F-023 (Derby-Only Vertical Bomb Jump — `SaltoBomba.cs`)**:
  - Updated `SaltoBomba` so in Derby Mode only (`GameModeConfig.IsDerbyArena`), activating Bomb Jump leaps straight upward in place with zero forward horizontal launch or mid-air forward drift; Road Mode keeps its original forward jump arc unchanged.
- **Verification Results**:
  - Headless compile check: **0 compile errors**.
  - EditMode tests: **35/35 passed** (added AI count clamping/cycling/serialization tests + camera-relative throw math tests).
  - PlayMode tests: **46/46 passed** (added sculpted-hat mesh/zero-primitive/zero-collider test, 0–3 AI UI & active slot count test, and Derby camera-relative Plunger/Boost + vertical Bomb Jump tests; `MemoryBudgetPlayModeTests` confirmed **0 leaked materials**).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-07/MotorBrawl.app`): **Succeeded** (0 errors, 7.3s).



---

## Fix F-024 (Hot Potato Bomb Box Item & Mode Disabled) & F-025 (Remove Derby Floor Boost Pads & 4-Corner First Spawns)
- **F-024 (Disable Hot Potato Mode & Convert Hot Potato Bomb into an Item-Box Pickup — `HotPotatoBombModifier.cs`, `GameModeConfig.cs`, `MainMenuModeSelectorUI.cs`, `RandomModifierGet.cs`, `PlayersHUD.cs`, `VehicleTriggerAndCollisionEvents.cs`, `SmartAiPlanner.cs`, `IA.cs`)**:
  - Disabled Hot Potato as a selectable game mode (`GameModeConfig.CycleMatchMode` cycles strictly `Deathmatch <-> CrownRush`, `EnsureLoaded()` upgrades any saved `HotPotato` preference to `Deathmatch`, and `MainMenuModeSelectorUI` displays ONLY the 2 wide centered Deathmatch & Crown Rush cards with Hot Potato settings hidden).
  - Added `RandomModifierGet.ModifierTypes.HOT_POTATO_BOMB` (`COUNT == 9`) with a cached procedural 128×128 cartoon bomb icon in `PlayersHUD` so it rolls directly out of item boxes in both Road Mode and Derby Arena.
  - Built `HotPotatoBombModifier`: activating it mounts a ticking 3D `HotPotatoBombVisual` (`10s` fuse, warning beeps, glowing danger aura, world-space countdown) directly onto the activating player's car; ramming any rival (or tight bumper contact) passes the bomb tag with a `0.55s` bounce cooldown; detonation launches the holder with a huge Derby Smash blast / deducts 1 life in Deathmatch (or drops the Crown in Crown Rush) and cleans up all visuals with 0 leaked materials.
  - Wired `SmartAiPlanner` & `IA.cs` so AI bots trigger `HOT_POTATO_BOMB` near rivals, chase rivals to pass an active bomb tag, and evade bomb carriers.
- **F-025 (Remove Derby Floor Boost Pads & 4-Corner Initial Spawns — `DerbyArenaEngine.cs`, `DerbyArenaManager.cs`, `InitPlayerManager.cs`)**:
  - Removed `BuildPermanentTurboBoostPads()` from `DerbyArenaManager.BuildDerbyArena()` so zero floor boost strips spawn in Derby Arena.
  - Expanded `DerbyArenaEngine.CarSpawnRingRadius` to `24.5f` with fixed diagonal corner angles `{ 45°, 225°, 135°, 315° }` (all 4 corners occupied for 4 players; opposite diagonal corners for 2 players) and relocated the 4 rim tire barriers to cardinal edges (`0°, 90°, 180°, 270°`, `27.5m`) so corner spawn runways are wide open.
  - Fixed `InitPlayerManager.SetInitPoses()` (which previously overwrote Derby spawns with Road Mode's tight grid) and `DerbyArenaManager.PositionCarsInDerbyRing()` to sync `parent`, `localPosition`, `Rigidbody.position/rotation`, `wheelsRoot`, and `Physics.SyncTransforms()` cleanly on frame 1.
- **Verification Results**:
  - Headless compile check: **0 compile errors**.
  - EditMode tests: **35/35 passed**.
  - PlayMode tests: **47/47 passed** (added `HotPotatoBombItem_SpawnsOnActivator_PassesToRivalOnCollision_AndDetonatesOnHolder`, verified `ModeCard_HotPotato` removed, `DerbyBoostPad_0 == null`, all 4 players spawn across all 4 distinct diagonal corners at `dist >= 20m`, and `MemoryBudgetPlayModeTests` confirmed **0 leaked materials**).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-07/MotorBrawl.app`): **Succeeded** (0 errors).



---

## Fix F-026 (Derby Bomb Jump Random 360° Blast) & F-027 (Amplified Derby Area-Explosion Throw Force)
- **F-026 (Derby-Only Bomb Jump Random 360° Blast & Hang-Time Fix — `DerbyArenaEngine.cs`, `SaltoBomba.cs`)**:
  - Added `DerbyArenaEngine.ComputeDerbySaltoRandomBlastVelocity(...)` and updated `SaltoBomba.SaltoUpdate()` so in Derby Mode only (`GameModeConfig.IsDerbyArena`), landing blasts hit rivals into wild random 360° horizontal directions with upward launch, `0.48s` flight stun, yaw spin, and fiery crimson-gold spark bursts (Road Mode completely unchanged).
  - Fixed a latent prefab timing bug where `Vehicle Set 1.prefab` serialized `saltoDuration: 1.5`, causing Derby's higher vertical jump to time out in mid-air before touching down (`_activeJumpDuration = Mathf.Max(saltoDuration, 4.0f)` in Derby Mode).
- **F-027 (Amplified Derby Area-Explosion Throw Forces — `DerbyArenaEngine.cs`, `ShockwaveModifier.cs`, `GravityChaosModifier.cs`, `HotPotatoBombModifier.cs`)**:
  - Strongly amplified Derby-only throw/knockback forces and granted Derby flight stun (`ApplyDerbyKnockbackStun`) + spin so Derby's lateral grip & speed clamp never brake explosion launches (Road Mode remains `1.0x` untouched):
    - **Shockwave (Force Field)**: `DerbyShockwaveForceMultiplier 1.32 -> 1.95`, `DerbyShockwaveUpwardMultiplier 1.25 -> 1.75`, `DerbyShockwaveRadiusMultiplier 1.48 -> 1.55`, `DerbyShockwaveLockMultiplier 1.18 -> 1.55` + `0.55s` flight stun.
    - **Gravity Chaos (Black Hole)**: `DerbyBlackHoleLaunchMultiplier 1.25 -> 1.90`, `DerbyBlackHoleUpwardMultiplier = 1.80`, `DerbyBlackHolePullSpeedMultiplier 1.28 -> 1.35` + `0.60s` flight stun + camera shake.
    - **Bomb Jump (SaltoBomba)**: `DerbySaltoOutwardBlastSpeed 16.5 -> 22.0` (`1.25x` random launch velocity) + `DerbySaltoRadiusMultiplier 1.55 -> 1.60` + `0.48s` flight stun.
    - **Hot Potato Bomb item**: Derby detonation blast amplified `25 -> 34 m/s` outward, `13.5 -> 15.5 m/s` upward, `0.60s` flight stun.
- **Verification Results**:
  - Headless compile check: **0 compile errors**.
  - EditMode tests: **35/35 passed** (added F-026 random-angle blast & F-027 amplified multiplier assertions).
  - PlayMode tests: **47/47 passed** (verified F-026 Derby Bomb Jump blast speed/pop, F-027 amplified Derby Shockwave throw speed `> 24 m/s`, and `MemoryBudgetPlayModeTests` confirmed **0 leaked materials**).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-07/MotorBrawl.app`): **Succeeded** (0 errors).



---

## Fix F-028: Players HUD Visibility with < 3 AI Bots & Matching Monochrome Hot Potato Bomb Wheel Icon
- **Players HUD Disappearing When `AiPlayerCount < 3` (`PlayersHUDManager.cs`, `SceneUIBeautifier.cs`)**:
  - **Root Cause**: `TutorialWindow.Start()` hid `uiSet` on frame 0 until dismissed, so `PlayersHUDManager.Start()` ran AFTER `SceneUIBeautifier.BeautifyArenaHUD()` and executed legacy horizontal offsets (`position += new Vector3(700 / 500 / 200, 0, 0)`), shoving active player HUD cards (lives + item wheel) completely off the right edge of the screen whenever `numOfPlayers < 4`.
  - **Fix**: Removed the legacy off-screen `+700/+500/+200` shifts in `PlayersHUDManager.Start()`, cleanly toggled `SetActive(i < playersNum)`, guarded `GetPlayerLifes()` for inactive slots, and invoked `SceneUIBeautifier.BeautifyArenaHUDNow()` using sibling row indices so 1, 2, 3, and 4 active HUD cards stay crisply visible on-screen in the top-right stack.
- **Hot Potato Bomb Wheel Icon Art Style Match (`HotPotatoBomb_Icon.png`, `PlayersHUD.cs`)**:
  - Replaced the colorful procedural icon with a crisp 512×512 pure-white hollow line-art `Assets/Resources/Sprites/UIImages/HotPotatoBomb_Icon.png` Sprite on transparent background matching the exact stroke weight and minimalist silhouette style of `whitePlungerIcon.png`, `spatulaIcon.png`, `Shockwave_Icon.png`, and `GravityChaos_Icon.png`.
- **Verification Results**:
  - Headless compile check: **0 compile errors**.
  - EditMode tests: **35/35 passed**.
  - PlayMode tests: **47/47 passed** (expanded `AiPlayerCountOption_CyclesZeroToThreeInMenuAndRespectsActivePlayerSlotsInArena` to dismiss `TutorialWindow`, assert `hud0.activeInHierarchy` and on-screen `anchoredPosition.x` for `AiPlayerCount == 0`, and assert `HotPotatoBomb_Icon` loads from `Resources`; `MemoryBudgetPlayModeTests` confirmed **0 leaked materials**).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-07/MotorBrawl.app`): **Succeeded** (0 errors).



---

## Fix F-029: Disable Warning Signs in Derby Mode
- Guarded `MapWarningObstacle.InstantiateWarning(...)` to return immediately when `GameModeConfig.IsDerbyArena || DerbyArenaManager.IsDerbyActive`, and removed the Derby obstacle warning call in `DerbyArenaManager.SpawnDerbyObstacle()`, keeping Road Mode warning signs unchanged.
- **Verification Results**: `35/35` EditMode passed, `47/47` PlayMode passed (asserted 0 `MapWarningInstance` spawned in Derby Mode), macOS Universal build succeeded with 0 errors.



---

## Fix F-030 (Derby Spatula Long-Distance Throw) & F-031 (Main Menu 3D Background Visual Overhaul)
- **F-030 (Derby-Only Spatula Mega-Throw — `DerbyArenaEngine.cs`, `SpatulaIgnition.cs`)**:
  - Amplified Derby-only Spatula outward fling (`14 -> 38 m/s`), upward arc (`18 -> 21 m/s`), and reach (`1.55x -> 1.75x`), and added `0.75s` Derby flight stun (`ApplyDerbyKnockbackStun`) + tumble spin + larger camera shake & spark burst so flipped rivals sail across the Derby Arena without wheel grip braking them (Road Mode untouched).
- **F-031 (Main Menu Background Overhaul — `DecoSpawnerScript.cs`, `ObjectDisplacementScript.cs`, `ProceduralTileBeautifier.cs`, `VisualPolishManager.cs`)**:
  - Disabled the broken legacy URP-10 `FogShader` horizon box in `Menu.unity` so golden-hour atmospheric sky fog renders cleanly.
  - Upgraded `DecoSpawnerScript` to pre-populate the entire visible roadside avenue on frame 0, seat villas cleanly at ground level (`y = -0.05` instead of sunken `-2.56`), stylize every spawned prop via `VisualPolishManager.StylizeHierarchy(...)` into crisp `CarToonOutline` cel art, attach matching Mediterranean fluffy cartoon trees, retro glowing streetlamps, and terracotta flower planters (`AttachMenuRoadsideAccents`), and smooth scroll speed (`80 -> 34 m/s`).
  - Added `ProceduralTileBeautifier.BeautifyMenuScene()` dressing the Main Menu road with continuous red-and-cream 3D racing curbs, expansive `StylizedGrass` meadow wings, rolling Mediterranean horizon hills, a festive Grand Prix overhead pennant gantry arch, and floating golden sun-motes (all cached shared materials, 0 leaked materials, 0 colliders).
- **Verification Results**:
  - Headless compile check: **0 compile errors**.
  - EditMode tests: **35/35 passed**.
  - PlayMode tests: **47/47 passed** (verified F-030 Derby Spatula fling speed/arc, F-031 `MenuBackgroundBeautifier` + zero colliders + legacy `FogShader` disabled + pre-populated `MenuRoadsideAccents`, and `MemoryBudgetPlayModeTests` confirmed **0 leaked materials**).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-07/MotorBrawl.app`): **Succeeded** (0 errors).



---

## Fix F-032 (Road Mode Mario-Kart 3-2-1 Start Turbo), F-033 (Paintball Pistol No Self-Hit) & F-034 (Main Menu Scrolling Grass)
- **F-032 (Road Mode Mario-Kart 3-2-1 Countdown Engine-Heat Start Turbo & Feedback — `StartBoostEngine.cs`, `RoadStartBoostFeedback.cs`, `PlayerVehicleScript.cs`)**:
  - Built deterministic `StartBoostEngine` (`Cold < 0.34`, `Warm 0.34..0.65`, `SweetSpot 0.65..0.90`, `Overheat >= 0.90`) where holding gas heats the engine (`0.46/s`) and releasing cools it (`0.34/s`) so players can feather throttle during 3-2-1 to land in the golden Sweet Spot right on GO!
  - Built zero-leak cartoon world-space `RoadStartBoostFeedback` hovering cleanly above human cars in Road Mode during countdown: marked gold Sweet Spot & red Overheat zones, live color-shifting heat bar & exhaust smoke color (`smokeBoostParticlesStart`), rising engine-rev audio cues, and `"PERFECT TURBO!!"` / `"GOOD START!"` / `"OVERHEAT STALL!"` launch banner + instant forward surge (`+22 m/s` on `BigTurbo`, `+14 m/s` on `SmallTurbo`) or brief `0.85s` overheat sputter.
- **F-033 (Paintball Pistol No Self-Hit While Firing — `PaintGunScript.cs`, `PaintBulletScript.cs`, `FloorDecalScript.cs`)**:
  - Spawned paint droplets cleanly ahead of the shooter's bumper (`+2.35m` forward, `+0.72m` up, gentler vertical arc) with `Physics.IgnoreCollision` against all shooter colliders, and added a brief `0.55s` shooter-only spawn grace window on newly splashed floor puddles so firing never self-paints you while stepping onto floor paint afterward still paints & slows everyone (including the shooter).
- **F-034 (Main Menu Scrolling Grass Floor & Curbs — `MotorBrawl_StylizedGrass.shader`, `MotorBrawl_StylizedTrack.shader`, `ProceduralTileBeautifier.cs`)**:
  - Added `_ScrollSpeedZ` world-space Z scrolling (`default = 0.0`, keeping Road Mode & Derby Arena strictly stationary) to `MotorBrawl_StylizedGrass.shader` and `MotorBrawl_StylizedTrack.shader`, drove it at `34 m/s` on Menu-dedicated cached materials across `MenuMeadowLeft/Right`, `Tile_10`, and `PH_Straight_1 Trial`, and added `MenuGroundScroller` to loop the red-and-cream 3D racing curbs continuously at `34 m/s` in lockstep with the roadside villas.
- **Verification Results**:
  - Headless compile check: **0 compile errors**.
  - EditMode tests: **36/36 passed** (added `StartBoostEngine_MarioKartEngineHeatZones_RiseCoolLaunchAndOverheatCleanly`).
  - PlayMode tests: **48/48 passed** (added `RoadMode_MarioKartCountdownStartBoost_HeatsEngineShowsGaugeAndLaunchesTurbo`, F-033 shooter zero self-paint assertion, F-034 Menu `_ScrollSpeedZ >= 25` & `MenuScrollingCurbs` check, and `MemoryBudgetPlayModeTests` confirmed **0 leaked materials**).
  - macOS Universal build (`~/Code/MotorBrawl-builds/2026-12-07/MotorBrawl.app`): **Succeeded** (0 errors).



---

## Fix F-035 (Hide Start-Turbo Bar in Player Selector) & F-036 (Remove Static Menu Overhead Bar)
- **F-035 (`PlayerVehicleScript.cs`, `RoadStartBoostFeedback.cs`)**: Restricted Road Mode 3-2-1 start-boost countdown & `RoadStartBoostFeedback` strictly to `ProceduralMapSceneTest` (`SceneManager.GetActiveScene().name.Contains("ProceduralMap")`) so the engine-heat turbo bar never appears in `Current Building Scene` (Player Selector lobby) or `Menu`.
- **F-036 (`ProceduralTileBeautifier.cs`)**: Removed the static overhead gantry arch (`MenuArchPillar`, `MenuArchBase`, `MenuArchBeam`, `MenuArchTrim`, `MenuPennant_*`) from `BeautifyMenuScene()` so the scrolling Main Menu highway glides cleanly into the horizon with seamless motion.
- **Verification Results**: `36/36` EditMode passed, `48/48` PlayMode passed (verified `RoadStartBoostGauge == null` in `Current Building Scene`, `MenuArchBeam == null` in `Menu`, and 0 leaked materials), macOS Universal build succeeded with 0 errors.



---

## Fix F-037: Replace Square Debug Particles with Soft Glowing Orbs & Cartoon Sparks
- Created shared zero-leak `CartoonParticleMaterials.cs` generating cached `64x64` radial soft-orb and 4-ray spark-star alpha textures on properly configured transparent/additive URP `Particles/Unlit` materials (`_Surface = 1`, `SrcAlpha`/`One`, `_ZWrite = 0`, `renderQueue = 3100`).
- Wired all 7 procedural particle systems (`ProceduralTileBeautifier` Menu & Arena `AmbientSunMotes` with smooth alpha fade-in/out, `DerbyArenaManager.SpawnDerbySparkBurst`, `HotPotatoBombVisual.SpawnExplosionBurst`, `ShockwaveModifier`, `GravityChaosModifier` suction & burst, and `CrownRushVisual`) so zero square debug particle quads render anywhere in the game.
- **Verification Results**: `36/36` EditMode passed, `48/48` PlayMode passed (asserted `AmbientSunMotes` has a valid radial texture and transparent renderQueue >= 3000; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build succeeded with 0 errors.



---

## Fix F-038: Progressive Cosmetic Hat Unlocks, Test Save Isolation & Lobby Unlock Banner
- **Fresh-Start Save Migration & Test Isolation (`CosmeticHats.cs`, `CosmeticProgressionTracker.cs`)**:
  - Migrated default cosmetic persistence to `motorbrawl_cosmetics_v2.json` so players with old test-inflated saves start cleanly at `0 matches / 0 wins / 0 KOs` with only starter options (`No Hat` + `Traffic Cone`, `2/7`) and genuinely unlock the remaining 5 hats (`Top Hat`, `Viking Helmet`, `Propeller Cap`, `Royal Crown`, `Champion Halo`) by playing matches, scoring rival KOs, and winning.
  - Isolated `CosmeticProgressStore.Shared` to a session temp path whenever automated Unity tests run (`Application.isBatchMode` or Unity Test Framework runner active) so PlayMode test runs can never pollute a player's real persistent save file again.
  - Hardened `CosmeticProgressionTracker.HandlePlayerEliminated` so KOs only count rival eliminations (never crediting a lone human player dying in solo practice).
- **Lobby Unlock Celebration Banner & Progress Reset (`CosmeticHats.cs`, `HatPickerLobbyUI.cs`)**:
  - Added persisted `pendingLobbyUnlocks` queue (`QueueLobbyUnlocks` / `ConsumePendingLobbyUnlocks`) automatically populated whenever new hats unlock during a match.
  - Built non-blocking top-center Cartoon Comic `HatUnlockLobbyBanner` in `HatPickerLobbyUI` that pops in automatically on returning to `Current Building Scene` whenever new hats were unlocked, displaying the hat name(s), earned milestone(s), a one-click **`EQUIP P1`** button, and an **`OK`** dismiss button.
  - Added a **`RESET UNLOCKS`** button inside the Lobby Hats & Unlocks gallery modal so players can reset cosmetic progression cleanly anytime.
- **Verification Results**: `37/37` EditMode passed (added `FreshProgress_StartsWithOnlyStarterHats_AndQueuesPendingLobbyUnlocksAcrossReload`), `49/49` PlayMode passed (added `F038_UnlockingHatInArena_ShowsLobbyUnlockBannerOnReturn_AndSupportsQuickEquipAndReset`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build succeeded with 0 errors.



---

## Fix F-039: Remove Floating Standalone Doors on Derby Coastal Terraces
- Hardened `DerbyArenaManager.ExtractRoadHouseTemplates()` (`IsBuildingRootName` + ancestor check + minimum 3D building footprint check `>= 2.0m x 2.5m x 1.8m`) so child sub-parts like `SmallHouse_XX_Door01` inside `Obstacle_Straight_1.prefab` are never cloned standalone onto Derby coastal overlook terraces — only complete buildings spawn.
- **Verification Results**: `37/37` EditMode passed, `49/49` PlayMode passed (added F-039 assertion verifying every `DerbyVillageHouse_*` has a full 3D building footprint; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build succeeded with 0 errors.



---

## Fix F-040: Responsive Derby-Only Car Steering Overhaul
- **Root Causes Fixed (`DerbyArenaEngine.cs`, `PlayerInputs.cs`, `PlayerVehicleScript.cs`)**:
  - Raised Derby-only yaw capability from `1.25 rad/s` (~28m U-turn diameter) to responsive speed-scaled arcade yaw (`ComputeDerbyTargetYawRate`: `3.20 rad/s` low-speed pivots down to `2.55 rad/s` planted high-speed carving, ~6.8m turning radius) with snappy turn-in (`18 rad/s^2`) and rapid stop-turning damping (`24 rad/s^2`) on steer release.
  - Wired real analog steer strengths (`PlayerInputs.SteerLeftStrength` / `SteerRightStrength` instead of legacy `forward + backward`), active front `WheelCollider.steerAngle` (`±32°`) and smooth visual front wheel turning, plus Derby-only WheelCollider friction relaxation (`0.06` sideways / `0.20` forward) and `angularDrag = 1.0` so PhysX wheel friction no longer fights yaw torque.
  - Added full brake-before-reverse handling and continuous lateral velocity alignment (`DerbyLateralGripRate = 11.5`) across accelerating, coasting, braking, and reversing so releasing gas to turn never slides cars off the cliff. Road Mode remains 100% untouched.
- **Verification Results**: `38/38` EditMode passed (added `F040_DerbySteering_ComputesResponsiveYawRatesAndCrispReleaseDamping`), `50/50` PlayMode passed (added `F040_DerbySteering_CarTurnsCrisplySetsFrontWheelSteerAngleAndRedirectsVelocityWhileCoasting`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build succeeded with 0 errors.



---

## Fix F-041: Smooth 60 Hz Online Client Sync & Continuous Post-Match Lobby Continuity
- **Eliminated Online Client Lag & Rubber-Band Stutter (`OnlineMultiplayerManager.cs`, `OnlineMatchSync.cs`)**:
  - Upgraded Unity Netcode `TickRate` and `OnlineMatchSync` authoritative snapshot & input streams from `30 Hz` to **`60 Hz`**, plus generous `30s` heartbeat/disconnect timeouts so scene loads never drop clients.
  - Added immediate-on-change client input transmission (zero wait on button press/release), 3-packet item-trigger latching so item throws never drop over UDP, and sequence-ordered rejection of stale out-of-order packets on Host.
  - Disabled `RigidbodyInterpolation` (`RigidbodyInterpolation.None`) on kinematic Client cars so PhysX's FixedUpdate interpolator no longer fights per-frame Transform interpolation.
  - Upgraded `InterpolateClientWorld` to **velocity-extrapolated** car & camera targets (`cs.Position + cs.Velocity * age`, capped at `85ms`) with framerate-independent exponential smoothing (`1 - exp(-k * dt)`), plus cached per-slot components & reusable Host snapshot to eliminate per-snapshot GC/Renderer traversal overhead.
- **Synced Post-Match Return to Lobby & Multi-Match Continuity (`OnlineMultiplayerManager.cs`, `FinishRoundMenu.cs`, `OnlineMenuUI.cs`, `DoneButtonManager.cs`)**:
  - Added reliable `MsgReturnToLobby` (`HostReturnToLobby()` / `OnReceiveReturnToLobby()`) triggered when Host clicks Next Game (`RETURN TO LOBBY`) on `FinishRoundMenu`, cleanly bringing Host AND all connected Clients back to `Current Building Scene` together without disconnecting and auto-opening the connected Online Room modal ready for the next match.
  - Updated Client `FinishRoundMenu` button label to `"WAITING FOR HOST..."` (preventing Clients from stranding themselves solo) and wired `DoneButtonManager` so launching from the 3D Lobby while hosting also routes through `HostStartMatch()` for all Clients.
- **Verification Results**: `38/38` EditMode passed, `51/51` PlayMode passed (added `F041_OnlineMatch_PostMatchReturnToLobbyStaysConnectedAutoOpensRoom_AndClientExtrapolationGlidesSmoothly`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build succeeded with 0 errors.



---

## Fix F-042: Host-Authoritative World Synchronization (Road Mode & Derby Mode Boxes, Obstacles & Events)
- **Road Mode Deterministic Obstacles & Box Pickup Sync (`GenerateNewTile.cs`, `ObstacleSelectionScript.cs`, `ObstacleData.cs`, `ObstacleWithChildsData.cs`, `BoxModifierScript.cs`)**:
  - Replaced delayed next-frame `Start()` obstacle randomization (which previously ran AFTER `Random.state` was restored and used desynced `Time.timeSinceLevelLoad` tiers) with synchronous deterministic initialization (`InitializeDeterministic(seed, difficultyTier)`) driven directly from Host's exact `ObstacleSeed` and `SequenceIndex` (plus position-hash seeding for pre-placed start tiles).
  - Guarded `BoxModifierScript.OnTriggerEnter` so Online Clients never consume boxes or roll fake modifiers locally; Host broadcasts reliable `RemoveRoadBoxAtPos` / `RemoveDerbyBox` packets so pickups vanish identically on every Client (`TriggerNetworkPickup()`).
- **Derby Mode Authoritative World Object & Chaos Event Replication (`OnlineProtocol.cs`, `OnlineMultiplayerManager.cs`, `OnlineMatchSync.cs`, `DerbyArenaManager.cs`)**:
  - Added binary `OnlineWorldObjectPacket` & reliable `MsgWorldObject` channel with Host active-object state tracking and automatic full replay on `MsgClientArenaReady` (plus deferred queue in `OnlineMatchSync` so startup ordering never drops a packet).
  - Suppressed local random starter-box spawning on Derby Clients and wired Host `DerbyArenaManager` to broadcast every box spawn/pickup, obstacle spawn/expiry (`ExplosiveBarrel`, `MobileBarrel`, `JumpPad`, `Puddle`, `BumperPillar`, `BombardmentDrop`), and Chaos Event (`SpinningSweeper` with exact spin speed, `BoxFrenzy`, `TurboOverdrive`, `BombardmentBarrage`, and event end) to all Clients.
- **Verification Results**: `38/38` EditMode passed (added `OnlineWorldObjectPacket` binary round-trip assertion), `52/52` PlayMode passed (added `F042_RoadModeAndDerbyMode_ReplicateExactTilesObstaclesBoxesPickupsAndChaosEvents`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build succeeded with 0 errors.



---

## Fix F-043: Online Sync for Hot Potato Bomb & All 9 Modifier Items + Pause Return-to-Lobby Fix
- **Hot Potato Bomb Item & All 9 Modifier Items Synced Online (`OnlineProtocol.cs`, `HotPotatoBombModifier.cs`, `RandomModifierGet.cs`, `SaltoBomba.cs`, `PlayerVehicleScript.cs`, `OnlineMatchSync.cs`)**:
  - Wired `HotPotatoBombModifier.TryGetPrimaryBombState` -> `OnlineWorldSnapshot` -> `HotPotatoBombModifier.ApplyNetworkBombSnapshot` so Online Clients see the live 3D ticking bomb mounted on the exact holder car, bomb passes with spark bursts, countdown beeps, and authoritative detonation burst (`OnlineItemEventType.HotPotatoBombDetonate`).
  - Expanded `OnlineItemEventType` to cover every modifier item in the game (`Plunger`, `Spatula`, `OilGun`, `PaintGun`, `PaintCoatCar`, `SaltoBombaBlast`, `Boost`, `Shockwave`, `GravityChaos`, `HotPotatoBombDetonate`) so Host broadcasts every item activation/effect and Clients mirror all 9 items cleanly with zero errors.
- **Pause Menu Return-to-Lobby & Host-Disconnect Client Safety (`InGameMenu.cs`, `OnlineMultiplayerManager.cs`, `RoundManager.cs`)**:
  - Wired `InGameMenu.ReplayButton()` on Host to restore `Time.timeScale = 1f` and call `OnlineMultiplayerManager.Instance.HostReturnToLobby()` so Host and all connected Clients return to `Current Building Scene` together still connected with the Online Room modal open (instead of stranding Clients in a broken match).
  - Hardened Client Pause Menu so opening Pause never freezes `Time.timeScale`, never re-enables local `RandomModifierGet`, and never breaks out of the session solo (`"HOST CONTROLS LOBBY"`), added null-safety to `RoundManager.CheckPlayersAlive()`/`GetPlayerWinner()` during scene cleanup, and ensured Clients gracefully return to `Menu` if Host disconnects unexpectedly.
- **Verification Results**: `38/38` EditMode passed, `53/53` PlayMode passed (added `F043_HotPotatoBombAndAllItemsSyncOnline_AndHostPauseReturnToLobbyKeepsRoomConnected`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build succeeded with 0 errors.



---

## Fix F-044: Online Sync for Road Mode 3-2-1 Mario-Kart Start Turbo Mechanic
- **Packed Countdown Heat State & Launch Event (`OnlineProtocol.cs`, `RoadStartBoostFeedback.cs`, `PlayerVehicleScript.cs`, `OnlineMatchSync.cs`)**:
  - Added compact 1-byte `OnlineCarState.StartBoostState` (`PackStartBoost`/`UnpackStartBoost` encoding inactive, idle heat `0..100%`, or revving heat `0..100%`) and `OnlineItemEventType.StartBoostLaunch` (`SmallTurbo`, `BigTurbo`, `OverheatStall`).
  - Fixed `PlayerVehicleScript.FixedUpdate()` (`else if (!raceStarted && timerStartRace <= 0)` + `else if (!raceStarted && touchingGround)`) so remote human (`parsecEnabled`) cars fire their start-boost launch exactly once on GO instead of re-triggering on subsequent FixedUpdates.
  - Wired `OnlineMatchSync` on Clients to mirror every human car's live `RoadStartBoostFeedback` engine-heat gauge, exhaust smoke color, rev-bounce animation, and launch result toast (`PERFECT TURBO!!` / `GOOD START!` / `OVERHEAT STALL!`) directly from Host.
- **Verification Results**: `38/38` EditMode passed, `54/54` PlayMode passed (added `F044_RoadModeStartBoost_SyncsCountdownHeatGaugeAndLaunchResultFromHostToClient`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build succeeded with 0 errors.



---

## Feature F-045: Race Mode (Top-Down 3-Lap Grand Prix Circuit + Derby Physics & Dual Win Condition)
- **Mode Config, UI & Online Selection (`GameModeConfig.cs`, `OnlineProtocol.cs`, `MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`, `HotPotatoBootstrap.cs`)**:
  - Added `MatchMode.RaceMode = 3` (`IsRaceMode`, `IsDerbyArenaMapOnly`) inheriting `IsDerbyArena` so Race Mode automatically uses Derby Mode's exact steering, F-040 handling, Smash Bros knockback, camera-relative item throws, amplified items, and zero Road warning signs.
  - Added the 3rd showcase card (`ModeCard_RaceMode` — Emerald/Gold Grand Prix card) in the Main Menu Mode Select modal, Lobby header ribbon (`MAP: CIRCUIT`), and Online Browser/Room mode toggle, cycling cleanly `Deathmatch -> CrownRush -> RaceMode -> Deathmatch`.
- **Deterministic Grand Prix Circuit Core (`RaceCircuitEngine.cs`)**:
  - Built a 14-control-point, 160-sample uniform closed Catmull-Rom circuit (`TrackHalfWidth = 7.4m`, zero self-intersections, sweeping corners, middle infield hairpin, 2x2 F1 starting grid, and 12 item box stations).
  - Implemented `RaceProgressTracker` with anti-cheat sequential 8-checkpoint lap progression (`TotalLaps = 3`), live 1ST–4TH standings, compact `ushort` progress bit-packing for online snapshots, and the **dual Need-for-Madness win condition** (first to finish 3 laps wins the race OR last car standing after knocking all opponents off the circuit wins by KO).
  - Added Derby-style dynamic centroid/spread auto-zoom camera rig (`ComputeRaceCameraRig`) and circuit-aware CPU AI planner (`ComputeRaceAiTarget`) with item-box hunting and side-ram combat.
- **Mediterranean Top-Down Circuit & Match Manager (`RaceCircuitManager.cs`, `DerbyArenaManager.cs`, `VehicleTriggerAndCollisionEvents.cs`, `HotPotatoBombModifier.cs`, `IA.cs`, `OnlineMatchSync.cs`)**:
  - Procedurally builds the elevated `WorldToonCel` circuit tarmac ribbon with non-convex `MeshCollider`, visual-only alternating red/cream 3D racing curbs (open cliff drop-offs), checkered Start/Finish gantry arch, painted 2x2 F1 grid boxes, turquoise coastal bay, limestone viaduct piers, and green grass islands decorated with cloned full `LowPolyMegapolis` village houses, cartoon trees, and streetlamps (all runtime assets tracked & destroyed in `OnDestroy` for 0 leaked materials).
  - Spawns 12 respawning item boxes (`5.5s` respawn), drives the dynamic top-down Derby camera + impact shake, renders a top-center cartoon Race HUD (`LAP X / 3` + live `1ST–4TH` pills + celebratory lap pop banners), respawns fallen cars cleanly onto their last passed checkpoint facing forward, and syncs item boxes & live lap standings across Online Host and Clients.
- **Verification Results**: `42/42` EditMode passed (added `RaceModeEditModeTests`), `56/56` PlayMode passed (added `RaceModePlayModeTests`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with 0 errors.



---

## Fix F-047: Race Mode Circuit Visual Overhaul, True All-Player Center Camera & Forward Respawn Orientation
- **Circuit Visual Bug Fixes (`RaceCircuitEngine.cs`, `RaceCircuitManager.cs`, `VisualPolishManager.cs`)**:
  - Upgraded the closed circuit spline to 17 control points with dual-apex semicircular hairpins (mathematically verified `min edge forward dot > +0.64` across all 160 samples -> zero inner-edge pinching).
  - Replaced 160 overlapping curb cube primitives with ONE seamless extruded 3D beveled ribbon mesh (`RaceCircuitCurbsMesh`, 2 clean Red/Cream submeshes -> zero z-fighting, zero gaps, zero corner spikes).
  - Rebuilt the Start/Finish checkered line (`StartFinishLineStrip`) and overhead gantry front/back signs (`GantrySignFront`/`GantrySignBack`) as crisp flat quads (eliminating stretched wavy cube UVs and z-fighting).
  - Expanded the turquoise coastal bay to `950x950`, recessed viaduct piers cleanly beneath the 2.6m deck, moved streetlamps strictly outside the outer perimeter with stone plinths, hid all legacy Road Mode `fog` objects in `HideLegacyRoadAndCameraLimits()`, extended Race Mode linear fog (`260..720m`), and ensured `farClipPlane >= 650m` so high aerial zoom stays razor-sharp.
- **True All-Player Center Camera (`RaceCircuitEngine.cs`)**:
  - Removed the human-only focus override in `ComputeRaceCameraRig` so the dynamic top-down camera ALWAYS centers on the exact AABB midpoint of **all** active cars and scales smoothly (`26m..128m` height, constant `0.62` pitch ratio) to frame every racer simultaneously.
- **Forward-Pointing Respawn Rotation (`VehicleTriggerAndCollisionEvents.cs`)**:
  - Root cause: legacy `DeathScript` set `localEulerAngles` (compounding with the starting grid's `90°` parent rotation plus hardcoded `+180°/+90°` offsets), pointing respawned cars sideways off the cliff.
  - Fixed both fall and flip respawns in Race Mode to explicitly assign world-space `transform.rotation = raceRespawnRot`, `Rigidbody.rotation = raceRespawnRot`, zero `angularVelocity`, and `Physics.SyncTransforms()`, guaranteeing respawned cars face strictly forward along the checkpoint tangent (`dot > 0.98`).
- **Verification Results**: `42/42` EditMode passed (added 160-sample inner/outer non-pinch invariant & all-player center camera check), `56/56` PlayMode passed (added unified curb mesh check & post-fall forward-heading check; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), visually verified all 4 live Metal GPU renders, macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with 0 errors.



---

## Fix F-048: Race Mode Faster Top Speed, Sharper Arcade Steering & Lighter Car-on-Car Bumping
- **Race-Mode-Only High-Speed & Sharp Cornering Tuning (`RaceCircuitEngine.cs`, `PlayerVehicleScript.cs`)**:
  - Boosted Race Mode speed and acceleration specifically for the 494m Grand Prix circuit (`RaceMaxSpeedMultiplier = 1.72f`, `RaceAccelerationMultiplier = 1.95f`, full `baseMaxSpeed` active immediately on GO instead of slow Road ramp-up) while keeping Derby Mode (`1.16x`) and Road Mode (`1.0x`) untouched.
  - Added dedicated crisp arcade Race steering (`ComputeRaceTargetYawRate`, `StepRaceYawVelocity`, `RaceLowSpeedYawRate = 3.85 rad/s`, `RaceHighSpeedYawRate = 3.35 rad/s`, `RaceSteerResponseRate = 28`, `RaceSteerDampingRate = 34`, `RaceLateralGripRate = 18.5`, `RaceBrakeMultiplier = 2.40`) and ensured `SpeedRegulation` never clips Race yaw speed, making tight hairpin carving effortless with zero spin wobble.
- **Controlled Race Mode Car-on-Car Bumping (`RaceCircuitEngine.cs`, `VehicleTriggerAndCollisionEvents.cs`)**:
  - Added `ComputeRaceBumpImpulse` + `ApplyRaceBumpToCar` (~3x lighter than Derby Smash: `4.0..10.5 m/s` additive nudge, low `0.5..1.4 m/s` hop, zero knockback on gentle side rubs, brief `<= 0.11s` stagger only on heavy direct rams) and toned down Race Dash ram (`1.45x` vs Derby's `2.3x`) so side-by-side racing stays clean while cliff shoves and items still score KOs.
- **Verification Results**: `43/43` EditMode passed (added `F048_RaceModeHandling_IsFasterSharperAndBumpsMuchLighterThanDerby`), `56/56` PlayMode passed (added live Race `vehicleMaxSpeed` & `vehicleAcceleration` assertions; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with 0 errors.



---

## Fix F-049: Accurate Screen-Space Horizontal Tracking & Off-Screen Proximity Lifecycle for Road Mode Warning Signs
- **Deterministic Projection & Visibility Core (`RoadWarningCalculator.cs`)**:
  - Replaced legacy `localPosition.x * 50` one-shot warning placement with live `Camera.main.WorldToViewportPoint(...)` projection into centered `HUD` Canvas coordinates (`(vp.x - 0.5) * canvasWidth`).
  - Enforced strict off-screen proximity lifecycle: warnings appear ONLY when an obstacle is close ahead (`<= 48m` from `CameraObjective`) AND still outside the visible camera viewport (`[0.04..0.96] x [0.04..0.96]`), pin cleanly along the top edge (or side edge on sharp road curves), and immediately dismiss once the obstacle enters camera view or passes behind.
- **Live Tracked Obstacle Registration (`MapWarningObstacle.cs`, `MapWarningInstance.cs`, `VoidObstacleScript.cs`, `BarrelScript.cs`)**:
  - Added `MapWarningObstacle.RegisterTrackedObstacle(Transform, label, color)` updating active warning badges every `LateUpdate()` from each obstacle's live collider bounds center (handling straight roads, 90° curves, and rolling `MOBIL` barrels continuously), plus `MapWarningInstance.SetExternallyManaged` / `SetTrackedLocalPosition` / `DismissSmoothly` (unscaled pop-out fade).
  - Updated `VoidObstacleScript` and `BarrelScript` to register live tracked obstacles instead of firing premature warnings on tile instantiation (while keeping `InstantiateWarning` backward-compatible).
- **Verification Results**: `44/44` EditMode passed (added `RoadWarningEditModeTests`), `57/57` PlayMode passed (added `F049_RoadWarning_TracksAccurateHorizontalScreenPosition_ShowsOnlyOffScreenClose_AndHidesInView`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with 0 errors.



---

## Feature F-050: Slipping Floor (Puddle) Live Off-Screen Warning Sign in Road Mode
- **Slipping Floor Warning Registration (`PuddleObstacleScript.cs`, `MapWarningObstacle.cs`)**:
  - Wired `PuddleObstacleScript.Start()` to register with `MapWarningObstacle.RegisterTrackedObstacle(transform, "SLIP!", CartoonUITheme.ArcadeBlue)` so approaching slipping-floor puddles in Road Mode display a distinct blue `SLIP!` warning aligned accurately to their screen-space horizontal lane while close ahead off-screen and vanish once visible (staying disabled in Derby and Race Mode).
  - Added `4.5m` same-label proximity deduplication in `MapWarningObstacle.RegisterTrackedObstacle` so clustered puddles display one clean warning instead of overlapping badges.
- **Verification Results**: `44/44` EditMode passed, `57/57` PlayMode passed (extended `F049_RoadWarning` test in `VisualPolishPlayModeTests` to verify `PuddleObstacleScript` auto-registers and renders the `SLIP!` warning; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with 0 errors.



---

## Fixes F-051, F-052 & F-053: Race Mode Online Sync Overhaul, Derby Visible Puddles & Race Forward Bomb Jump
- **F-051 — Race Mode Online Multiplayer Synchronization (`RaceCircuitEngine.cs`, `RaceCircuitManager.cs`, `OnlineMatchSync.cs`, `OnlineMenuUI.cs`)**:
  - Fixed critical `UpdateItemBoxStations` consumption detection (`box == null && _stationNetIds[i] > 0`) when `BoxModifierScript.DestroyBoxCleanly()` destroys the `ObjectRoll` wrapper so picked-up Race boxes reliably broadcast `RemoveDerbyBox` to all Clients and properly wait `5.5s` before respawning.
  - Added explicit `RegisteredBit (0x4000)` to `EncodeProgress`/`DecodeProgress` so Lap-1 KOs (`0x4000`) immediately update Clients' HUD to `KO` while unused slots (`0`) stay cleanly hidden on Clients.
  - Mirrored celebratory `"P#: LAP 2/3!"` / `"FINAL LAP!!"` pop banners & SFX on Clients in `ApplyNetworkProgressSnapshot`, synced exact Race vs KO Victory headlines on Clients in `OnlineMatchSync.HandleWorldSnapshot`, and displayed `"CIRCUIT"` in the Online Room title header when Race Mode is active.
- **F-052 — Derby Mode Invisible Slipping Puddle Fix (`DerbyArenaManager.cs`)**:
  - Root cause: `Puddle.prefab`'s `WaterPuddle` child mesh sat at `localPosition.y = -0.40` (buried beneath `DerbyArenaSurfaceOverlay` at `y = 0.035`), and `FixPuddlePosition`'s `DownCol` sank it further into the 2.8m Derby deck while leaving its `SphereCollider` trigger poking invisibly above the tarmac.
  - Fixed `InstantiateDerbyObstacleBySubType(3)` to disable `FixPuddlePosition`, keep child Rigidbodies kinematic, seat `WaterPuddle` cleanly above the Derby floor at `y = +0.085f`, and align its `SphereCollider` trigger so every slippery puddle is unmistakably visible.
- **F-053 — Race Mode Forward-Leaping Bomb Jump (`SaltoBomba.cs`)**:
  - Switched Bomb Jump's in-place vertical-only launch & mid-air hold check from `GameModeConfig.IsDerbyArena` to `GameModeConfig.IsDerbyArenaMapOnly` so Race Mode leaps forward through the air (matching Road Mode) while circular Derby Arena keeps jumping straight up in place (F-023 preserved).
- **Verification Results**: `44/44` EditMode passed, `59/59` PlayMode passed (added `F051_OnlineRaceMode_...`, `F052_DerbyArena_SpawnedSlippingPuddle_...`, and F-053 forward Bomb Jump assertions in `RaceModePlayModeTests`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with 0 errors.



---

## Features F-054 & F-055: Catalan JSON Localization (+ OS Auto-Detection) & Race Mode Trailing Catch-Up Speed
- **F-054 — Catalan Language Support with Separate JSON Translation Files (`Resources/Localization/en.json`, `Resources/Localization/ca.json`, `LocalizationManager.cs`, `LocalizationUIBridge.cs`)**:
  - Stored all English and Catalan translations cleanly in separate JSON files (`Resources/Localization/en.json` and `Resources/Localization/ca.json`), loaded dynamically via `JsonUtility` with zero external dependencies.
  - Implemented automatic OS language detection (`ResolveInitialLanguage`): when `Application.systemLanguage == SystemLanguage.Catalan` and no manual preference is saved, MotorBrawl launches directly in Catalan; manual changes persist in `PlayerPrefs`.
  - Added one-click language selector pills (`LANGUAGE: ENGLISH` / `IDIOMA: CATALÀ`) in both the Main Menu (`LanguageQuickButton`) and every Settings panel (`SettingsLanguageButton`), with live lossless UI translation across menus, Mode Select, Lobby, Online Room, Hats, Pause, Race HUD, Derby events, Road warnings, and Victory headlines.
- **F-055 — Race Mode Trailing Position Catch-Up Speed Bonus (`RaceCircuitEngine.cs`, `RaceCircuitManager.cs`, `PlayerVehicleScript.cs`)**:
  - Added `RaceCircuitEngine.GetRankCatchUpSpeedMultiplier(rank, totalAlive)` scaling smoothly from `1.00x` (1st place) up to `1.15x` (last alive place) across 2-, 3-, or 4-car races, applied live to both Race Mode top speed (`SpeedRegulation`) and corner-exit acceleration (`ApplyDerbyGroundedDriving`).
- **Verification Results**: `45/45` EditMode passed (added `LocalizationEditModeTests` + F-055 catch-up curve assertions in `RaceModeEditModeTests`), `60/60` PlayMode passed (added `F054_CatalanLocalization_...` + live F-055 catch-up check in `RaceModePlayModeTests`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with 0 errors.



---

## Fixes F-056, F-057, F-058, F-059 & F-060: Options-Tab Localization Overhaul, Main Menu Road Alignment, Race Mode Catch-Up / Oil Nerf / 3-2-1 Start Boost & Online Sync
- **F-056 — Options-Tab Language Selector, Flicker-Free Translation & Balanced Proportions (`SettingsOptionLanguage.cs`, `SettingsMenuScript.cs`, `LocalizationUIBridge.cs`, `LocalizationManager.cs`, `en.json`, `ca.json`, `CartoonUITheme.cs`, `SceneUIBeautifier.cs`, `MainMenuModeSelectorUI.cs`, `HatPickerLobbyUI.cs`, `RaceCircuitManager.cs`, `MapWarningInstance.cs`, `RoadStartBoostFeedback.cs`)**:
  - Removed the floating `LanguageQuickButton` / `LocalizationMenuCanvas` from the Main Menu and integrated a native **`Language`** (`LANGUAGE` / `IDIOMA`) selector row (`SettingsOptionLanguage`) directly inside every `SettingsMenuScript` panel (both Main Menu Options and In-Game Pause Settings) with full mouse + keyboard/gamepad Up/Down/Left/Right/Accept support, null-slot skipping, EventSystem focus clearing, and 1-frame debounce.
  - Eliminated infinite English↔Catalan flickering loops by moving `LocalizationUIBridge` to `[DefaultExecutionOrder(900)] LateUpdate()` over cached UI text lists (with `CartoonUITheme.CreateComicText` dirty-hook), adding change-guards to per-frame dynamic HUD writers (`HatPickerLobbyUI`, `RaceCircuitManager`, `RoadStartBoostFeedback`), and enforcing strict translation idempotency (`Translate(Translate(s)) == Translate(s)` across 100% of static keys and dynamic templates).
  - Expanded `Resources/Localization/en.json` and `ca.json` with strict key parity covering all Menus, Options/Settings (`VOLUME`, `OST`, `SFX`, `SCREEN MODE`, `RESOLUTION`, `LANGUAGE`), Mode Select, Lobby, Hats Gallery/Banners, Online Browser/Room/Status/Colors, Pause, Race HUD, Derby Chaos banners, Crown Rush HUD/Leagues, Road Warnings, Start Boost, and Victory screens.
  - Added bounded `TMP_Text` auto-sizing and wider insets/ribbons across Main Menu buttons, Settings rows, Mode Select cards, Lobby pills, Warning pills, and Race HUD (`ApplyProportionGuard`), visually verified on live Metal GPU renders in both English and Catalan.
- **F-057 — Main Menu Road Curbs & Scrolling Lane Dashes Alignment (`ProceduralTileBeautifier.cs`, `MotorBrawl_StylizedTrack.shader`)**:
  - Measured the exact Menu highway bounds in `BeautifyMenuScene()` to seat the red-and-white racing curbs flush onto the outer sidewalk edge (`x = ±10.22`) with zero green grass gap and clamped to the road's Z extent.
  - Updated `MotorBrawl_StylizedTrack.shader` (`_ScrollSpeedZ > 0.01`, Main Menu only) to render crisp centered world-Z scrolling white lane dashes matching the 34 m/s motion of the curbs, grass, and roadside villas (Road Mode & Derby stay `_ScrollSpeedZ = 0` untouched), visually verified via live Metal GPU capture.
- **F-058 — Notorious Race Mode Trailing Catch-Up Speed (`RaceCircuitEngine.cs`, `PlayerVehicleScript.cs`)**:
  - Boosted `RaceLastPlaceCatchUpMaxMultiplier` from `1.15f` to `1.32f` (+32% top speed for last place) and scaled Race Mode corner-exit acceleration (`Mathf.Lerp(1f, raceCatchUpMult, 1.15f)`) so trailing racers can noticeably reel in and overtake leaders.
- **F-059 — Race-Mode-Only Oil Slip Nerf (`RaceCircuitEngine.cs`, `PlayerVehicleScript.cs`, `OilGunScript.cs`, `OilBulletScript.cs`, `FloorDecalScript.cs`)**:
  - Nerfed oil slipping exclusively in Race Mode (`RaceOilSlipDurationMultiplier = 0.42f` / max `0.70s` brief skid, `RaceOilSpinRate = 2.6f`, `RaceOilSidewaysKick = 1.6f`, `RaceOilLateralGripRate = 4.2f`, `RaceOilAccelScale = 0.72f`, partial counter-steering retained, and smaller/fewer oil drops) while keeping Derby Arena and Road Mode oil behavior untouched.
- **F-060 — Race Mode 3-2-1 Engine-Heat Start Boost (Offline + Online Sync) (`PlayerVehicleScript.cs`, `RoadStartBoostFeedback.cs`, `OnlineMultiplayerPlayModeTests.cs`)**:
  - Enabled the 3-2-1 hold-gas engine-heat start turbo system in Race Mode (`!GameModeConfig.IsDerbyArenaMapOnly`), ensured cars step engine heat cleanly while settling onto the starting grid, restored `vehicleMaxSpeed = savedMaxSpeed` reliably in `EndInitialTurbo` (preventing stuck stall/turbo speeds in Race Mode), scaled the world-space heat gauge for Race Mode's overhead camera, and verified Online Client→Host→Snapshot start-boost sync end-to-end.
- **Verification Results**: `46/46` EditMode passed (added `F056_Localization_StrictKeyParity_AndIdempotencyPreventInfiniteLoops`), `60/60` PlayMode passed (updated `F054_CatalanLocalization_LivesInsideOptionsTab_ZeroFlickerAndBalancedProportions`, added F-058/F-059 assertions in `RaceModePlayModeTests`, added F-060 Online Race 3-2-1 Start Boost sync checks in `OnlineMultiplayerPlayModeTests`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), live Metal GPU screenshots verified, macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with 0 errors.



---

## Fix F-061: Catalan Tutorial Card Translation & Car-Colored Race Mode Position Badges
- **Catalan Tutorial Sign Sprite (`Resources/Sprites/UIImages/HUD/Tutorial_ca.png`, `LocalizationUIBridge.cs`, `SceneUIBeautifier.cs`)**:
  - Generated a matching 1920×1080 Catalan artwork variant (`Tutorial_ca.png` + Sprite `.meta`) preserving MotorBrawl's exact cartoon styling, icons, and keycaps (`COM JUGAR`, `CONDUEIX I GIRA`, `APUNTA I DISPARA`, `TECLAT`, `COMANDAMENT`, `FRE`, `GAS`, `GAS / FRE / DIRECCIÓ`, `STICK ESQ.: DIRECCIÓ`, `APUNTA I USA OBJECTE`, `DISPAR DIRECCIONAL`, `XOCA FORT ELS RIVALS PER FER-LOS VOLAR!`, `AGAFA CAIXES D'OBJECTES!`).
  - Wired `LocalizationUIBridge.ApplyLocalizedTutorialSprite()` on scene load and live language toggle so `TutorialWindow` swaps cleanly between `Tutorial` (EN) and `Tutorial_ca` (CA).
  - Widened `MB_TutPromptPill` (`490 -> 620 px`) with single-line bounded auto-sizing (`15..22`) so the Catalan start prompt (`PREM QUALSEVOL BOTÓ PER COMENÇAR!`) fits cleanly on one centered line.
- **Race Mode Car-Colored Position Badges & Overlay Hiding (`RaceCircuitManager.cs`)**:
  - Added `ResolvePlayerCarColor(int slotIdx)` reading each player's live painted car material (`VehicleTriggerAndCollisionEvents.DefaultMaterial` / car body `MeshRenderer`) via `OnlineCarColorUtility.ResolveColorIndex` & `GetSwatchColor` (with periodic `0.45s` refresh so Online synced colors update seamlessly on Clients).
  - Updated Race Mode standing pills (`1ST..4TH` / `1R..4T`) to tint with each player's actual car color and automatically pick contrast-safe text (`InkNavy` on bright White/Yellow/Turquoise cars, crisp white otherwise).
  - Hid `_hudTopPanel` cleanly while `TutorialWindow` or Pause (`MenuSet`) is open so the Race HUD no longer sits behind the top border of the Tutorial card.
- **Verification Results**: `46/46` EditMode passed, `60/60` PlayMode passed (added F-061 assertions for `Tutorial_ca` 1920×1080 sprite loading, live EN↔CA `TutorialWindow` sprite switching in `VisualPolishPlayModeTests`, and dynamic Violet/Orange actual-car-color standing pills in `RaceModePlayModeTests`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with 0 errors.



---

## Fix F-062: Simplified Champion Halo Hat (Pure Floating Halo Ring)
- **Clean Single-Ring Halo (`CarHatAttachment.cs`)**:
  - Simplified `BuildChampionHalo` to render strictly a single smooth sculpted floating golden halo ring (`HaloRing`, `36×16` torus with `CarToonOutline` cel shading and crisp outline), removing the angel wings, orbiting star gems, and secondary outline trim.
- **Verification Results**: `46/46` EditMode passed, `60/60` PlayMode passed (updated `CosmeticHatsPlayModeTests` to assert `HatId.ChampionHalo` has strictly 1 `MeshFilter` named `HaloRing` with zero extra parts; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with 0 errors.



---

## Fix F-063: Online Multiplayer Bomb Jump Ground Aura Circle Sync
- **Bomb Jump Launch Broadcast & Client Mirroring (`OnlineProtocol.cs`, `SaltoBomba.cs`, `OnlineMatchSync.cs`)**:
  - Added `OnlineItemEventType.SaltoBombaLaunch = 12` so when any player (Host, remote Client, or AI bot) activates Bomb Jump on Host (`SaltoBomba.Activate`), Host broadcasts `SaltoBombaLaunch` reliably to all Clients with the mode flag and jump duration packed in `Seed`.
  - Added `SaltoBomba.ShowNetworkLaunchAura` / `ClearNetworkLaunchAura` + smooth `LateUpdate` ground tracking (`y = 0.16f`) and `OnDisable`/`OnDestroy` cleanup so every online Client renders the exact pulsing `RadiusBlink` landing aura circle (matching Road, Derby, and Race Mode scales) beneath any jumping player, plays `JumpSpring_SFX`, and clears the circle cleanly upon `SaltoBombaBlast`, fall-off, timeout, or KO.
  - Also instantiated Host's `explosionRadiusPrefab` directly at the car's ground X/Z position to eliminate any 1-frame spawn flash at world origin.
- **Verification Results**: `46/46` EditMode passed, `60/60` PlayMode passed (added F-063 online Bomb Jump launch aura spawn, scale, X/Z live tracking, and landing-blast cleanup assertions in `OnlineMultiplayerPlayModeTests`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with 0 errors.



---

## Fix F-064: Updated Team Credits & Roles (Added Roger Mir — AI Provider)
- **Credits Modal Update (`Menu.unity`, `SceneUIBeautifier.cs`)**:
  - Updated `CreditsText` in both `Menu.unity` and `SceneUIBeautifier.BeautifyMenu()` (widened `BGCredits` to `920×650` with bounded auto-sizing `20..30` and SunGold role accents) to display:
    - `Xavier Flores (Developer, Designer)`
    - `Elisabeth Mateu (Developer, Designer)`
    - `Joel Romero (Developer, Designer)`
    - `Jordi Herrera (Developer)`
    - `Roger Mir (AI Provider)`
- **Verification Results**: `46/46` EditMode passed, `60/60` PlayMode passed (added F-064 Credits verification assertions in `VisualPolishPlayModeTests`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with 0 errors.



---

## Feature F-065: Official English & Catalan Real-Gameplay Steam Trailers (1080p / 30fps)
- **Live Metal GPU Gameplay Capture Harness (`TrailerCapturePlayModeTests.cs`)**:
  - Added an env-gated (`MOTORBRAWL_TRAILER_DIR` + `MOTORBRAWL_TRAILER_LANG=en|ca`) 1920×1080 @ 30fps frame-accurate Metal GPU capture test that skips cleanly (`0.00s`) during normal CI/PlayMode runs and records 1,725 frames (`57.5s`) of real localized gameplay in both English and Catalan across all emblematic MotorBrawl features:
    1. Living sunny Main Menu highway & Mode Select showcase
    2. Road Mode Mario-Kart 3-2-1 Turbo Start + Paintball/Shockwave/Bomb Jump/Plunger highway combat
    3. Circular Mediterranean Derby Arena Smash Bros knockbacks, Black Hole, Bomb Jump aura, Hot Potato Bomb & Box Frenzy Chaos Event
    4. Race Mode 3-lap Mediterranean circuit aerial reveal + full-speed racing with actual car-colored standing pills (`1ST..4TH` / `1R..4T`)
    5. Crown Rush live 3D Golden Crown steals & Championship Scoreboard
    6. Garage paint & sculpted 3D hats showcase (including the simplified floating Champion Halo)
    7. Connected 4-slot Online Multiplayer Room & Victory celebration
    8. Animated MotorBrawl logo finale & Steam Wishlist CTA over the live scrolling Mediterranean highway
- **Final Steam-Ready MP4 Exports (`Trailers/MotorBrawl_Steam_Trailer_EN.mp4`, `Trailers/MotorBrawl_Steam_Trailer_CA.mp4`)**:
  - Hardware-encoded 1920×1080 H.264 High Profile @ 30fps with fast-start streaming (`moov` atom), cartoon-arcade animated lower-thirds, and mastered stereo AAC audio combining real MotorBrawl `InGameTheme.mp3` OST with synchronized in-game SFX (`321GO`, Boost, Explosion, Boing, Fast Car, Crown Payout, Finish & Fireworks).
  - Delivered both `MotorBrawl_Steam_Trailer_EN.mp4` (`26.36 MB`, `57.50s`) and `MotorBrawl_Steam_Trailer_CA.mp4` (`26.23 MB`, `57.50s`) in `Trailers/` and `~/Code/MotorBrawl-builds/2026-12-08/`.
- **Verification Results**: `46/46` EditMode passed, `61/61` PlayMode passed (`0` failures, `0` leaked materials), visual inspection of extracted frames from both final EN and CA MP4 files confirmed crisp typography, localized in-game HUDs, and clean Steam CTA outros.



---

## Fix F-066: Online Multiplayer Item Roulette Spin Animation Sync
- **Synchronized Item Roulette Spin (`OnlineProtocol.cs`, `PlayersHUD.cs`, `OnlineMatchSync.cs`)**:
  - Added `OnlineItemEventType.ItemRouletteStart = 13` so when any player picks up an item box on Host (`PlayersHUD.RollModifier`), Host broadcasts `ItemRouletteStart` reliably to all Clients with both the target rolled item index and initial roulette sprite index packed into `Seed`.
  - Added `PlayersHUD.PlayNetworkRollAnimation(finalIdx, initialIdx)` and `PlayersHUD.IsRolling` so every online Client plays `"ModifierBox_SFX"` and spins through the exact same item icon sequence in sync with Host without touching local gameplay state.
  - Guarded `OnlineMatchSync.HandleWorldSnapshot` (`!pHud.IsRolling`) so intermediate `NONE` snapshots during the 2.25s spin never clear the active roulette animation, while authoritative final-item snapshots lock cleanly onto the exact rolled item and `UpdateLifes` / `LoseHeldModifier` immediately cancel active spins on death/KO.
- **Verification Results**: `46/46` EditMode passed, `61/61` PlayMode passed (added F-066 online item roulette spin start, intermediate `NONE` snapshot preservation, sprite cycling, and authoritative final-item lock assertions in `OnlineMultiplayerPlayModeTests`; `MemoryBudgetPlayModeTests` confirmed 0 leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with 0 errors.



---

## Fix F-067: Reworked Steam Trailers (Instant Explosive Road Mode Opening + Clean Original Gameplay OST)
- **Instant High-Action Opening (`TrailerCapturePlayModeTests.cs`)**:
  - Removed the static Main Menu opener so both English and Catalan trailers open immediately on Frame 1 (`0.0s`) with pre-warmed full-speed 4-car **Road Mode** gameplay packing Paintball Pistol, Shockwave, Bomb Jump, Plunger, and Oil chaos inside the first 2 seconds.
  - Suppressed `StartAnimation` countdown overlays on mid-match action clips (Road Mode opener, Derby Arena, Crown Rush) while showcasing the real 3-2-1 Turbo Start cleanly inside the Race Mode segment.
- **Consistent Original Gameplay Audio (`Trailers/MotorBrawl_Steam_Trailer_EN.mp4`, `Trailers/MotorBrawl_Steam_Trailer_CA.mp4`)**:
  - Replaced `InGameTheme.mp3` + overlaid SFX cues with strictly the clean original in-game gameplay soundtrack (`Resources/Audio/OST/AudioFiles/bgSong.wav` / `InGameMusic_OST`, 48 kHz stereo) with smooth fade-in and fade-out (`53.00s`, `24.18 MB` EN & `24.19 MB` CA, also copied to `~/Code/MotorBrawl-builds/2026-12-08/`).
- **Verification Results**: `46/46` EditMode passed, `61/61` PlayMode passed (`0` failures, `0` leaked materials), visual verification of extracted `0.6s` opening frames confirmed explosive Road Mode action on frame 1 in both EN and CA.



---

## Fix F-068: 1080p60 4x-MSAA Single-Pass Steam Trailers + Rapid-Fire Explosive Opening Montage
- **Zero-Judder 60fps 4x-MSAA Capture (`TrailerCapturePlayModeTests.cs`)**:
  - Upgraded capture from 30fps (which suffered 50Hz-vs-30Hz physics beat-frequency judder) to **locked 60fps** (`Time.captureFramerate = 60` + `Time.fixedDeltaTime = 1f / 60f`, 1:1 physics-to-frame sync) with **4x MSAA** on the 1920×1080 `RenderTexture` and Q97 JPEG source frames.
  - Built a punchy **4-cut rapid-fire explosive opening montage (`0.0s – 6.5s`)** before the full mode showcases: tight-FOV Road Mode chaos (Black Hole, Shockwave, Paintball, Bomb Jump, SLIP warning), staged Derby Arena center Smash collision & Bomb Jump blast, Race Mode 3-wide Turn 1 drift & cliff ring-out, and Crown Rush steal.
  - Also hid any residual world-space `RoadStartBoostFeedback` gauges behind the Victory screen for spotless framing.
- **Single-Pass High-Bitrate Passthrough Mastering (`Trailers/MotorBrawl_Steam_Trailer_EN.mp4`, `Trailers/MotorBrawl_Steam_Trailer_CA.mp4`)**:
  - Eliminated double video re-encoding by encoding a single pristine `9.12 Mbps` 1080p60 H.264 High Profile stream and muxing the clean faded `bgSong.wav` (`248 kbps` AAC stereo) via `AVAssetExportPresetPassthrough` (`44.00s`, `60.00 fps`, `49.17 MB` EN & `49.20 MB` CA, also copied to `~/Code/MotorBrawl-builds/2026-12-08/`).
- **Verification Results**: `46/46` EditMode passed, `61/61` PlayMode passed (`0` failures, `0` leaked materials), AVFoundation stream inspection verified `60.00 fps` / `1920×1080` / `9.12 Mbps` video + `248 kbps` audio on both MP4s, and visual inspection confirmed crisp 4x-MSAA opening highlight cuts.



---

## Fix F-069: Race Mode Visual Bug Fixes (Islands Lamps, Crisp Navy HUD, Start-Boost Auto-Hide) & Spotless 1080p60 Steam Trailers Rebuild
- **Real In-Game Race Mode & HUD Visual Fixes (`RaceCircuitManager.cs`, `RoadStartBoostFeedback.cs`)**:
  - Seated all Race Mode retro glowing streetlamps firmly ON the scenic Mediterranean green islands instead of floating on thin poles out in the turquoise sea.
  - Replaced `RaceTopBar`'s semi-transparent untextured background + `Outline` (which caused muddy olive-brown color bleed) with opaque `CartoonUITheme.StyleComicBox(..., NavyPanel, ..., SunGold)` and rounded `CompactBarFillSprite` standing pills so Race HUD matches Crown Rush's crisp cartoon-arcade finish.
  - Lowered `RoadStartBoostFeedback` world-space canvas `sortingOrder` (`45 -> 2`) and added `LateUpdate()` auto-hide guards whenever a car is racing (`raceStarted`), AI-controlled (`iaEnabled`), past countdown (`timerStartRace <= 0`), or `FinishRoundMenu` is open — permanently eliminating stuck `HOLD GAS!` bars over racing cars and Victory modals.
- **Rebuilt Spotless 1080p60 Steam Trailers (`TrailerCapturePlayModeTests.cs`, `Trailers/MotorBrawl_Steam_Trailer_EN.mp4`, `Trailers/MotorBrawl_Steam_Trailer_CA.mp4`)**:
  - Re-captured and re-encoded both `EN` (`49.10 MB`) and `CA` (`49.25 MB`) 1080p60 4x-MSAA single-pass passthrough trailers with clean 4-wide Race Mode racing & aerial circuit reveal, 100% consistent Garage & Online Room hat labels (`7/7` unlocked in isolated test save matching the 3D hats on every car), and a clean Victory cut over Derby Arena with zero banner overlap.
- **Verification Results**: `46/46` EditMode passed, `61/61` PlayMode passed (`0` failures, `0` leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with `0` errors, and visual audit confirmed every Race Mode, Garage, Online, and Victory frame is spotless in both EN and CA.



---

## Fix F-070: Online Mode Text Chat with Silly Funny TTS & Host Server Toggle
- **Online Chat Protocol & Server Option (`GameModeConfig.cs`, `OnlineProtocol.cs`, `OnlineMultiplayerManager.cs`)**:
  - Added persisted Host server setting `GameModeConfig.OnlineChatTtsEnabled` (default `true`) synced inside `OnlineLobbyState.ChatTtsEnabled` across lobby snapshots, match start, and return-to-lobby transitions (backward-compatible binary deserialization).
  - Added `OnlineChatPacket` (`SenderSlot`, `SenderName`, `Message`, `VoiceStyle`) with strict sanitization (120-char message cap, 24-char sender cap, control-character stripping) and reliable `MB_Chat` routing (Host delivers locally + broadcasts to all Clients; Client sends to Host for slot-verified rebroadcast with Host self-echo suppression).
- **Silly Funny Multi-Voice TTS Engine (`SillyChatTtsSynthesizer.cs`)**:
  - Interactive macOS builds speak incoming chat lines via `/usr/bin/say` using `ProcessStartInfo.ArgumentList` (zero shell injection, playful slang expansions like `gg`, `lol`, `rip`, `omg`) across 4 distinct built-in novelty voices (`Zarvox`, `Boing`, `Wobble`, `Trinoids`) paired with a short cartoon bubble pop cue.
  - Cross-platform / fallback / batchmode path synthesizes pure-C# procedural cartoon formant-vowel voices (Helium Squeaker, Moonbase Wobble Robot, Goofy Duck Kazoo, Grumpy Tuba Giant; rising squeak on `?`, high squawk on `!`, goofy boing tail on laughs) directly into a 2D Unity `AudioSource` with clean temporary `AudioClip` disposal and immediate `StopSpeaking()` cancellation when TTS is disabled or on disconnect.
- **Online Chat Overlay, Host Toggle & Input Guards (`OnlineChatUI.cs`, `OnlineMenuUI.cs`, `OnlineMatchSync.cs`, `PlayerInputs.cs`, `LocalizationManager.cs`, `en.json`, `ca.json`)**:
  - Added compact bottom-left `OnlineChatUI` overlay (`DontDestroyOnLoad`, visible only during active online sessions in both the Online Room and live Arena matches) with car-color-coded feed (auto-dims after idle), `CHAT (T)` toggle, `TTS: ON / OFF` badge, `T` shortcut to type, `Enter` to send, `Esc` to cancel, and full keyboard driving/shooting/escape input locking while `OnlineChatUI.IsTypingChat` is active.
  - Added Host `TTS: ON / OFF` server toggle in both the Host Room creation panel and the connected Online Room Host controls, plus localized `| TTS: ON` / `| TTS: OFF` (`| VEU: SÍ` / `| VEU: NO`) room header status and strict EN/CA key parity (`online.tts_on`, `online.tts_off`, `online.chat_open`, `online.chat_send`, `online.chat_placeholder`).
- **Verification Results**: `47/47` EditMode passed (added `F070_OnlineChatPacket_AndServerChatTtsOption_SerializeAndSanitizeCleanly`; `F056_Localization_StrictKeyParity_AndIdempotencyPreventInfiniteLoops` verified), `62/62` PlayMode passed (added `F070_OnlineTextChat_WithSillyFunnyTts_AndHostServerToggle_WorksEndToEnd`; `MemoryBudgetPlayModeTests` confirmed `0` leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with `0` errors.



---

## Fixes F-071 & F-072: Zero-Overlap Bottom-Left Online Chat Dock, Catalan TTS Labels & Moonbase Alpha DECtalk Meme TTS
- **F-071 — Clean Bottom-Left Chat Dock & Catalan Labels (`OnlineChatUI.cs`, `OnlineMenuUI.cs`, `en.json`, `ca.json`)**:
  - Redesigned `OnlineChatUI` into a compact `332px`-wide bottom-left dock (`x = 14..346`, `y = 14`, strictly clear of the centered `OnlineMultiplayerModal` starting at `x = 370`) with a unified Navy+Gold comic bottom tray tightly grouping `[CHAT (T)]` + `[TTS: ON/OFF]`.
  - When chat is closed and empty, ONLY the compact bottom-left tray (`332×46`) is shown flush in the bottom-left corner; the message feed card opens cleanly upward only while typing or displaying messages, and pressing `Esc` to close chat no longer closes the Online Room modal on the same frame.
  - Added exact literal UI keys (`"TTS: ON"`, `"TTS: OFF"`, `"CHAT  (T)"`, `"SEND"`, `"TYPE A MESSAGE..."`) in both `en.json` and `ca.json` plus immediate `LocalizationManager.TranslateText` + `OnLanguageChanged` wiring so Catalan displays `VEU: SÍ` / `VEU: NO` / `XAT  (T)` / `ENVIA` everywhere (including the room header).
- **F-072 — Cross-Platform Moonbase Alpha / DECtalk Klatt Formant Meme TTS (`SillyChatTtsSynthesizer.cs`)**:
  - Upgraded `SillyChatTtsSynthesizer` into a 100% pure-C# 1984 Klatt/DECtalk 3-formant cascade + parallel fricative phoneme speech synthesizer (identical across Windows, macOS, and Linux, zero external OS processes, `<5ms` synthesis latency) featuring 4 iconic deadpan DECtalk personas (Perfect Paul, Huge Harry, Kit the Kid, Doctor Dennis).
  - Implemented English/Catalan grapheme-to-phoneme conversion + ~100-word pronunciation dictionary, Moonbase Alpha `[text<durationMs,pitchNote>]` / `[text<pitchNote>]` singing syntax (DECtalk notes `1..37`), stretched vowel holds (`uuuuuu`, `aaaaaa`), and iconic meme expansions (`aeiou`, `999999`, `?!` -> `"question mark exclamation point"`, `ebrbrbr`, `john madden`, `gg`, `lol`, `rip`).
- **Verification Results**: `47/47` EditMode passed (added F-071 Catalan TTS/chat & room-header checks; `F056` strict parity passed), `62/62` PlayMode passed (added F-071 zero-overlap dock bounds & closed-feed checks and F-072 Moonbase Alpha DECtalk synthesis & meme expansion checks across all 4 voices; `MemoryBudgetPlayModeTests` confirmed `0` leaked materials), macOS Universal build (`2026-12-08/MotorBrawl.app`) succeeded with `0` errors.



---

## Feature F-073: New Derby Map — Toilet Arena ("Arena Vàter") with Interactive Flush Whirlpool, Water Splashes & Online Sync
- **Map Selection, Protocol & Localization (`GameModeConfig.cs`, `OnlineProtocol.cs`, `MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`, `LocalizationManager.cs`, `en.json`, `ca.json`)**:
  - Added `ArenaMapType.ToiletArena = 2` (`TOILET ARENA` / `ARENA VÀTER`), cycling cleanly across `Road -> DerbyArena -> ToiletArena -> Road`, synced via `OnlineLobbyState.MapType` and selectable from the Main Menu Mode Select modal (`MapToiletArenaButton`), Garage Lobby map pill, and Online Room host map toggle.
  - Added `OnlineItemEventType.ToiletFlush = 14` plus strict EN/CA localization parity (`TOILET ARENA`, `MAP: TOILET`, `FLUSHED!!`, `P# FLUSHED!!` -> `P# PEL VÀTER!!`).
- **Pure Geometry, Vortex & Toilet-Aware AI Engine (`ToiletArenaEngine.cs`)**:
  - Defined the circular bathroom Derby deck (`r = 34m`) with an open circular toilet cutout (`r = 9.8m` at `z = +15.5m`), safe dry 4-corner/flank car spawns, airborne-safe flush trigger (`y <= -0.55f`), accelerating tumbling whirlpool spiral (`EvaluateFlushVortexPose`, `1.65s`), chrome lever pull animation curve, and Toilet-aware AI (`ComputeToiletAiGoal`) that avoids driving into the bowl while shoving rivals near the rim into the water.
- **Cartoon-Arcade 3D Toilet Arena & Flush Mechanics (`ToiletArenaBuilder.cs`, `DerbyArenaManager.cs`, `VehicleTriggerAndCollisionEvents.cs`, `PlayerVehicleScript.cs`, `InitPlayerManager.cs`, `IA.cs`, `OnlineMatchSync.cs`)**:
  - Built a mathematically seamless holed circular bathroom deck (`CreateHoledBathroomDeckMesh` with non-convex exact `MeshCollider`), 1024×1024 glossy checkered ceramic tile texture with yellow/navy flush hazard striping, smooth 48-segment lathed porcelain toilet bowl, raised lid & cistern tank, animated chrome flush lever + chain, spinning crystal-blue whirlpool water + surging foam ring, cartoon water splash particle fountains (`CartoonParticleMaterials`), procedural Water Splash + Toilet Flush (lever clunk -> vortex whoosh -> drain glug) `AudioClip`s, and island-seated bathroom landmarks (giant rubber ducky, toilet paper stack, bubble bathtub, flared suction-cup plungers, vanity lamps & drifting soap bubbles).
  - Falling into the toilet triggers water splashes, snaps the flush lever downward, locks driving/early-fall death while swirling & tumbling the car down the drain, then calls `VehicleTriggerAndCollisionEvents.KillFromToiletFlush()` to drop items/Crown, deduct a life (or KO), and respawn safely on dry tiles — replicated cleanly to all Online Clients.
- **Verification Results**: `48/48` EditMode passed (added `F073_ToiletArenaEngine_SpawnsVortexFlushAndAiWorkCleanly`; `F056` strict parity verified), `63/63` PlayMode passed (added `F073_ToiletDerbyArena_FlushSequenceSplashesSwirlsAndKillsCarCleanly`; `MemoryBudgetPlayModeTests` confirmed `0` leaked materials), live Metal GPU render verified the downward lever pull, swirling water vortex, splash fountain, flared plungers, and island-seated lamps, and macOS Universal build (`2026-12-14/MotorBrawl.app`) succeeded with `0` errors.



---

## Feature F-074: Single-Player Campaign Mode, Campaign Hat Unlocks, Golden Hat Finale & TF2 Unusual Hat Road Easter Egg
- **Campaign Catalog, Progression & Cosmetic Unlocks (`CampaignEngine.cs`, `CosmeticHats.cs`, `CarHatAttachment.cs`, `HatPickerLobbyUI.cs`)**:
  - Created a 6-stage Single-Player Campaign spanning every current map & mode: Lv 1 Highway Brawl (Road Deathmatch -> `Top Hat`), Lv 2 Road Crown Heist (Road Crown Rush -> `Viking Helmet`), Lv 3 Colosseum Smash (Derby Arena Deathmatch -> `Propeller Cap`), Lv 4 Royal Colosseum (Derby Arena Crown Rush -> `Royal Crown`), Lv 5 Flush Royale (Toilet Arena Deathmatch -> `Champion Halo`), and Lv 6 Grand Prix Finale (Race Mode 3 Laps / KO -> **`Golden Hat`**).
  - Shifted unlockable hats (`HatUnlockMetric.CampaignLevel` + `HatUnlockMetric.RoadEasterEgg`) so hats now unlock exclusively by clearing Campaign stages (and finding the Road Easter Egg) rather than quick-play milestones, saving cleanly to `motorbrawl_cosmetics_v3.json` with `highestCampaignLevelCleared` and `unusualHatFound`.
  - Sculpted 2 brand-new `MB_HatMesh_*` 3D hats in `CarHatAttachment.cs`: **`GoldenHat`** (24-karat trophy top-hat with crimson sash, star crest gem & subtle golden shimmer particles) and **`UnusualHat`** (`Unusual Flame Hat` collector fedora with live TF2-style Burning Flames + Orbiting Violet/Cyan Stars particles using zero-leak `CartoonParticleMaterials`), and expanded the Lobby Hats Gallery cleanly to 9 cards.
- **Campaign Menu, Auto-Launch, Failure/Retry Flow & Road Mode Easter Egg (`CampaignMenuUI.cs`, `CampaignRuntimeManager.cs`, `CampaignUnusualHatEasterEgg.cs`, `HotPotatoBootstrap.cs`, `PlayerInputs.cs`, `InGameMenu.cs`, `MainMenuManageInputs.cs`, `MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`, `en.json`, `ca.json`)**:
  - Added top-left glossy SunGold `CAMPAIGN` button on Main Menu opening a 6-card Campaign Map modal (`SINGLE-PLAYER CAMPAIGN` / `MODE CAMPANYA`) with per-level hat reward badges, lock/clear states, and secret Easter Egg tracker.
  - Added seamless single-player launch (`PlayerInputs.BindAllLocalControllersForSinglePlayer()` binding Keyboard + Gamepad directly onto P1 with P1's equipped hat + AI opponents), compact top-left stage pill, immediate **`LEVEL FAILED!` / `NIVELL FRACASSAT!`** screen with **`RETRY LEVEL`** if Player 1 dies (`OnPlayerEliminated(0)`) or loses to an AI bot, and **`LEVEL CLEARED!` / `CAMPAIGN COMPLETE!!`** celebration modal with one-click **`EQUIP REWARD HAT`** and **`NEXT LEVEL >`**.
  - Added `CampaignUnusualHatEasterEgg` on Campaign Road Mode levels (8% per spawned road tile via `GenerateNewTile.OnTileSpawned`), spawning a glowing, flaming hovering 3D TF2 Unusual Hat pickup that permanently unlocks & equips `HatId.UnusualHat` on Player 1 when driven through.
- **Verification Results**: `49/49` EditMode passed (added `F074_CampaignProgression_UnlocksAllHatsPerLevel_EndingWithGoldenHat_NotQuickPlay` & `F074_CampaignEngine_CoversAllMapsAndModes_AndRollsRareRoadUnusualEgg`; `F056` strict EN/CA key parity verified), `64/64` PlayMode passed (added `F074_CampaignMode_FailureRetry_GoldenHatReward_AndRoadUnusualEasterEgg_WorkEndToEnd` & verified all 8 sculpted hats in `SculptedHats`; `MemoryBudgetPlayModeTests` confirmed `0` leaked materials), and macOS Universal build (`2026-12-14/MotorBrawl.app`) succeeded with `0` errors.




---

## Fixes F-075, F-076 & F-077: Toilet Arena Classic-Derby Camera, Integrated Main Menu Campaign Option, Bright Campaign Car Paint & Juicy Win/Lose Popups
- **F-075 — Toilet Arena Camera & Native Main Menu Campaign Integration (`DerbyArenaManager.cs`, `SceneUIBeautifier.cs`, `CampaignMenuUI.cs`, `MainMenuManageInputs.cs`, `MenuFunctions.cs`)**:
  - Removed Toilet Arena's zoomed-out camera height/focus override in `DerbyArenaManager` so Toilet Arena follows Classic Derby Arena's exact dynamic centroid + auto-zoom framing (`DerbyArenaEngine.ComputeDynamicCameraRig`).
  - Removed the floating top-left `CampaignEntryBtn` and cloned the native slanted Main Menu button (`CampaignButton`) directly into `MainMenuButtons` at index `1` (`Play`, `Campaign`, `Settings`, `Credits`, `Exit`), adding `SceneUIBeautifier.LayoutMainMenuButtons()` (even 5-row spacing, exact `Menu_Button.png` aspect ratio, safe tapered inner label padding for EN & CA) and `MainMenuManageInputs.RefreshMainButtons()` / `SelectMainButtonByNameContains(...)` for seamless keyboard/gamepad/mouse focus.
- **F-076 — Campaign Car Paint & HUD Color Sync (`CampaignRuntimeManager.cs`)**:
  - Applied distinct vibrant `Cars_*` cartoon paint materials (`Cars_Red`, `Cars_Blue`, `Cars_Green`, `Cars_Yellow`) via `OnlineCarColorUtility.ApplyColorToCar` (updating both `MeshRenderer.sharedMaterial` and `VehicleTriggerAndCollisionEvents.DefaultMaterial`) plus `PlayersHUD.ApplyPlayerColor` during Campaign auto-launch and Arena startup so active Campaign cars never render pitch-black.
- **F-077 — Gratifying Celebratory Win & Dramatic Fail Campaign Popups (`CampaignResultCelebration.cs`, `CampaignRuntimeManager.cs`, `en.json`, `ca.json`)**:
  - Added cached procedural UI sprites (`SunburstSprite`, `StarSprite`, `JaggedBurstSprite`, `ConfettiSprite`, `SmokePuffSprite`) and cached procedural 44.1 kHz arcade `AudioClip`s (triumphant brass/chime victory fanfare, grand finale royal fanfare, rising star-pop chimes, equip sparkle ding, and impact thud + comical descending brass trombone on defeat), played with `ignoreListenerPause = true` while gameplay is paused at `Time.timeScale == 0`.
  - Added `CampaignResultPopupAnimator` running on `Time.unscaledDeltaTime`: Victory features warm flash, rotating golden sunburst rays, dual confetti cannons + floating stars, elastic pop-in card, 3 staggered popping golden victory stars, a glowing Hat Reward showcase plaque with pulsing shimmer & 6-stage progress pips, and a pulsing `NEXT LEVEL >` / `FINISH CAMPAIGN` CTA; Failure features a crimson impact flash, slam-drop + horizontal shock-shake, scrolling top/bottom diagonal hazard caution strips, rising dark cartoon smoke puffs & orange sparks, a slamming tilted `WRECKED!!` / `OUTRACED!` starburst emblem, and a pulsing `RETRY LEVEL` CTA, with strict EN/CA localization parity.
- **Verification Results**: `49/49` EditMode passed (`F056` strict EN/CA parity verified), `64/64` PlayMode passed (extended `F074` & `F073` with integrated Main Menu `CampaignButton`, vibrant `Cars_*` material, Toilet Arena dynamic camera, and F-077 popup visual/audio assertions; `MemoryBudgetPlayModeTests` confirmed `0` leaked materials), live Metal GPU screenshots verified all 5 screens, and macOS Universal build (`2026-12-14/MotorBrawl.app`) succeeded with `0` errors.




---

## Fixes F-078 & F-079: End-to-End Multiplayer Hardening, Unity Null-Coalescing Audit & Full-Arena Toilet Arena Camera
- **F-078 — Online & Local Multiplayer Hardening (`OnlineMultiplayerManager.cs`, `OnlineProtocol.cs`, `OnlineMatchSync.cs`, `OnlineMenuUI.cs`, `OnlineChatUI.cs`, `HotPotatoBootstrap.cs`, `CampaignRuntimeManager.cs`, `DerbyArenaManager.cs`, `IA.cs`, `PlayerVehicleScript.cs`, `RandomModifierGet.cs`, `PlayerInputs.cs`, `BackButtonScript.cs`, `InGameMenu.cs`, `FinishRoundMenu.cs`, `MenuFunctions.cs`, `CosmeticProgressionTracker.cs`, `HatPickerLobbyUI.cs`, `SceneUIBeautifier.cs`, `CartoonUITheme.cs`)**:
  - Guaranteed strict Campaign isolation whenever entering Online or Local Multiplayer (`StartHost`, `StartClient`, `HostStartMatch`, `OnReceiveStartMatch`, `OnJoinDiscoveredServer`, `MenuFunctions.Play`, `FinishRoundMenu.ExitButton`, `HotPotatoBootstrap.OnSceneLoaded`, and `CampaignRuntimeManager.Start`).
  - Eliminated a critical Unity Editor `MissingComponentException` in `DerbyArenaManager.BuildCircularDerbyArena` caused by `GetComponent<AudioSource>() ?? AddComponent<AudioSource>()` (which aborted Toilet Arena startup in Editor before camera setup, car placement, and box spawning) and audited/replaced all remaining `GetComponent<T>() ?? AddComponent<T>()` calls across Derby, Online, Campaign, Cosmetics, and UI scripts with explicit Unity `== null` checks.
  - Guarded `IA.FixedUpdate()`, `PlayerVehicleScript.ApplyMovement()`, and `RandomModifierGet.FixedUpdate()` with `IsCarBeingFlushed(transform)` so remote Online Client (`parsecEnabled`) and AI cars swirl cleanly down the Toilet vortex without kinematic Rigidbody errors or mid-drain item firing, and added continuous mid-vortex water splashes on Online Clients.
  - Isolated Host local controller input from remote Client & AI slots in `TransitionToOnlineArenaCoroutine()`, assigned clean `P#` / `CPU` roof labels, preserved Host's distinct assigned slot color when unpicked Clients join (`OnlineLobbyUpdatePacket.HasColor`), restored `Esc` cancel in `OnlineChatUI` while guarding `PlayerInputs`, `BackButtonScript`, and `InGameMenu` against `Esc`/menu triggers during chat, and added bounded auto-sizing & spacing to Online Room buttons.
- **F-079 — Full-Arena Dynamic Toilet Arena Camera (`DerbyArenaEngine.cs`, `DerbyArenaManager.cs`)**:
  - Added `DerbyArenaEngine.ComputeToiletDynamicCameraRig` (`y = 55..65m`, `z = -39..-46m`, `FOV = 61..66°`, subtle dynamic centroid tracking) so Toilet Arena keeps Classic Derby's live angled perspective while framing all 360° of the 68m deck, giant Toilet Bowl, flush lever, and surrounding bathroom landmarks cleanly inside the viewport at all times.
- **Verification Results**: `49/49` EditMode passed, `65/65` PlayMode passed (added `F078_MultiplayerAfterRecentChanges_CampaignIsolation_ToiletOnlineSync_NewHats_AndChatGuards` with zero-exception log guard + 5-point viewport visibility assertion in `F073_ToiletDerbyArena`; `MemoryBudgetPlayModeTests` confirmed `0` leaked materials), live Metal GPU screenshot verified the entire Toilet Arena in frame, and macOS Universal build (`2026-12-14/MotorBrawl.app`) succeeded with `0` errors.




---

## Fix F-081: Goldilocks Mid-Close Dynamic Toilet Arena Camera Tuning
- **Toilet Arena Camera Tuning (`DerbyArenaEngine.cs`, `DerbyArenaPlayModeTests.cs`)**:
  - Pulled `DerbyArenaEngine.ToiletCamera*` ~11–13m closer (`y = 44..52m`, `z = -32..-38m`, `FOV = 58..64°`, `ToiletCameraFocusClampRatio = 0.24f`) so cars look larger and closer to the action while keeping the circular Toilet Arena, both southern tire bumpers, item boxes, giant Toilet Bowl, and flush lever clearly visible in frame.
- **Verification Results**: `49/49` EditMode passed, `65/65` PlayMode passed (0 failures, 0 leaked materials), live Metal GPU render visually verified the closer balanced framing, and macOS Universal build (`2026-12-14/MotorBrawl.app`) succeeded with `0` errors.




---

## Feature F-080 & Fix F-082: Selectable Construction Yard Figure-8 Crossover Race Circuit & Clean Main Menu Sidewalks
- **F-080 — Selectable 2nd Race Mode Circuit (`CONSTRUCTION YARD` / `CIRCUIT D'OBRES`)**:
  - **Config, UI & Online Sync (`GameModeConfig.cs`, `OnlineProtocol.cs`, `OnlineMultiplayerManager.cs`, `MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`, `en.json`, `ca.json`)**:
    - Added `RaceMapType` (`CoastalCircuit = 0`, `ConstructionYard = 1`), persisted `CurrentRaceMapType`, `ToggleRaceMapType()`, and `GetRaceMapDisplayName(...)`, synced across Host & Clients via `OnlineLobbyState.RaceMapType`.
    - Updated the Main Menu Mode Select modal (top map selector pills switch to `COASTAL CIRCUIT` / `CONSTRUCTION YARD` plus an interactive `RaceMapToggleButton` directly on the Race Mode card and `Tab`/`LB-RB`/`Up`/`Down` cycling), Garage Lobby top ribbon (`MAP: COASTAL` / `MAP: CONSTRUCTION`), and Online Room host toggle & title header with strict EN/CA localization parity.
  - **Figure-8 Crossover Engine & Disambiguated AI/Progress (`RaceCircuitEngine.cs`, `IA.cs`, `RaceCircuitManager.cs`)**:
    - Added a mathematically verified 27-point, 595m closed Figure-8 spline (`min outer-curb edge forward dot = +0.968` -> zero inner-edge pinching anywhere), crossing at an exact 90° 4-way intersection at `(0, 0, 6)` (Pass 1 heading `+Z`, Pass 2 heading `-X`) with all 8 sequential checkpoints safely `>= 14.7m` clear of the crossover and 12 item boxes cleanly clear of the intersection.
    - Added per-map spline/checkpoint caching and progress-windowed `ProjectPosition(worldPos, hintProgress01, ...)` wired into both `RaceProgressTracker.UpdateCar` and `IA.cs -> ComputeRaceAiTarget(...)` so cars and AI stay 100% locked to their active Figure-8 pass through the central 4-way crossover.
  - **Industrial Construction Yard 3D Circuit & Landmarks (`ConstructionCircuitBuilder.cs`, `RaceCircuitManager.cs`)**:
    - Built a 3-submesh elevated drivable deck (`RaceCircuitDeck`, tagged `"Road"`, non-convex `MeshCollider`) pairing dark-teal industrial asphalt (Submesh 0) with a lighter warm-grey construction concrete/gravel upper-right loop (Submesh 1) and concrete viaduct retaining edges (Submesh 2), keeping open cliff drop-offs for Race Mode's dual 3-Lap / KO win condition.
    - Built seamless beveled 3D red-and-white racing curbs omitted across the intersection, a flat 512×512 4-way crossover asphalt pad (`ConstructionCrossoverPad`) with crisp white directional arrows & crosswalk stripes guarded by 4 concrete-anchored stacked red-and-white corner tire clusters, an industrial steel-truss Start/Finish gantry with checkered line & festive colored pennant bunting, an upper-right steel-frame building under construction with scaffolding & twin tall green lattice tower cranes, a western industrial straight featuring a wooden water tower, twin flush railroad tracks on concrete trestle wings, twin overhead silver-white pipe bridges (`7.4m` clearance), shipping containers & wooden crates, a textured concrete industrial chasm floor below, and perimeter brick factory warehouses with glowing windows & skylights — all visual-only (zero intrusive colliders) and 100% tracked in `_ownedAssets` for zero GPU leaks.
- **F-082 — Remove Main Menu Red-and-White Racing Curbs (`ProceduralTileBeautifier.cs`, `CosmeticHatsPlayModeTests.cs`)**:
  - Removed `MenuScrollingCurbs` (`MenuCurb_*`) from `BeautifyMenuScene()` so the Main Menu's clean beige suburban sidewalks directly meet the scrolling `StylizedGrass` meadow wings.
- **Verification Results**: `50/50` EditMode passed (added `F080_ConstructionYardCircuit_HasSmoothFigure8Crossover_DisambiguatesProgress_AndSyncsOnline`; `F056` strict EN/CA parity verified), `66/66` PlayMode passed (added `F080_ConstructionYard_BuildsFigure8Circuit_Landmarks_AndDrivesCrossoverCleanly` and updated `CosmeticHatsPlayModeTests` for F-082; `0` gameplay/UI exceptions; `MemoryBudgetPlayModeTests` confirmed `0` leaked materials), live Metal GPU screenshots visually verified the Main Menu (F-082), Mode Select modal, full Construction Yard Figure-8 overview, 4-way crossover close-up, cranes & building site, and western water tower/railroads/pipe bridges, and macOS Universal build (`2026-12-14/MotorBrawl.app`) succeeded with `0` errors.




---

## Fixes F-083 & Feature F-084: Flush Main Menu Sidewalk/Curb/Grass Alignment & Multiplayer Random Mode
- **F-083 — Restore Main Menu Red-and-White Curbs & Flush Sidewalk/Grass Alignment (`ProceduralTileBeautifier.cs`, `DecoSpawnerScript.cs`, `CosmeticHatsPlayModeTests.cs`, `RaceModePlayModeTests.cs`)**:
  - **Root Cause**: `Road_Menu` in `Menu.unity` sits at `y = -3.00..-2.62` (scaled `2.53x`, outer sidewalk edge at `x = ±19.58`), whereas the previous `MenuScrollingCurbs`, `MenuMeadowLeft/Right`, and roadside props were hardcoded around `y = 0.00` and `x = ±10.0`, causing the curbs and grass to visually float ~2.6m higher than the real beige sidewalk when viewed from street level.
  - **Fix**: Updated `ProceduralTileBeautifier.MeasureMenuRoadBounds` to measure the exact world-space `MenuSidewalkTopY` (`-2.6206`) and `MenuSidewalkHalfX` (`19.58`) of `Road_Menu`, restored `MenuScrollingCurbs` with its top seated dead-flush at `sidewalkTopY + 0.012f` and base embedded into the ground (`curbMinY = -2.969`), disabled legacy `Tile_10`, aligned `MenuMeadowLeft/Right` top flush at `sidewalkTopY - 0.005f` cleanly outside the sidewalk edge, and grounded `DecoSpawnerScript` villas, trees, lampposts, flower planters, and horizon hills onto the exact same sidewalk plane.
- **F-084 — Multiplayer `RANDOM` / `ALEATORI` Mode (Random Mode + Random Map — `GameModeConfig.cs`, `CampaignEngine.cs`, `OnlineProtocol.cs`, `OnlineMultiplayerManager.cs`, `DoneButtonManager.cs`, `HotPotatoBootstrap.cs`, `MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`, `en.json`, `ca.json`)**:
  - Added persisted `GameModeConfig.IsRandomMatchEnabled`, 4-step multiplayer cycling (`CycleMultiplayerModeSelection`: `Deathmatch -> Crown Rush -> Race Mode -> Random -> Deathmatch`), and `RollRandomMatch()` rolling uniformly across all 3 multiplayer modes (`Deathmatch`, `Crown Rush`, `Race Mode`) and their valid maps (`Road`, `Derby Arena`, `Toilet Arena`, `Coastal Circuit`, `Construction Yard`) while avoiding immediate back-to-back repeats and keeping Campaign strictly isolated (`CampaignSession.ApplyLevelToGameModeConfig` resets `IsRandomMatchEnabled = false`).
  - Added `ModeCard_Random` as a 4th card in the Main Menu Mode Select modal (`1540px` showcase panel), updated the Garage Lobby header ribbon (`< RANDOM >` / `MAP: RANDOM`) and Online Room Host controls & room title, synced `OnlineLobbyState.RandomMatchEnabled` across Host & Clients (rolling once on Host in `HostStartMatch()` so every player enters the exact same surprise mode & map), wired local launches in `DoneButtonManager`, and added a 3.8s self-destroying localized `RandomMatchToastUI` banner on Arena start.
- **Verification Results**: `51/51` EditMode passed (added `F084_MultiplayerRandomMode_CyclesCleanly_RollsAllModesAndMaps_AndSerializesOnline`; `F056` strict EN/CA parity verified), `67/67` PlayMode passed (added `F083_F084_MenuCurbsAndGrassFlushWithSidewalk_AndMultiplayerRandomModeRollsCleanly`, updated `CosmeticHatsPlayModeTests` & `HotPotatoPlayModeTests`; `0` gameplay/UI exceptions; `MemoryBudgetPlayModeTests` confirmed `0` leaked materials), live Metal GPU renders verified the flush street-level Main Menu curb/sidewalk/grass seam and 4-card Mode Select modal in both English and Catalan, and macOS Universal build (`2026-12-14/MotorBrawl.app`) succeeded with `0` errors.




---

## Polish Batch F-085 through F-094: Hat Reward Icons, Normalized Audio, ALL-CAPS UI, Overhead Car Tags, Opaque `?` Boxes, Animated Race Positions, Fading Popups, Redesigned Main Menu, Concise Mode Select & Thicker Player Selector
- **F-085 — Custom Cartoon Hat Reward Icons (`HatIconFactory.cs`, `CampaignMenuUI.cs`, `CampaignRuntimeManager.cs`, `HatPickerLobbyUI.cs`, `CosmeticProgressionTracker.cs`)**:
  - Built cached static 128×128 cartoon-outlined procedural `Sprite` icons for all 9 `HatId`s (`None`, `TrafficCone`, `TopHat`, `VikingHelmet`, `PropellerCap`, `RoyalCrown`, `ChampionHalo`, `GoldenHat`, `UnusualHat`) and wired framed icon medallions into Campaign Map level cards (`RewardHatIcon_Lv1..6`), Campaign Victory reward plaques (`VictoryHatIcon`), Lobby Unlock Banner (`UnlockBannerHatIcon`), Lobby Hats Gallery (`GalleryHatIcon_*`), and in-game Unlock Toasts (`ToastHatIcon`).
- **F-086 — Audio Volume Jump Normalization (`AudioManager.cs`, `SetVolume.cs`, `DoneButtonScript.cs`, `DerbyArenaManager.cs`, `CampaignResultCelebration.cs`, `SillyChatTtsSynthesizer.cs`, `MapWarningInstance.cs`)**:
  - Kept shared `SFX_AudioSource.volume = 1.0f` and passed normalized per-clip `[0.04..0.24]` scales directly to `PlayOneShot` (clamping old `JumpSpring_SFX` / `JumpFall_SFX` spikes), added a 4-voice pooled pitch `AudioSource` array so pitched clicks/ignitions never shift concurrent SFX pitch, normalized OST `[0.16..0.22]` without abrupt `Stop_OST` volume drops, clamped `SetVolume` mixer sliders (`SetValueWithoutNotify`), and routed all procedural external SFX (`DerbyArenaManager` toilet splash/flush, `CampaignResultCelebration`, `SillyChatTtsSynthesizer`, `MapWarningInstance`) cleanly through `AudioManager.ConfigureExternalSfxSource` & the `SFX` mixer group.
- **F-087 & F-092 — Redesigned Centered Main Menu Buttons & Global ALL-CAPS Consistency (`SceneUIBeautifier.cs`, `MenuFunctions.cs`, `LocalizationUIBridge.cs`)**:
  - Redesigned all 5 `MainMenuButtons` (`PLAY`, `CAMPAIGN`, `SETTINGS`, `CREDITS`, `EXIT`) into MotorBrawl's unified `CartoonUITheme` pill cards with InkNavy comic borders, drop shadows, crisp focus/hover color tinting, zeroed TMP margins for symmetric centered alignment, and cohesive `CanvasGroup` exit fading.
  - Enforced ALL-CAPS typography across all UI buttons in both English and Catalan (`SceneUIBeautifier` + `LocalizationUIBridge` button & ALL-CAPS case preservation).
- **F-088 — Floating Overhead `P1`..`P4` Player Identifiers Outside Road Mode (`OverheadPlayerTagHUD.cs`, `HotPotatoBootstrap.cs`)**:
  - Auto-spawns color-coded overhead `P1`..`P4` + downward pointer chevron markers above every active car in Derby Arena, Toilet Arena, Coastal Race, and Construction Race (strictly disabled in Road Mode), matching live car paint colors with distinct vibrant defaults and hiding cleanly on KO/Tutorial/Pause/Victory modals.
- **F-089 — Opaque Outlined `?` Mystery Item Boxes (`BoxModifierScript.cs`)**:
  - Replaced translucent `ItemBoxGlow` boxes with 100% opaque `MotorBrawl/URP/CarToonOutline` cubes using a cached zero-leak shared material (`MB_OpaqueQuestionBoxMat` + `MaterialPropertyBlock`) and a 256×256 golden-bordered cartoon `?` question mark texture on every face.
- **F-090 — Smooth Animated Sliding Race Position Pills (`RaceCircuitManager.cs`)**:
  - Refactored Race standing pills to persistent per-player-slot badges (`_slotPillRects[0..3]`) that smoothly glide horizontally (`1 - exp(-12.5 * dt)`) with a gentle crossing arc and overtake scale pop on position changes instead of hard-swapping/flickering.
- **F-091 — Smooth Fade-In / Fade-Out Animations on Popups & Banners (`HatPickerLobbyUI.cs`, `CosmeticProgressionTracker.cs`, `RaceCircuitManager.cs`, `HotPotatoBootstrap.cs`, `CrownRushManager.cs`, `MainMenuModeSelectorUI.cs`, `CampaignMenuUI.cs`, `OnlineMenuUI.cs`)**:
  - Added smooth `CanvasGroup` fade-in and fade-out animations with gentle slide/spring bounce across `HatUnlockLobbyBanner` (`sortingOrder = 26`), in-game `UnlockToastAnimator`, `RaceLapPopBanner`, `RandomMatchToastUI`, `CrownEventToast`, `HatsGalleryModal`, `GameModeMenuModal`, `CampaignMapModal`, and `OnlineMultiplayerModal`.
- **F-093 — Concise Bold Mode Selector & Formula-Free Crown Rush Copy (`MainMenuModeSelectorUI.cs`, `en.json`, `ca.json`)**:
  - Cut Mode Selector card text down to 2 short, punchy, larger/bolder bullets per card across `DEATHMATCH`, `CROWN RUSH`, `RACE MODE`, and `RANDOM`, removing Crown Rush math formulas (`+4/s`, `(+8)`, `(+12)`, `Final 30s = 2X!`) and adding full EN/CA parity translations (`357/357` entries).
- **F-094 — Thicker, Centered Garage Lobby Player Selector Boxes (`SceneUIBeautifier.cs`, `HatPickerLobbyUI.cs`)**:
  - Upgraded `< PLAYER 1..4 >` color bars (`342×76`), Hat bars (`406×72`), and `PRESS START` buttons (`406×72`) with world-to-local canvas center projection (`-720, -240, +240, +720`), zeroed TMP margins, chunkier arrows, and bold outlined ALL-CAPS typography.
- **Verification Results**: `51/51` EditMode passed (`0` failures; `F056` strict EN/CA parity verified), `68/68` PlayMode passed (added `F085_To_F094_PolishAudioIconsTagsBoxesRaceAndMenus_AllVerified`; `0` failures, `0` gameplay/UI exceptions, `0` leaked materials), live Metal GPU screenshots visually verified Main Menu, EN/CA Mode Select, Campaign Hat Icons, Garage Lobby Player Selector/Banner/Gallery, Race Mode, and Derby Arena, and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.




---

## Feature F-103 (`features/gemini-2026-12-04`): Retro Pixelated Shader & Visual Style Port (Shader-Only)
- **Scope Discipline**: Ported **ONLY** the retro pixelated shader visual style onto `features/gemini-2026-12-04` while keeping all original MotorBrawl vehicles, Mediterranean houses, maps, lighting, UI, and music completely untouched.
- **Screen-Space Retro Pixelate URP Pass & Subtle CRT Overlay (`MotorBrawl_RetroPixelatePass.shader`, `MotorBrawl_RetroCrtOverlay.shader`, `RetroCrtOverlay.cs`, `VisualPolishManager.cs`)**:
  - Built runtime URP `RetroPixelateRenderPass` (enqueued via `RenderPipelineManager.beginCameraRendering` at `RenderPassEvent.AfterRenderingOpaques`, zero scene/renderer YAML mutations) blitting the 3D world through `MotorBrawl/Post/RetroPixelatePass` (`320p` crisp nearest-neighbor pixel blocks + branchless 4×4 Bayer 15-bit color dithering) while keeping both `ScreenSpaceCamera` and `ScreenSpaceOverlay` UI razor-sharp at native resolution.
  - Added toggleable subtle `MotorBrawl/UI/RetroCrtOverlay` scanlines/phosphor micro-grid (`sortingOrder = 999`, `raycastTarget = false`) and delicate `0.032f` URP `ChromaticAberration`, toggling cleanly on/off with `VisualPolishManager.EnhancedVisualsEnabled` (`F8`).
- **Core Shader Retro Pixelation & SRP Batcher Purity (`MotorBrawl_CarToonOutline.shader`, `MotorBrawl_WorldToonCel.shader`, `MotorBrawl_StylizedTrack.shader`, `MotorBrawl_StylizedGrass.shader`)**:
  - Added near-plane-guarded PS1 clip-space vertex snapping (`cp.w > 0.35`, `|ndc| < 1.65`), pixelated world-space road/grass grain, and branchless array-free 4×4 Bayer 15-bit quantization (masked cleanly near pure black so dark cars stay crisp) while preserving exact palette-atlas UVs on original cars & buildings and matching `UnityPerMaterial` CBUFFERs across all `ShadowCaster` passes for 100% SRP-Batcher compatibility on Apple Metal.
- **Verification Results**: `53/53` EditMode passed (`0` failures; verified `MotorBrawl/Post/RetroPixelatePass` and `MotorBrawl/UI/RetroCrtOverlay` compile cleanly), `69/69` PlayMode passed (added `F103_PixelatedShaderStyle_KeepsOriginalModelsAndAppliesRetroPixelShadersAndCrt`; `0` failures, `0` exceptions; `MemoryBudgetPlayModeTests`: `294 -> 294` materials, `delta=0`, `563.2 -> 563.2 MB`), visually verified 4 live Metal GPU renders (`Main Menu`, `Lobby`, `Road Mode`, `Coastal Race`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Feature F-104 (`features/gemini-2026-12-04`): Ugly 1996 PSX Style Cars & World Assets
- **GPU-Welded Lumpy PSX Low-Poly Geometry & Faceted Gouraud Shading (`MotorBrawl_CarToonOutline.shader`, `MotorBrawl_WorldToonCel.shader`, `MotorBrawl_StylizedTrack.shader`, `MotorBrawl_StylizedGrass.shader`, `MotorBrawl_RetroPixelatePass.shader`)**:
  - Added scale-normalized deterministic object-space vertex quantization + lumpy asymmetrical hash offsets (`DeformPsxObjectPos`, `_PsxCrushScale`, `_PsxGrimeStrength`) across `ToonForward` and `ToonOutline` passes so cars, octagonal wheels, houses, trees, props, and hats crush into raw 1996 PSX geometry with 100% welded seams, zero holes, zero mesh leaks, and intact colliders/physics.
  - Added per-vertex PS1 Gouraud diffuse blended with outward-facing flat-triangle polygon normals, object-locked crusty low-res grime/dirt/rust blotches, tighter guarded PS1 clip-space vertex wobble (`164×123`), coarser cracked-tar asphalt & mottled turf, heavier 18-level Bayer 15-bit dithering, and authentic `240p` NTSC PSX world pixelation (keeping all `ScreenSpaceCamera` and `ScreenSpaceOverlay` UI razor-sharp at native 1080p).
  - Consolidated `MotorBrawl_WorldToonCel.shader`'s `UnityPerMaterial` CBUFFER into a shared `HLSLINCLUDE` block using `float4` color uniforms so Apple Metal SRP Batcher keeps checkered start lines (`CheckTile`) and varied rooftops (`RoofDeck`) 100% color-distinct.
- **Cached Zero-Leak Crusty PSX Textures & Beat-Up Junker Car Kit (`PsxUglyAssetStyler.cs`, `CarToonStylizer.cs`, `VisualPolishManager.cs`, `ProceduralTileBeautifier.cs`, `CarHatAttachment.cs`, `BoxModifierScript.cs`)**:
  - Built `PsxUglyAssetStyler` generating statically cached `FilterMode.Point` 15-bit Bayer-dithered textures (`64×64` crusty painted metal with panel seams, mud & rust specks; `64×64` concrete/bark grime; `32×32` steelie hubcap/muddy tread wheel; `64×24` radiator grille; `32×12` crooked license plate) and visual-only zero-collider beat-up PSX junker details (crooked rusty bumpers, pixelated radiator grilles, crooked dingy square headlights/taillights, crooked license plates, bent exhaust pipe) auto-toggled with `F8` (`PsxDetailVisibilitySync`) across gameplay cars and Main Menu showcase cars (`MenuCars/car1` & `car2`), while lifting car roof `PlayerNumText` labels clear of the lumpy PSX roofs.
  - Converted `?` mystery item boxes (`BoxModifierScript`) to crunchy `64×64` `FilterMode.Point` Bayer-dithered rusty wooden PSX crates with jagged pixel `?` faces.
- **Verification Results**: `53/53` EditMode passed (`0` failures, `0` shader/compile errors), `69/69` PlayMode passed (`0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `300 -> 300` materials, `delta=0`, `571.5 -> 571.6 MB`), visually verified 4 live Metal GPU renders (`Main Menu`, `Garage Lobby`, `City Road`, `Coastal Race`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors (`12.5s`).

---

## Features F-105 & F-106 (`features/gemini-2026-12-04`): Cursed 1998 PS1 Menus + Rusty Street-Punk ("Macarrilla") PSX Cars
- **F-105 — Cursed 1998 Bootleg PS1 Menus Ported from `feature/newStyle` (`CartoonUITheme.cs`, `SceneUIBeautifier.cs`, `OverheadPlayerTagHUD.cs`, `RaceCircuitManager.cs`)**:
  - Ported the `FilterMode.Point` stepped-chamfer 3D beveled Bayer-dithered UI sprites, diagonal hard pixel drop shadows, loud 1998 bootleg palette, skewed italic-bold arcade typography, `CursedUiWobble` breathing headers/title logo, `CartoonButtonJuice` goofy jiggle tilt, slanted loud-colored Main Menu buttons (with `lRt.localRotation = Quaternion.identity` keeping labels right-side-up), bottom-right `MOTOR BRAWL '98 // DISC VER. 0.98` disc badge (`MB_BootlegStamp`), top-left tilted `>> 100% REAL '98 EDITION <<` sticker (`MB_CursedSticker`), and bold skewed italic Race HUD / overhead `P1`..`P4` tag typography across all menus and HUDs.
- **F-106 — Rusty Street-Punk ("Macarrilla") PSX Car Upgrades & Metal CBUFFER Purity (`PsxUglyAssetStyler.cs`, `CarToonStylizer.cs`, `MotorBrawl_CarToonOutline.shader`, `MotorBrawl_StylizedTrack.shader`, `MotorBrawl_StylizedGrass.shader`)**:
  - Preserved the normal MotorBrawl car bodies and sunlit world aesthetic while making every gameplay and Main Menu car grittier and more street-tuned: upgraded the cached `64×64` `FilterMode.Point` car paint texture with heavier iron-oxide rust blisters, lower rocker corrosion, primer-grey body-filler patches, silver duct-tape strips, scratches, and a cheap DIY twin racing stripe; added crooked oversized hazard-striped/duct-taped DIY rear GT spoilers (`MB_PsxSpoilerTex`), crooked bolted-on primer hood intake scoops, angry V-taped headlight eyebrows ("pestañas macarras"), front chin splitters, and twin upturned rusty exhaust pipes (zero colliders, auto-toggled via `F8`).
  - Unified `UnityPerMaterial` into a single shared `HLSLINCLUDE` `float4` CBUFFER block across `MotorBrawl_CarToonOutline.shader`, `MotorBrawl_StylizedTrack.shader`, and `MotorBrawl_StylizedGrass.shader`, eliminating Apple Metal SRP Batcher frame-1 color glitches across every shader.
- **Verification Results**: `53/53` EditMode passed (`0` failures, `0` shader/compile errors), `69/69` PlayMode passed (`0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `301 -> 301` materials, `delta=0`, `538.3 -> 538.4 MB`), visually verified 5 live Metal GPU renders (`Main Menu`, `Mode Select`, `Garage Lobby`, `City Road`, `Coastal Race`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Features F-107, F-108 & F-109 (`features/gemini-2026-12-04`): Integrated Car Front Rust, Sunset Skybox World Rework & Mode-Aware Pixelation
- **F-107 — Seamless Mesh-Integrated Car Rust & Flush Street-Punk Mods (`PsxUglyAssetStyler.cs`, `MotorBrawl_CarToonOutline.shader`)**:
  - Removed all detached floating front bumper, chin splitter, grille, headlight, eyebrow, hood scoop, and plate boxes so every car's real modeled nose, headlights, grille, license plate, and hood vent remain 100% cohesive and unobstructed.
  - Integrated weathered lower-body rocker/bumper rust patina, soot bands, and bright-headlight-preserving grime directly into `MotorBrawl_CarToonOutline.shader`, keeping only flush-anchored rear street-punk mods (deeply anchored crooked hazard-striped rear GT spoiler, twin upturned rusty exhaust pipes, and a bent rear-fender CB whip antenna with yellow ball topper).
- **F-108 — Ported Cursed 1998 Sunset Skybox & Cohesive Golden-Hour World Rework (`MotorBrawl_RetroCursedSky.shader`, `PsxUglyAssetStyler.cs`, `VisualPolishManager.cs`, `CarToonStylizer.cs`, `ProceduralTileBeautifier.cs`, `MotorBrawl_StylizedTrack.shader`, `MotorBrawl_StylizedGrass.shader`, `RaceCircuitManager.cs`, `DerbyArenaManager.cs`)**:
  - Ported `MotorBrawl/URP/RetroCursedSky` (upgraded to Metal-safe branchless `Bayer4x4` and `float4` `UnityPerMaterial` CBUFFER, toggled cleanly via `F8`) with dithered indigo-magenta-tangerine-gold horizon gradient, warm sun halo, VHS-cut pixelated sun disc, glowing cloud streaks, and zenith stars.
  - Harmonized world lighting and surfaces to the sunset skybox: angled golden-amber sunset directional sun, dusk-violet trilight ambient and shadow tints, atmospheric sunset-rose horizon fog, golden-orange tarmac sunset sheen, deeper golden-hour turf, twilight coastal bay water (`CoastalCircuit` & `DerbyArena`), and subtle rose-gold CRT bloom.
- **F-109 — Mode-Aware Crisp Pixelation (`RetroCrtOverlay.cs`)**:
  - Kept full chunky `240p` PSX pixelation (`_PixelHeight = 240`, `_ColorSteps = 18`, `_DitherStrength = 0.84`) in Road Mode, Main Menu, and Garage Lobby, while automatically dialing back pixelation to crisp readable `460p` (`_PixelHeight = 460`, `_ColorSteps = 26`, `_DitherStrength = 0.45`) in all wide-camera modes (Derby Arena, Toilet Arena, Coastal Race, Construction Race) so zoomed-out cars, `?` boxes, and hazards stay crystal clear.
- **Verification Results**: `54/54` EditMode passed (added `MotorBrawl/URP/RetroCursedSky` compile check; `0` shader/compile errors), `69/69` PlayMode passed (added skybox + mode-aware `240p` vs `460p` assertions; `0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `299 -> 299` materials, `delta=0`, `586.3 -> 586.3 MB`), visually verified 6 live Metal GPU renders (`Main Menu`, `Mode Select`, `Garage Lobby`, `City Road 240p`, `Coastal Race 460p`, `Derby Arena 460p`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Features F-110, F-111, F-112 & F-113 (`features/gemini-2026-12-04`): Big Bomb Car Timer & Explosion Audio, 1998 PS1 Retro OST/SFX Remake, Adapted Sunset-Chrome Title Logo & Global Retro Cursed Typography
- **F-110 — Big Visible Bomb Countdown Timer & Silent Detonation Fix (`HotPotatoBombVisual.cs`, `HotPotatoBombModifier.cs`)**:
  - Fixed silent bomb-item explosions (`Hit_SFX.prefab` had a null `AudioClip`) by routing detonation through `PlayExplosionSfx()` -> `"ExplodingBarrel_SFX"` (`0.92f` scale) and countdown/pass ticks through `"CountdownNumbers_SFX"`.
  - Added a large razor-sharp `ScreenSpaceOverlay` countdown badge (`BombTimerOverlayCanvas`, `sortingOrder = 22`, `182×70` beveled CRT pill, `44–48pt` `RubikGlitch` digits flashing SunGold/White on HotCrimson in the final `3.5s` with pulsing tilt) anchored via `Camera.WorldToViewportPoint` dead-center above the bomb carrier car across every resolution with zero 3D occlusion.
- **F-111 — Complete 1998 PS1 Street-Punk Retro OST & SFX Remake (`PsxRetroAudioSynthesizer.cs`, `AudioManager.cs`)**:
  - Built a statically cached zero-leak `22.05 kHz` 11-bit SPU-grit procedural synthesizer generating 3 full 8-bar looping 1998 PS1 soundtracks (`Psx98_MainMenu_OST` 132 BPM sunset arcade anthem, `Psx98_Lobby_OST` 118 BPM garage funk, `Psx98_InGame_OST` 152 BPM turbo street-brawler) and 22 distinct retro arcade SFX clips covering 100% of `Play_SFX` keys (including crunchy explosions, impacts, turbo boost, countdown beeps, ignition, jump spring/slam, crate pickup, oil splat, paint spray, plunger pop/latch, umbrella whoosh, fall whistle, KO, respawn warp, color spray, UI hover/click, and coastal gulls).
  - Routed `AudioManager.Play_OST` and both `Play_SFX` overloads through `PsxRetroAudioSynthesizer` first while preserving F-086 normalized volumes and `_pitchVoicePool`.
- **F-112 — Adapted 1998 PS1 Sunset-Chrome Retro Cursed Title Logo (`Game_Title2.png`, `Game_Title2.png.meta`)**:
  - Recreated `Game_Title2.png` (`2555×512`, `filterMode: 0` Point) in `RubikGlitch-Regular` at `511×102` upscaled `NEAREST` with a sunset-chrome flame gradient, wavy chrome horizon bar, subtle rust specks, 3D stepped bevels, CRT scanlines, 4×4 Bayer dithering, thick `#0B041B` ink outline, hot-magenta 3D extrusion, hard pixel drop shadow, and the two original blue/purple car silhouettes preserved behind `MOTOR` and `BRAWL`.
- **F-113 — Global Retro Cursed Typography (`Fonts/Jersey10-Regular.ttf`, `Fonts/RubikGlitch-Regular.ttf`, `Fonts/OFL.txt`, `CartoonUITheme.cs`, `SceneUIBeautifier.cs`, `RaceCircuitManager.cs`, `HotPotatoBombVisual.cs`)**:
  - Bundled official SIL OFL 1.1 fonts (`RubikGlitch-Regular` for hero buttons, modal ribbons, mode card titles, Race `LAP`, overhead tags, and the bomb timer; `Jersey10-Regular` calibrated at `FaceInfo.scale = 1.24f` for crisp pixelated body/HUD/pill copy) with full English and Catalan (`ÀÁÈÉÍÒÓÚÇÑ·`) glyph preloading, `LiberationSans SDF` fallback, and `HideFlags.DontUnloadUnusedAsset` zero-leak caching across all scenes.
- **Verification Results**: `54/54` EditMode passed (`0` failures, `0` shader/compile errors), `69/69` PlayMode passed (expanded `F103_PixelatedShaderStyle_KeepsOriginalModelsAndAppliesRetroPixelShadersAndCrt` to verify big bomb badge geometry, non-null `Psx98_Explosion_SFX` detonation playback, retro OST playback, and `MB_Jersey10_TMP`/`MB_RubikGlitch_TMP` font caching; `0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `315 -> 315` materials, `delta=0`, `529.7 -> 529.8 MB`), visually verified 7 live Metal GPU renders (`Main Menu`, `Mode Select`, `Garage Lobby`, `City Road`, `Bomb Timer Car`, `Coastal Race`, `Derby Arena`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Feature F-114 (`features/gemini-2026-12-04`): Bomb Timer Stacked Cleanly Above `P1..P4` + Crisp TMP SDF Outlines on `P1..P4` & `3, 2, 1, Drive them wild!`
- **Zero-Leak TextMeshPro SDF Outlined Material Helper (`CartoonUITheme.cs`)**:
  - Bumped dynamic SDF atlas padding from `6` to `9` on `MB_Jersey10_TMP` and `MB_RubikGlitch_TMP` for generous outline headroom, and added statically cached `CartoonUITheme.ApplyCrispTextOutline(...)` (`OUTLINE_ON` + optional `UNDERLAY_ON` via `ShaderUtilities.UpdateShaderRatios` and `HideFlags.DontUnloadUnusedAsset`, replacing no-op uGUI `Outline`/`Shadow` components on `TextMeshProUGUI` with zero leaked materials).
- **Bomb Timer Strictly Above `P1..P4` & Bold Outlined Overhead Tags (`OverheadPlayerTagHUD.cs`, `HotPotatoBombVisual.cs`)**:
  - Upgraded `OverheadPlayerTagHUD` `P1..P4` labels to real TMP SDF dark ink outlines (`outlineWidth = 0.34f`, `faceDilate = 0.10f` + hard underlay shadow) with thicker pointer chevron ink borders, and exposed `TryGetTagAnchoredPosition(...)`.
  - Detached `BombTimerOverlayCanvas` (`sortingOrder = 42`) into a clean root `Canvas` destroyed in `OnDestroy()`, applied `ApplyCrispTextOutline(...)` to the countdown digits, and aligned `HotPotatoBombVisual.SyncScreenBadgePosition()` pixel-for-pixel directly over `OverheadPlayerTagHUD`'s `P1..P4` tag (`+8px` clear gap strictly above `P1..P4` in Derby, Toilet, and Race modes; Road Mode keeps its clean over-car placement).
- **Crisp Outlined Start Countdown (`SceneUIBeautifier.cs`)**:
  - Styled `StartAnimation` (`3`, `2`, `1`, `Drive them wild!` / `A TOT GAS!`) with chunky `Jersey10-Regular` + tight TMP SDF dark ink outline (`outlineWidth = 0.16f`, `faceDilate = 0.02f`, calibrated for `StartAnimation`'s `6.03×10.66` scaled RectTransforms with zero blotching).
- **Verification Results**: `54/54` EditMode passed (`0` failures), `69/69` PlayMode passed (added F-114 `OUTLINE_ON` assertions on `StartAnimation` & `OverheadPlayerTagHUD`, plus strict Toilet Arena non-overlap and dead-center X alignment checks; `0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `304 -> 304` materials, `delta=0`, `535.3 -> 535.4 MB`), visually verified live Metal GPU renders (`08_f114_countdown_outline.png`, `09_f114_toilet_bomb_above_p_tag.png`, `07_bomb_timer_car.png`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Features F-119 through F-123 (`features/gemini-2026-12-04`): Bomb-UI Bottom Start Turbo Gauge, Zero-Z-Fighting Derby Floor, Retro Crown & Unusual Hat Badges, Unmistakable Crown Carrier & Retro Road Warning Signs
- **F-119 — Large Bomb-UI-Styled Bottom-Docked Start Turbo Gauge (`RoadStartBoostFeedback.cs`)**:
  - Replaced the tiny pixelated WorldSpace heat bar with a crisp root `ScreenSpaceOverlay` (`sortingOrder = 44`) bottom-center HUD dock (`420×128` for 1 human, auto-docking 2–4 local human players side-by-side with color-coded `P1..P4` badges) completely clear of all cars on the grid, `P1..P4` tags, and countdown numbers in both Road Mode and Race Mode.
  - Matched `HotPotatoBombVisual`'s 1998 PS1 beveled CRT `NavyPanel` + glowing zone border + hard diagonal pixel drop shadow + `RubikGlitch`/`Jersey10` SDF-outlined status & prompt + chunky golden sweet-spot / crimson overheat bar with live white needle marker (zero leaked materials).
- **F-120 — Eliminated Flickering Black Radial Triangles on Derby Arena Floor (`DerbyArenaManager.cs`, `RaceCircuitManager.cs`)**:
  - Kept the full closed 48-segment cylinder mesh on `DerbyArenaDeck`'s `MeshCollider` (`y = 0.000`, `convex = true`) while giving its visual `MeshFilter` a top-cap-free rim cylinder (`includeTopCap: false`) so zero coplanar triangles sit under `DerbyArenaSurfaceOverlay` (`WorldToonCel` with PS1 clip-space snapping), lifted `DerbyRacingCurbs` cleanly above the tarmac overlay (`y = 0.097f`), and raised Race Mode's `StartFinishLineStrip` to `y = 0.080f`.
- **F-121 & F-122 — Retro Cursed On-Map Crown & Unusual Hat Labels + Unmistakable Crown Carrier (`CrownRushVisual.cs`, `HotPotatoBombVisual.cs`, `CampaignUnusualHatEasterEgg.cs`, `CampaignMenuUI.cs`)**:
  - Upgraded `CrownRushVisual` with a crisp root `ScreenSpaceOverlay` 1998 retro cursed badge (`CrownWorldBadgeCanvas`, `sortingOrder = 41`, RoyalCrown icon + `RubikGlitch` SDF-outlined `"GRAB CROWN!"` / `"CROWN!"` / `"2X CROWN!"`) stacked pixel-locked directly above the carrier's `P1..P4` tag (with `HotPotatoBombVisual` auto-offsetting `+64px` if a car holds both Crown and Bomb), enlarged the carried 3D Crown (`1.52x`), kept a golden spotlight beam on the carrier, and added a high-contrast `#090316` dark-ink outer halo behind the bright pulsing gold ground ring so the Crown holder pops immediately even on bright white Toilet Arena tiles.
  - Added a matching RoyalPurple/SunGold retro cursed `ScreenSpaceOverlay` `"UNUSUAL HAT!"` badge with the Unusual Flame Hat icon above the Campaign Road pickup, upgraded the `"UNUSUAL HAT FOUND!!"` toast to `RubikGlitch` + SDF outline, and framed the Campaign Map bottom Unusual Hat hint inside a crisp retro `NavyDeep` CRT pill (`CampaignMenuUI`).
- **F-123 — 1998 PS1 Retro Cursed Road Mode Warning Signs (`warningSign.png`, `warningSign.png.meta`, `MapWarningInstance.cs`)**:
  - Recreated `warningSign.png` (`512×512`, `filterMode: 0` Point) from chunky `64×64` pixel art with Bayer-dithered crimson-to-orange bevels, CRT scanlines, golden hazard face, glitch-slashed `!`, and hard diagonal pixel drop shadow, and restyled `WarningLabelPill` into a beveled `NavyPanel` CRT card with accent border and `RubikGlitch` SDF-outlined text.
- **Verification Results**: `54/54` EditMode passed (`0` failures), `69/69` PlayMode passed (added F-119..F-123 assertions in `VisualPolishPlayModeTests`; `0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `306 -> 306` materials, `delta=0`, `542.4 -> 542.4 MB`), visually verified live Metal GPU renders (`10_f119_f121_f123_road_ui.png`, `06_derby_sunset.png`, `11_f121_f122_toilet_crown_carrier.png`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Features F-124 through F-127 (`features/gemini-2026-12-04`): Pause Badge Hiding & Upright Labels, Single-Card Mode Select Carousel, Symmetric Garage Lobby Bay Padding & Online Modal Layering
- **F-124 — Hide World-Tracked Badges on Pause/Blocking Modals + Fix Flipped Pause Button Labels (`InGameMenu.cs`, `SceneUIBeautifier.cs`, `CrownRushVisual.cs`, `HotPotatoBombVisual.cs`, `RoadStartBoostFeedback.cs`, `CampaignUnusualHatEasterEgg.cs`)**:
  - Exposed `InGameMenu.IsAnyPauseMenuOpen` and centralized `SceneUIBeautifier.IsBlockingArenaModalOpen()` (covering Pause `MenuSet`, Pause `Settings`, `TutorialWindow`, `FinishRoundMenu`, and `CampaignRuntimeManager` result screens); hid all screen-space world-tracked badges (`CrownWorldBadgeCanvas`, `BombTimerOverlayCanvas`, `RoadStartBoostCanvas`, `UnusualHatBadgeCanvas`) cleanly whenever any blocking arena modal is open.
  - Reset `localRotation = Quaternion.identity` on all 4 Pause buttons (`Continue`, `Replay`, `Settings`, `Exit`) and inside `StyleNormalizedActionButton(...)`, eliminating the scene-baked 180° upside-down label rotation on `REPLAY` and `EXIT`.
- **F-125 — Single-Card Centered Mode Select Carousel (`MainMenuModeSelectorUI.cs`)**:
  - Redesigned `SELECT GAME MODE` (`1220×748`) into a clean single-card centered carousel (`700×448` card at `x=0`) displaying strictly ONE game mode at a time (`DEATHMATCH`, `CROWN RUSH`, `RACE MODE`, `RANDOM`) with `CanvasGroup` visibility toggling (keeping all `ModeCard_*` objects addressable while `VisibleModeCardCount == 1`).
  - Added two chunky clickable SunGold retro arrow buttons (`ModeCarouselPrevButton` `<` and `ModeCarouselNextButton` `>`), 4 clickable page indicator dots (`CarouselDot_0..3`) + `1/4..4/4` counter, smooth slide + pop transitions, and per-frame deduplicated Left/Right Arrow, A/D, Controller D-Pad, and Left Stick mode switching.
- **F-126 — Symmetric Garage Lobby Bay Column Padding (`SceneUIBeautifier.cs`, `HatPickerLobbyUI.cs`)**:
  - Aligned all 4 Lobby rows (`PRESS START OR CLICK`, `< PLAYER 1..4 >`, `HAT (UP/DN)`, `PRESS START`) to the exact `EdgeLines` divider centers (`x = -705, -225, +225, +705` across `[-960..-450]`, `[-450..0]`, `[0..+450]`, `[+450..+960]`), matched `HatPicker` and `PRESS START` widths (`384px`, symmetric `33px` inner-bay margins), and sized `< PLAYER 1..4 >` to `292×74` + `42×42` arrows at `±174px` (`30px` clear of every black vertical divider with zero overlap).
- **F-127 — Online Multiplayer Modal Above Hat Pickers (`OnlineMenuUI.cs`)**:
  - Raised `OnlineMultiplayerCanvas.sortingOrder` from `18` to `32` (strictly above `HatPickerLobbyCanvas = 26` and `GameModeSelectorCanvas = 22`) so the `ONLINE MULTIPLAYER` modal always renders cleanly on top of the dimmed Garage Lobby with zero Hat Picker bleed-through.
- **Verification Results**: `54/54` EditMode passed (`0` failures), `69/69` PlayMode passed (added F-124..F-127 assertions in `VisualPolishPlayModeTests`; `0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `305 -> 305` materials, `delta=0`, `540.7 -> 540.8 MB`), visually verified 3 fresh live Metal GPU renders (`05_mode_select_cursed_menu.png`, `02_lobby_pixelated_original.png`, `12_f127_online_modal_over_lobby.png`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Features F-128 & F-129 (`features/gemini-2026-12-04`): Coherent 1998 PS1 Lobby Player Boxes & Frantic Randomized Gameplay OST Variants
- **F-128 — Coherent 1998 PS1 Garage Lobby `PLAYER 1..4` Color Boxes & Inset Retro Arrows (`SceneUIBeautifier.cs`, `HatPickerLobbyUI.cs`, `ChangeColor.cs`, `en.json`, `ca.json`)**:
  - Fixed the Frame-1 scale capture race in `HatPickerLobbyUI.UpdateRowFocusVisuals()` where the scene's baked non-uniform `Bg` scale (`1.414 × 0.475`) was captured before `SceneUIBeautifier.BeautifyLobby()` ran on Frame 2 and subsequently lerped `Bg` back into a flattened pancake every frame; gated focus animations behind `SceneUIBeautifier.IsActiveLobbyBeautified`, locked `Bg.localScale = Vector3.one`, and animated the unified `ChangeColor` root so the box, label, tag, and arrows scale cleanly together with zero aspect distortion.
  - Redesigned `PLAYER 1..4` color boxes to match `HatPicker` and `PRESS START` identically (`384×72` beveled 1998 PS1 pill tinted with each car's live paint color, equal vertical bay pitch `-74 / -240 / -404`, crisp SDF-outlined ALL-CAPS player label, matching top-perched `COLOR (UP/DN)` / `COLOR < >` EN/CA mini-tag, and consistent `48×48` SunGold retro square `<` / `>` buttons cleanly inset `10px` inside the box replacing the legacy protruding chevron sprites).
- **F-129 — Frantic 1998 PS1 Soundtrack & 3 Randomized Simple Gameplay OST Variants (`PsxRetroAudioSynthesizer.cs`)**:
  - Boosted Main Menu (`132 -> 146 BPM`) and Garage Lobby (`118 -> 132 BPM`) tempos for cohesive arcade energy.
  - Replaced the single gameplay track with 3 distinct, clean, super-frantic 8-bar looping PS1 arcade gameplay variants (`Psx98_InGame_OST_1` "Turbo Rush '98" at `174 BPM` Em, `Psx98_InGame_OST_2` "Nitro Riot '98" at `178 BPM` Am breakbeat, and `Psx98_InGame_OST_3` "Overdrive Brawl '98" at `182 BPM` Gm) driven by relentless 16th-note octave bass, 16th sparkle arpeggios, tight arcade drums with bar 4/8 fills, and catchy simple melodies; `TryGetRetroTrack("InGameMusic_OST", ...)` randomizes across all 3 variants per match while preventing back-to-back repeats (statically cached, zero clip leaks).
- **Verification Results**: `54/54` EditMode passed (`0` failures; strict EN/CA localization parity verified), `69/69` PlayMode passed (added 25-frame settled Lobby F-128 non-squash/inset-arrow assertions and F-129 3-variant non-repeat randomization assertions in `VisualPolishPlayModeTests`; `0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `304 -> 304` materials, `delta=0`, `564.0 -> 564.0 MB`), visually verified settled live Metal GPU Lobby renders (`02_lobby_pixelated_original.png`, `12_f127_online_modal_over_lobby.png`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Feature F-132 (`features/gemini-2026-12-04`): Authentic Stereo Chaotic Frantic PSX CD-DA Soundtrack (Zero MIDI Feel)
- **F-132 — Full Stereo PlayStation 1 CD-DA Chaotic Frantic Soundtrack (`Assets/Resources/Audio/OST/Psx98/*.wav`, `PsxRetroAudioSynthesizer.cs`)**:
  - Replaced the MIDI-like square/saw step-sequenced soundtrack with 5 seamless, tail-wrapped 32 kHz stereo PSX CD-DA audio tracks featuring sliced & stutter-chopped Amen/jungle/big-beat drum breaks (32nd/64th snare rushes & reverse chops), warm rolling Reese sub-bass, liquid TB-303 acid lines, spaced high-gain 4×12 Karplus-Strong distortion guitar riffs, lush 90s PS1 Rhodes / Korg M1 rave piano chords, massive Akai Orchestra Hits, vinyl turntable scratches, formant hype vocal chops, stereo SPU Schroeder reverb, ping-pong delay, and kick-sidechained CD-DA bus mastering:
    - `Psx98_InGame_OST_1.wav` ("Amen Chaos '98", `176 BPM`, Em — chaotic PSX Jungle + lush Rhodes + Reese + scratches)
    - `Psx98_InGame_OST_2.wav` ("Twisted Big Beat '98", `166 BPM`, Am — stomping Big-Beat + heavy spaced punk guitars + scratches)
    - `Psx98_InGame_OST_3.wav` ("Ridge Acid Rush '98", `182 BPM`, Gm — hyper-frantic Jungle + Korg M1 rave piano + liquid TB-303 acid)
    - `Psx98_MainMenu_OST.wav` ("PSX '98 Street Ignition", `148 BPM`, Dm — gritty sunset Big-Beat punk + Rhodes + scratches)
    - `Psx98_Lobby_OST.wav` ("Garage Scratch '98", `138 BPM`, Cm — funky chaotic PS1 breakbeat + Rhodes + scratches + vocal chops)
  - Updated `PsxRetroAudioSynthesizer.cs` to load the stereo CD-DA tracks from `Resources/Audio/OST/Psx98/` with static caching and no-immediate-repeat random selection across all 3 gameplay tracks per match.
- **Verification Results**: Ear-verified all 5 rendered tracks directly, `54/54` EditMode passed (`0` failures), `69/69` PlayMode passed (added F-132 stereo `channels == 2 && frequency >= 32000` assertions across Main Menu & all 3 randomized gameplay tracks in `VisualPolishPlayModeTests`; `0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `311 -> 311` materials, `delta=0`, `530.5 -> 530.6 MB`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Feature F-134 (`features/gemini-2026-12-04`): Relaxed Head-Nodding Mid-Tempo Electro-Breaks / Street-Funk PSX Soundtrack
- **F-134 — Mid-Tempo Swung *Lethal League Blaze* Electro-Breaks & Street-Funk PSX CD-DA OST (`Assets/Resources/Audio/OST/Psx98/*.wav`, `PsxRetroAudioSynthesizer.cs`)**:
  - Replaced the hyper-fast `166–182 BPM` jungle tempos with relaxed, heavy, head-nodding `106–128 BPM` swung boom-bap / electro-breaks / bass-hop grooves featuring spacious pocket drums (fat kick, cracking snare + hand-clap on beats 2 & 4, swung vinyl hi-hats), rubbery Moog/FM funk basslines with real rhythmic rests, auto-wah clavinet, lush 90s Rhodes, Korg M1 piano stabs, spaced funk-rock guitar power chords, tasteful Akai Orchestra Hit accents, DJ vinyl turntable scratches, hype vocal chops, and gliding analog street-synth B-section hooks:
    - `Psx98_InGame_OST_1.wav` ("Headbanger Break '98", `118 BPM`, Em — electro-breaks + auto-wah clav + gliding street-synth lead)
    - `Psx98_InGame_OST_2.wav` ("Street Funk Brawl '98", `124 BPM`, Am — big-beat funk + spaced crunch rock guitars + scratches)
    - `Psx98_InGame_OST_3.wav` ("Cyber Groove '98", `128 BPM`, Gm — upbeat electro-funk + Korg M1 house/funk piano stabs)
    - `Psx98_MainMenu_OST.wav` ("Sunset Bounce '98", `112 BPM`, Dm — laid-back swaggy boom-bap street anthem + Rhodes + scratches)
    - `Psx98_Lobby_OST.wav` ("Garage Chill-Funk '98", `106 BPM`, Cm — smooth swung garage hip-hop/breaks + warm Rhodes + scratches)
- **Verification Results**: Ear-verified all 5 rendered tracks directly, `54/54` EditMode passed (`0` failures), `69/69` PlayMode passed (`0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `317 -> 317` materials, `delta=0`, `574.2 -> 574.3 MB`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Fixes F-135, F-136 & F-137 (`features/gemini-2026-12-04`): Slower Race Standings Swap, Clean Flat Hollow Crown Carrier Aura & High-Contrast Toilet Arena Wet Floor Puddle
- **F-135 — Slow, Readable Race Mode Standings Pill Transition (`RaceCircuitManager.cs`)**:
  - Replaced the snappy exponential rank-swap slide (`1 - exp(-12.5 * dt)`, `~0.18s`) with critically damped `Mathf.SmoothDamp` (`StandingSlideSmoothTime = 0.42f`, per-slot velocity tracking, `maxSpeed = 620f`, ~1.0s full rank swap — ~6× slower), smoothly damped vertical crossing arc (`1 - exp(-5.2 * dt)`), and gentler overtake swell (`dtUnscaled * 1.15f`) so overtakes glide clearly across the top bar.
- **F-136 — Clean Flat Hollow Crown Carrier Aura in Road Mode & Arenas (`CrownRushVisual.cs`)**:
  - Hid the tall `_beaconPillar` cylinder whenever the Crown is carried by a car (`AttachToCar`), reserving it exclusively for the loose pickup Crown (`PlaceLooseAt`), with shadow casting and shadow reception disabled across all aura meshes.
  - Replaced the tilted/clipping child disk with statically cached zero-leak flat hollow annular ring meshes (`_sharedOuterRingMesh`, `_sharedInnerRingMesh`, upward `+Y` winding) inside a detached world-space `_groundAuraRoot` (cleaned up in `OnDestroy`) kept strictly flat (`Quaternion.identity`), centered under `vehicleChasis`, and zero-GC `Physics.RaycastNonAlloc`-seated at `bestGroundY + 0.14f` above tarmac/tiles (hiding cleanly below `y < -2f` or when the Crown is hidden).
- **F-137 — High-Contrast Visible Wet Floor Puddle & Caution Sign in Toilet Arena (`DerbyArenaManager.cs`)**:
  - Replaced the near-invisible `_Alpha = 0.15` pale blue `CartoonPuddleWater_Material` appearance against bright white/mint Toilet Arena ceramic tiles with a zero-leak cached organic wobbly splash disc mesh (`GetCachedPuddleDiscMesh`) and `Universal Render Pipeline/Unlit` `128×128` `FilterMode.Point` vivid cobalt/azure water texture (`GetCachedWetPuddleMaterial`) featuring concentric bright cyan ripple rings, glossy white cartoon highlights, and a dark-navy comic ink rim (`WetPuddleInkRim` strictly beneath `WaterPuddle` and `WetPuddleVisualDisc`, zero colliders, zero shadows).
  - Attached a zero-collider iconic yellow bathroom `WetFloorCautionSign` A-frame caution sign with a crimson hazard exclamation mark on each puddle's edge in Toilet Arena (`_isToiletArena`).
- **Verification Results**: Visually verified live Metal GPU renders (`13_f136_road_crown_carrier_clean.png`, `11_f137_toilet_wet_puddle_clean.png`), `54/54` EditMode passed (`0` failures), `69/69` PlayMode passed (added F-135, F-136, and F-137 assertions in `VisualPolishPlayModeTests`; `0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `312 -> 312` materials, `delta=0`, `546.4 -> 546.5 MB`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Fixes F-138, F-139 & F-140 (`features/gemini-2026-12-04`): Crisp Title "M" Logo, HD Equal-Beat 3-2-1 Countdown & Catalan Localization Fix
- **F-138 — Unmistakable Retro "M" in Main Menu `MOTOR BRAWL` Logo (`Assets/Resources/Sprites/UIImages/Game_Title2.png`)**:
  - Replaced the distorted glitch-sliced first letter (which read like a "K"/"X") on the exact `5×` logical pixel grid (`511×102` -> `2555×512`) with a bold, unmistakable retro "M" featuring straight vertical outer legs, a clean open center V-valley, subtle outer-edge-only VHS glitch ticks, and byte-exact matched sunset-chrome Bayer dither, hot-pink `(+2, +3)` 3D bevel, and dark ink outline/shadow while keeping `OTOR BRAWL` and both winged car emblems untouched.
- **F-139 — Crisp 1080p HD 3-2-1 "Drive them wild!" Countdown & Metronomic Equal Beat Timing (`RaceStartAnim.anim`, `CartoonUITheme.cs`, `SceneUIBeautifier.cs`, `PlayerVehicleScript.cs`, `TutorialWindow.cs`)**:
  - Eliminated the legacy non-uniform `(6.03 × 10.66)` RectTransform stretch, tiny 10-pixel bitmap font scaling blur, off-center offset, and `MoveInitText` physics drift; added `CartoonUITheme.GetHighResCountdownFont()` (`86pt` smooth vector `LiberationSans SDF`, full EN+CA glyphs) and styled all 4 countdown labels in `SceneUIBeautifier.cs` at `localScale = Vector3.one`, dead-centered native HD sizes (`240pt` for `3/2/1`, `124pt` for `DRIVE THEM WILD!` / `A TOT GAS!`), bold italic arcade sunset gradient, and thick `InkNavy` 360° SDF outline + shadow.
  - Re-timed `RaceStartAnim.anim` so `3` (`0.90..1.95s`), `2` (`1.95..3.00s`), and `1` (`3.00..4.05s`) each last an **identical `1.05s`** with identical `0.22s` pop-in curves and zero dead gaps (removing the legacy `0.48s` gap before `1` and `1.77s` linger on `1`), triggering `"DRIVE THEM WILD!"` immediately at `4.05s` and `BGSong` at `4.10s`, and lock-stepped `PlayerVehicleScript.CountdownLaunchSeconds = 4.05f` inside `TutorialWindow.DismissNow()` so cars always launch on the exact GO beat.
- **F-140 — Catalan Campaign Lv 5 Translation Fix (`Assets/Resources/Localization/ca.json`)**:
  - Replaced Spanish `"DESAFIO DEL VÀTER"` (`FLUSH ROYALE`) with proper Catalan `"REPTE DEL VÀTER"` and audited all 359 Catalan entries in `ca.json` for Castilianisms.
- **Verification Results**: Visually verified live Metal GPU renders (`01_f138_menu_title_m_clean.png`, `08_f139_countdown_hd_clean.png`), `54/54` EditMode passed (`0` failures; strict EN/CA parity verified), `69/69` PlayMode passed (added F-138, F-139 resolution + sampled `RaceStartAnim` equal-beat timing, and F-140 assertions in `VisualPolishPlayModeTests`; `0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `316 -> 316` materials, `delta=0`, `520.0 -> 520.1 MB`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Fixes F-141 & F-142 (`features/gemini-2026-12-04`): Comprehensive Online Multiplayer Bug-Fix Sweep & High-Res Retro Countdown Typography
- **F-141 — Full End-to-End Online Multiplayer Bug-Fix Audit (`OnlineProtocol.cs`, `OnlineMultiplayerManager.cs`, `OnlineMatchSync.cs`, `OnlineMenuUI.cs`, `OnlineChatUI.cs`, `GravityChaosModifier.cs`, `CrownRushManager.cs`, `PlayersManager.cs`, `PlayersHUDManager.cs`, `RoundManager.cs`, `RaceCircuitManager.cs`, `PlayerVehicleScript.cs`, `InGameMenu.cs`, `FinishRoundMenu.cs`)**:
  - **Connecting State Guard**: Added `IsConnectedToRoom` and `IsConnecting` so `OnlineMenuUI` stays on `BrowserPanel` with a clickable `"CANCEL CONNECT"` button while awaiting handshake instead of flipping prematurely into an empty `0/4` `LobbyPanel`.
  - **Late Mid-Match Join Protection**: Host rejects mid-match join attempts cleanly instead of trapping late Clients in an eternal lobby, and the LAN browser disables `"IN MATCH"` / `"FULL"` room join buttons.
  - **Cross-Match Buffer Hygiene**: Replaced partial `_pendingClientTiles.Clear()` calls with full `ClearWorldReplicationBuffers()` across `StartClient`, `OnReceiveStartMatch`, and `OnReceiveReturnToLobby` so stale Derby/Race boxes, obstacles, and Chaos Events never leak from Match 1 into Match 2.
  - **Slot Compaction & Mid-Match Disconnect CPU Handover**: Added `OnlineLobbyState.CompactOccupiedSlots()` on lobby departure & match start (preventing duplicate `"Player 3"` names and missing middle-bay cars/HUD/win detection), preserved online slot active states across `PlayersManager`, `PlayersHUDManager`, `RoundManager`, and `RaceCircuitManager`, and added `HandOverDisconnectedSlotToCpu(slot)` on Host so a mid-match dropped Client immediately clears stuck inputs and transitions smoothly to Smart CPU.
  - **Online UI & Chat Layering**: Raised `OnlineChatCanvas.sortingOrder` from `26` to `36` (above `OnlineMultiplayerCanvas = 32`) so bottom-left chat stays bright and clickable while the Online Room modal is open, enabled auto-sizing on `_lobbyTitleText`, and synced connected Map button labels directly from `LobbyState`.
  - **Gameplay & Sync Accuracy**: Fixed Race Mode Client dynamic camera human/bot framing (`LobbyState.Slots[i].Occupied`), guarded `PlayerVehicleScript.ActivateIAStartTurbo()` behind `iaEnabled` so remote human Clients never get random AI start boost on Host, added `GravityChaosModifier.ActivateNetworkMirror(ev.Origin, ev.Seed)` so Client Black Holes spawn at Host's exact origin with zero kinematic-physics fighting, matched Client Crown Rush victory headline (`"PLAYER X CROWNED CHAMPION!"`), guarded redundant 60 Hz `PlaceLooseAt` calls in `CrownRushManager`, and disconnected active online sessions cleanly inside `InGameMenu.ExitButton()` and `FinishRoundMenu.ExitButton()`.
- **F-142 — High-Res Retro `Jersey10` 3-2-1 "Drive them wild!" Countdown Typography (`CartoonUITheme.cs`, `SceneUIBeautifier.cs`, `RaceStartAnim.anim`)**:
  - Restored authentic upright retro pixel `Jersey10-Regular` typography on the 3-2-1 countdown backed by a dedicated statically cached `120pt` `2048×2048` (`16px` SDF padding) font atlas (`MB_Jersey10_HD_TMP`) rendered at native 1:1 scale (`272pt` / `156pt`, zero `6.03×10.66` stretch blur, keeping exact equal `1.05s` beats).
- **Verification Results**: Visually verified live Metal GPU render (`08_f142_countdown_retro_hd_clean.png`), `55/55` EditMode passed (added `F141_LobbySlotCompaction_PreservesClientCustomizationAndAvoidsDuplicateNames`), `70/70` PlayMode passed (added `F141_OnlineAuditFixes_ConnectingGuardChatLayerCpuHandoverAndExactBlackHoleOrigin` + F-142 `Jersey10_HD` assertion; `0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `307 -> 307` materials, `delta=0`, `553.5 -> 553.5 MB`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Fix F-143 (`features/gemini-2026-12-04`): Preserve Dark SDF Outline on 3-2-1 Countdown in Online Mode
- **Root Cause & Fix (`SceneUIBeautifier.cs`)**:
  - In Online Mode, `OnlineMatchSync.Start()` dismissed `TutorialWindow` on Frame 1 before `VisualPolishManager`'s Frame-2 `BeautifyActiveScene()` sweep; `ApplyRetroFontToAllSceneUiText()` did not whitelist `CartoonUITheme.GetHighResCountdownFont()` (`MB_Jersey10_HD_TMP`), so it overwrote `StartAnimation`'s font back to `MB_Jersey10_TMP` and wiped its `OUTLINE_ON` shared material.
  - Whitelisted `GetHighResCountdownFont()` inside `ApplyRetroFontToAllSceneUiText()` and attached a zero-leak `CountdownOutlineKeeper` component to each `StartAnimation` label so activating `3`, `2`, `1`, and `Drive them wild!` from inactive during `RaceStartAnim` always preserves `MB_Jersey10_HD_TMP` and its dark `InkNavy` SDF outline across both Online (Host & Client) and Local matches.
- **Verification Results**: `55/55` EditMode passed (`0` failures), `70/70` PlayMode passed (added F-143 Online Mode post-Frame-2 activation outline assertions in `OnlineMultiplayerPlayModeTests`; `0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `319 -> 319` materials, `delta=0`, `552.2 -> 552.3 MB`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Fix F-144 (`features/gemini-2026-12-04`): Vibrant Distinct Online CPU Car Colors & Single-Line CPU Roof Labels
- **Root Cause & Fix (`OnlineProtocol.cs`, `OnlineMultiplayerManager.cs`)**:
  - `OnlineLobbyState()` previously seeded slot defaults sequentially (`0..3`), and `EnsureDistinctBotColors(12)` kept indices `1` (`Cars_BlueDark`, which renders nearly pitch charcoal-black under PSX lighting), `2` (`Cars_Brown`), and `3` (`Cars_Gray`) for Online CPU slots and default newly-joining Clients.
  - Added curated `OnlineLobbyState.VibrantColorPreferenceOrder = { 7, 0, 11, 4, 8, 6, 5, 10, 9 }` (Red, Electric Blue, Sun Yellow, Arcade Green, Turquoise, Pink, Orange, White, Violet — skipping dark/drab `1=BlueDark`, `2=Brown`, `3=Gray`), updated `OnlineLobbyState()`, `AssignClient()`, and `EnsureDistinctBotColors(12)` to always pick unused bright arcade colors for bots and default joining Clients, and refreshed bot colors immediately whenever Host or Client changes car color in the Online Room (`SetLocalColor`, `OnReceiveLobbyUpdate`).
  - Also set `enableWordWrapping = false`, `overflowMode = Overflow`, and `fontSize = 22f` on Online CPU car roof labels in `TransitionToOnlineArenaCoroutine()` and `HandOverDisconnectedSlotToCpu()` so `"CPU"` renders cleanly on one single line instead of wrapping onto two lines (`CP / U`).
- **Verification Results**: Visually verified live Metal GPU render before & after (`f144_online_road.png`: bright Electric Blue & Sun Yellow CPU cars with crisp single-line `CPU` roof tags), `56/56` EditMode passed (added `F144_OnlineCpuBotsAndDefaultClients_AlwaysPickBrightDistinctColorsNeverDarkDefaults`), `71/71` PlayMode passed (added `F144_OnlineCpuCars_RenderBrightDistinctColorsAndSingleLineCpuLabel`; `0` failures, `0` critical exceptions; `MemoryBudgetPlayModeTests`: `314 -> 314` materials, `delta=0`, `566.9 -> 567.0 MB`), and macOS Universal build (`2026-12-15/MotorBrawl.app`) succeeded with `0` errors.

---

## Backend Hardening F-146 (`features/gemini-2026-12-04`): Full-Codebase Micro & Macro Debugging, Leak Elimination, and Stability Sweep
- **Scope & Preservation Guarantee**: Audited and hardened **128 runtime scripts** across every MotorBrawl subsystem (Online/Protocol, Core Engines & Stores, Player/Physics/Inputs/AI, Modes/Arenas/Campaign/Procedural Map, Modifiers/Obstacles, Audio/Settings/UI/Camera, Visuals/Cosmetics/World) while preserving 100% of existing gameplay features, tuning, visuals, audio, and localization (`F-001`..`F-144`).
- **Online Multiplayer & Protocol Hardening (`OnlineProtocol.cs`, `OnlineMultiplayerManager.cs`, `OnlineMatchSync.cs`, `OnlineMenuUI.cs`, `LanDiscoveryService.cs`, `OnlineCarColorUtility.cs`, `SillyChatTtsSynthesizer.cs`)**:
  - Replaced unsafe raw `BinaryReader` deserializers with strict fail-closed `TryDeserialize` / `TryReadSafeString` bounds checks, NaN/Infinity/zero-quaternion sanitization (`SanitizeFinite`/`SanitizeVector3`/`SanitizeQuaternion`), and safe `UTF8` string byte caps (`MaxPacketBytes`, `MaxChatMessageChars`) so malformed or truncated UDP datagrams never crash or poison transforms.
  - Fixed `OnlineMultiplayerManager` UDP socket/thread shutdown races, duplicate client slot takeover, sparse online slot support (`PlayersManager.IsSlotActiveForCurrentSession`), `OnlineMatchSync` Unity `Object` null-coalescing bugs, and `SillyChatTtsSynthesizer` fullwidth Unicode digit index crash.
  - Hardened `LanDiscoveryService` socket lifecycle/disposal and per-packet exception containment.
- **Core Engines, Stores & Input/Physics/AI Stability (`Assets/Scripts/Core/*.cs`, `InputSystem.cs`, `PlayerVehicleScript.cs`, `VehicleTriggerAndCollisionEvents.cs`, `IA.cs`, `PlayerInputs.cs`, `ChangeColor.cs`, `ParticleController.cs`, `MacOSGameControllerBridge.cs`, `Parsec/*.cs`)**:
  - Hardened `GameModeConfig`, `CrownRushEngine`, `HotPotatoEngine`, `GravityChaosEngine`, `RaceCircuitEngine`, `StartBoostEngine`, `SmartAiPlanner`, `LocalizationManager`, `CosmeticHats`, and `CompetitiveRankStore` against NaN/Infinity inputs, atomic JSON saves, and sparse online slots.
  - Fixed `InputSystem` duplicated event unsubscription & controller leaks, `PlayerVehicleScript` & `VehicleTriggerAndCollisionEvents` null/kinematic/division-by-zero & double-elimination guards, `IA` sparse-slot & NaN steering guards, `ChangeColor` material leak/bounds fixes, and `MacOSGameControllerBridge` cleanup.
- **Modes, Arenas, Campaign & Procedural Map (`DerbyArenaManager.cs`, `RaceCircuitManager.cs`, `CrownRushManager.cs`, `HotPotatoManager.cs`, `CampaignRuntimeManager.cs`, `GenerateNewTile.cs`, `ObstacleData.cs`, `ObstacleSelectionScript.cs`, `LoadSceneManager.cs`)**:
  - Fixed sparse-slot handling, static/scene cleanup on unload, deterministic obstacle seeding, and Unity Editor fake-null `GetComponent<Rigidbody>()` guards in `ObstacleData.SpawnObstacle()`.
- **Modifiers & Obstacles (`FloorDecalScript.cs`, `BarrelCollision.cs`, `BarrelExplosion.cs`, `BarrelScript.cs`, `VoidObstacleScript.cs`, `BoostModifierScript.cs`, `ShockwaveModifier.cs`, `GravityChaosModifier.cs`, `SpatulaIgnition.cs`, `HotPotatoBombModifier.cs`, `plungerInstance.cs`, `PaintGunScript.cs`, `RandomModifierGet.cs`, `ShitterBirdScript.cs`, `BirdShitScript.cs`, `Decals.cs`, `CustomMask.cs`)**:
  - Eliminated 50 Hz reliable `PaintCoatCar` network storms via per-car decal throttling, fixed inactive explosion `SphereCollider` `ArgumentNullException` in `BarrelCollision`, eliminated material leaks in `VoidObstacleScript`/`CustomMask` with cached `renderQueue = 3002` clones & `OnDestroy` restoration, guaranteed drag/dash/lock restoration on `OnDisable`/`OnDestroy` in `BoostModifierScript`, `ShockwaveModifier`, and `plungerInstance` (`SphereCastNonAlloc`), and converted hot-path `.tag ==` checks to zero-alloc `CompareTag`.
- **Settings, Audio, UI & Camera (`AudioManager.cs`, `SetVolume.cs`, `RoundManager.cs`, `InGameMenu.cs`, `SettingsOptionResolution.cs`, `SettingsOptionScreenMode.cs`, `SettingsOptionSlider.cs`, `PlayersHUD.cs`, `TutorialWindow.cs`, `CameraNavFollowScript.cs`, `ClearObstaclesCameraRaycast.cs`, `UseGradientMaterials.cs`)**:
  - Fixed Master Volume persistence (`AudioManager` now prioritizes `"MainVolume"` written by scene `SetVolume` sliders with `"GlobalVolume"` fallback and NaN guards), persisted resolution & fullscreen mode cleanly with unscaled-time coroutines and deduplicated closest-match resolution fallback, fixed `SettingsOptionSlider` runaway spin (`Time.unscaledDeltaTime`), fixed `RoundManager` double-KO (`_carsAlive == 0`) softlock, protected `Time.timeScale` in Online Pause & `TutorialWindow.OnDestroy`, fixed infinite `StopCarCoroutine` loop in `CameraNavFollowScript`, and eliminated `ClearObstaclesCameraRaycast` per-frame `SphereCastAll` GC churn (`SphereCastNonAlloc`).
- **Visuals, Cosmetics & World Zero-Leak Architecture (`VisualPolishManager.cs`, `CarToonStylizer.cs`, `SceneUIBeautifier.cs`, `OverheadPlayerTagHUD.cs`, `LocalizationUIBridge.cs`, `RetroCrtOverlay.cs`, `PsxUglyAssetStyler.cs`, `ProceduralTileBeautifier.cs`, `CartoonUITheme.cs`, `HatPickerLobbyUI.cs`, `CosmeticProgressionTracker.cs`, `World/*.cs`)**:
  - Fixed `VolumeComponent` ScriptableObject leaks in `VisualPolishManager.OnDestroy()`, upgraded static material caches to `int`-keyed dead-entry pruning + `HideFlags.DontUnloadUnusedAsset`, wired `PsxDetailVisibilitySync` to `VisualPolishManager.OnEnhancedVisualsChanged` (fixing F8 toggle re-enable with zero `LateUpdate` overhead), cached shared primitive meshes in `ProceduralTileBeautifier.CreateWorldPart()` (eliminating 60–170 PhysX collider churns per tile), and moved repeated `FindObjectsOfType`/UI scans out of per-frame loops across `SceneUIBeautifier`, `OverheadPlayerTagHUD`, `LocalizationUIBridge`, and `HatPickerLobbyUI`.
- **New Regression Tests**:
  - `Assets/Tests/EditMode/BackendHardeningEditModeTests.cs` (7 unit tests covering malformed/truncated packets, NaN/Infinity/zero-quaternion sanitization, lobby bounds, Race sparse slots, and Core engine NaN rejection).
  - `Assets/Tests/PlayMode/BackendHardeningPlayModeTests.cs` (5 runtime tests covering `BoostModifierScript`/`ShockwaveModifier` disable restoration, `BarrelCollision` inactive explosion child, `VisualPolishManager` `VolumeComponent` cleanup + F8 `PsxDetailVisibilitySync` re-enable, `AudioManager` `"MainVolume"` persistence + NaN clamping, and `SillyChatTtsSynthesizer` Unicode digit safety).
- **Verification Results**: `63/63` EditMode passed (`0` failures), `76/76` PlayMode passed (`0` failures, `0` unexpected runtime exceptions; `MemoryBudgetPlayModeTests`: `233 -> 233` materials, `delta=0`, `548.8 -> 548.8 MB`), and macOS Universal build (`2026-12-16/MotorBrawl.app`) succeeded with `0` errors.

---

## Polish, UX & Balance Sweep F-147..F-157 (`features/gemini-2026-12-04`)
- **F-147 — Clean Main Menu Title Logo (`Assets/Resources/Sprites/UIImages/Game_Title2.png`)**:
  - Regenerated the `2555×512` sunset-chrome `MOTOR BRAWL` title sprite cleanly on the exact 5× pixel grid, removing both background car drawings and horizontal glitch streaks while keeping the golden-to-coral Bayer gradient, hot-pink 3D bevel, and dark CRT-navy outline.
- **F-148 — Darkened Unoccupied Lobby Player Slots (`SceneUIBeautifier.cs`, `HatPickerLobbyUI.cs`)**:
  - Raised inactive Lobby bay `BlackScreen` darkness (`alpha = 0.68f`) and smoothly dimmed unoccupied slot color pickers, hat bars, and `PRESS START` buttons (`alpha ~0.34–0.36`) until a player joins (or occupies an online slot), making occupied vs empty slots unmistakable.
- **F-149 — Reduced Pixelation & Dither Saturation (`RetroCrtOverlay.cs`, `MotorBrawl_RetroPixelatePass.shader`, `MotorBrawl_RetroCrtOverlay.shader`)**:
  - Raised virtual retro resolution (`RoadModePixelHeight: 240 -> 360`, `WideArenaPixelHeight: 460 -> 540`), increased quantization steps (`18 -> 28` / `26 -> 36`), cut Bayer dither intensity in half (`0.84 -> 0.42` / `0.45 -> 0.24`), and softened CRT scanlines/phosphor grain.
- **F-150 — Lobby Mode Selector Gamepad Navigation (`MainMenuModeSelectorUI.cs`, `ChangeColor.cs`, `HatPickerLobbyUI.cs`, `DoneButtonScript.cs`, `BackButtonScript.cs`)**:
  - Added full gamepad support for the Lobby top-center Mode bar: press **Select/Back** (or **Tab**) to toggle focus into the Mode ribbon (`MODE [SELECT]` -> `[B] DONE` with glowing `SunGold` border), Left/Right switches `MODE` / `MAP` / `AI` (`/ GOAL`), A/Up/Down cycles values, LB/RB quick-cycles Mode, and B/Select exits cleanly without triggering lobby bay actions or returning to Main Menu.
- **F-151 — Overhauled Campaign Win/Lose Popup & Seamless Loop (`CampaignRuntimeManager.cs`, `CampaignResultCelebration.cs`, `CampaignMenuUI.cs`)**:
  - Added `CampaignTransitionCurtain` (`DontDestroyOnLoad` retro stage-intro splash) to eliminate the raw Lobby flash during Campaign launches, retries, and Next Level transitions.
  - Upgraded Victory & Defeat popups with match performance stats (`TIME | KOs | LIVES` / `ATTEMPT #N | TIME | KOs`), `NEXT UP` stage preview, `REPLAY` button on Victory, snappier animation timing, full gamepad/keyboard focus cycling (`D-Pad/Arrows` + `A/Enter` + `Y/E` quick-equip + `B/Esc` to Map), and full gamepad grid navigation on the Campaign Map.
- **F-152 — Softer Road Puddle Slip & Shorter Arena Puddle Duration (`PuddleObstacleScript.cs`, `PlayerVehicleScript.cs`)**:
  - Added `PlayerVehicleScript.ApplyPuddleSlip` + `TrimPuddleSlipOnExit`: Road Mode puddles now induce a gentle, recoverable drift (`spinRate 2.35`, `sideKick 1.45`, `gripRate 2.45`, `oilAccel 0.66`, `maxYaw 3.4`) instead of violent spinouts, and Arena Mode (Derby/Toilet) puddle slip duration is cut by >50% (`0.65s` enter / `0.45s` stay / `<= 0.28s` exit tail).
- **F-153 — Redesigned PSX '98 Controls Tutorial Screen (`Tutorial.png`, `Tutorial_ca.png`, `SceneUIBeautifier.cs`)**:
  - Rebuilt both `1920×1080` EN & CA pre-match control screens with **Left = Gamepad**, **Right = Keyboard** in MotorBrawl's PSX '98 retro arcade style (`Jersey10` typography, chamfered borders, keycaps, face buttons, and item icons), removing the redundant overlapping bottom prompt pill.
- **F-154 — Increased Road Mode Random Item Box Spawns (`ObstacleSelectionScript.cs`, `ObstacleData.cs`)**:
  - Boosted deterministic Road tile `ModifierObstacle` frequency (`82%` bonus spawn rate when not already rolled) and cluster count (`2–3` boxes per group) on the shared deterministic RNG stream so Online Host & Clients stay 100% synced.
- **F-155 — Non-Interactive Background `'98 EDITION` Stamp Moved Off Title (`SceneUIBeautifier.cs`)**:
  - Repositioned `MB_CursedSticker` (`>> 100% REAL '98 EDITION <<`) behind the title in the background layer at bottom-left (`(24, 16)`, `raycastTarget = false`, no `Button`, flat translucent watermark) with zero title overlap.
- **F-156 — Simplified Pure-Colored Mode Select Cards + Separate `?` Info Modal (`MainMenuModeSelectorUI.cs`, `en.json`, `ca.json`)**:
  - Replaced the beige italic description sheet on Select Game Mode cards with pure bold colored arcade button cards showing only badge, title, and mini-tagline (keeping functional Rank/Target/Circuit toggles on Crown Rush & Race), and moved full localized rule bullets into a separate `?` info button (`ModeInfoButton`, also `Y`/`I`) opening `ModeInfoModal`.
- **F-157 — Sharpened Overly Blurry Title & Small Retro Typography (`CartoonUITheme.cs`, `SceneUIBeautifier.cs`)**:
  - Upgraded `MB_Jersey10_TMP` to a `96pt` `2048×2048` atlas (`12px` SDF padding), switched blurry modal/mode headlines off shredded `RubikGlitch` onto `MB_Jersey10_HD_TMP` (while keeping crisp Main Menu buttons untouched), removed synthetic `Bold | Italic` stroke smearing on `Jersey10`, and added clean tracking on small labels.
- **Verification Results**: Visually verified all 8 live Metal GPU renders (`~/Code/MotorBrawl-feedback/f147-f157-screenshots/01..08`), `63/63` EditMode passed (`0` failures, strict EN/CA localization parity), `77/77` PlayMode passed (added `F147_To_F157_PolishControlsCampaignPuddleAndBoxes_AllVerified`; `0` failures, `MemoryBudgetPlayModeTests`: `240 -> 240` materials, `delta=0`, `541.5 -> 541.5 MB`), and macOS Universal build (`2026-12-16/MotorBrawl.app`) succeeded with `0` errors.

---

## Fix F-158 (`features/gemini-2026-12-04`): Restore Spatula Swing-Plane Orientation & Enemy Launch
- **Root Cause & Fix (`Assets/scripts/Player/Modifiers/Spatula.cs`)**:
  - `F-146`'s `SanitizeZeroPitchRoll` preserved `q.w` instead of projecting onto `(0, y, z, 0)`, which curved the Spatula sideways in mid-air and misaligned its tip away from rivals ahead of the car.
  - Replaced it with `ProjectSpatulaPlane(q, fallback)` projecting safely onto the normalized `(0, y, z, 0)` plane with fallback protection, restored the `new Quaternion(0f, 0f, 0f, 90f)` ignition lerp target, and ensured `ActivateSpatula` resets `localPosition`, `spatulaIgnited`, and `spatulaActive` cleanly on every activation.
- **Verification Results**: `63/63` EditMode passed (`0` failures), `78/78` PlayMode passed (added `F158_Spatula_ExtendsStraightNotCurved_AndThrowsNearbyEnemy` in `BackendHardeningPlayModeTests.cs`; `0` failures, `MemoryBudgetPlayModeTests`: `240 -> 240` materials, `delta=0`, `582.0 -> 582.0 MB`), and macOS Universal build (`2026-12-16/MotorBrawl.app`) succeeded with `0` errors.

---

## Fixes F-159, F-160 & F-161 (`features/gemini-2026-12-04`): Rear-Facing Oil Spawn, Tremor-Free Race Circuits & Single-Press Mode Selector
- **F-159 — Rear-Facing Oil Spawn Across All Modes (`RandomModifierGet.cs`, `OilGunScript.cs`, `OilBulletScript.cs`, `FloorDecalScript.cs`)**:
  - Removed the `useCameraRelative` direction override from `ModifierTypes.OIL` so Oil always calls `oilGun.Activate()` and spawns/sprays strictly behind the spawning car (`-ownerCar.transform.forward`) across Road, Derby Arena, Toilet Arena, and Race Mode (with Host broadcasting the exact normalized rear vector for Online Client mirroring).
  - Fixed Unity `??` fake-null owner lookups in `OilGunScript.cs` and `FloorDecalScript.cs` and added a brief `0.45s` shooter-only spawn grace window on freshly splashed oil slicks so firing behind the bumper never self-triggers while driving back onto the slick afterward still slips everyone.
- **F-160 — Tremor-Free Race Circuits & Zero-Flicker Figure-8 Intersection (`MotorBrawl_WorldToonCel.shader`, `MotorBrawl_CarToonOutline.shader`, `MotorBrawl_StylizedGrass.shader`, `MotorBrawl_StylizedTrack.shader`, `MotorBrawl_RetroPixelatePass.shader`, `RetroCrtOverlay.cs`, `ConstructionCircuitBuilder.cs`, `RaceCircuitManager.cs`, `CameraFollow.cs`)**:
  - Added global `_MB_DisablePsxJitter` shader flag driven automatically in Race Mode (`RetroCrtOverlay` + `RaceCircuitManager` lifecycle, cleanly reset to `0` on exit) to disable coarse `164×123` PS1 clip-space vertex snapping (including `CarToonOutline` outline pass), sub-pixel world/object hash static, and redundant pre-pixelate double-Bayer dithering across both Coastal Circuit and Construction Yard.
  - Upgraded `MotorBrawl_RetroPixelatePass.shader` to a 4-tap box-filtered sample per virtual cell at `540p+` and softened Race dither (`0.10`), preventing thin curbs, lane lines, and cranes from strobing on wide cameras.
  - Split Construction Yard's Figure-8 deck into a continuous flat `y = 0` physics `MeshCollider` mesh and a carved visual ribbon mesh that omits coplanar overlapping top/bottom/side triangles inside the 4-way crossover square and recesses boundary aprons cleanly beneath the `18.4×18.4m` `ConstructionCrossoverPad` + solid concrete underside block (zero Z-fighting).
  - Raised visual railroad tracks (`y = 0.085f`), Start/Finish strips, starting grid boxes, and curbs (`0.14m`), calmed the industrial chasm grid (`28×28 -> 8×8` broad concrete slabs with `Trilinear` + `anisoLevel = 8`), zeroed `_PsxCrushScale` on circuit structures/bay, moved `CameraFollow` tracking to `LateUpdate()` with exponential smoothing, and ignored falling cars (`y < -2.2f`) in Race camera bounds.
- **F-161 — Mode Selector Single-Press Input Deduplication (`MainMenuModeSelectorUI.cs`)**:
  - Replaced dual `directLeft/Right` + staggered odd/even `GlobalMenuInputs.*Pressed` polling in the Mode Select modal with a single unified held-state rising-edge detector across keyboard, all gamepads, and `GlobalMenuInputs`, plus a `0.14s` directional debounce and `Navigation.Mode.None` on all modal and Lobby Mode Bar buttons so one tap advances strictly once.
- **Verification Results**: Visually inspected 5 live Metal GPU renders (`~/Code/MotorBrawl-feedback/f160-race-screenshots/`), `63/63` EditMode passed (`0` failures), `81/81` PlayMode passed (added `F159`, `F160`, and `F161` regression tests in `BackendHardeningPlayModeTests.cs`; `0` failures, `MemoryBudgetPlayModeTests`: `235 -> 235` materials, `delta=0`, `535.1 -> 535.1 MB`), and macOS Universal build (`2026-12-16/MotorBrawl.app`) succeeded with `0` errors.

---

## Fix F-162 (`features/gemini-2026-12-04`): Match Race Mode Pixelation Effect Identically to Derby Arena
- **Crisp Derby-Matched Pixelation (`MotorBrawl_RetroPixelatePass.shader`, `RetroCrtOverlay.cs`)**:
  - Removed the 4-tap linear blur filter in `MotorBrawl_RetroPixelatePass.shader`, restoring crisp `sampler_point_clamp` 540p virtual pixel cells across both Derby and Race Mode.
  - Aligned Race Mode's `RetroCrtOverlay.ApplyModePixelationProfile` settings identically to Derby Arena (`_PixelHeight = 540`, `_ColorSteps = 36`, `_DitherStrength = 0.24`), while keeping `_MB_DisablePsxJitter = 1f` and the carved Figure-8 crossover active so Race circuits stay crisp, subtly pixelated, tremor-free, and flicker-free.
- **Verification Results**: Visually verified crisp renders (`~/Code/MotorBrawl-feedback/f162-race-screenshots/`), `63/63` EditMode passed (`0` failures), `81/81` PlayMode passed (added F-162 Derby-parity assertions to `BackendHardeningPlayModeTests.cs`; `0` failures, `MemoryBudgetPlayModeTests` `delta=0`), and macOS Universal build (`2026-12-16/MotorBrawl.app`) succeeded with `0` errors.

---

## Fix F-163 (`features/gemini-2026-12-04`): Increase Race Mode Crisp Pixelation to Noticeable 360p Retro Level
- **Crisp Integer-Scaled 360p Race Pixelation (`RetroCrtOverlay.cs`)**:
  - Added `RaceModePixelHeight = 360f` (`3×3` exact integer-scaled pixel blocks on 1080p, `2×2` on 720p, `4×4` on 1440p) with `28` color quantization steps and `0.34` Bayer dither strength in `RetroCrtOverlay.ApplyModePixelationProfile`, making Race Mode's retro pixelation clearly noticeable like Derby Arena while keeping `_MB_DisablePsxJitter = 1f` and the carved Figure-8 crossover active so both circuits remain tremor- and flicker-free.
- **Verification Results**: Visually verified crisp 360p live Metal GPU renders (`~/Code/MotorBrawl-feedback/f163-race-screenshots/`), `63/63` EditMode passed (`0` failures), `81/81` PlayMode passed (`VisualPolishPlayModeTests` & `BackendHardeningPlayModeTests` updated for F-163; `0` failures, `MemoryBudgetPlayModeTests` `delta=0`), and macOS Universal build (`2026-12-16/MotorBrawl.app`) succeeded with `0` errors.

---

## Feature F-164 (`features/gemini-2026-12-04`): Cursed Low-Poly 3D Parody Intro + MotorBrawl '98 Edition Gameplay Trailers (CA & EN)
- **Original Low-Poly 3D Parody Intro + Fresh 2026-12-16 Gameplay + Aggressive-Car Stinger (`Assets/Tests/PlayMode/MemeTrailerCapturePlayModeTests.cs`, `Trailers/MotorBrawl_Meme_Trailer_CA.mp4`, `Trailers/MotorBrawl_Meme_Trailer_EN.mp4`)**:
  - Built an original in-engine Unity 3D cursed low-poly kitchen parody rendered with MotorBrawl's PSX '98 shaders (`CarToonOutline` / `WorldToonCel` / `360p` `RetroPixelatePass` / CRT scanlines), featuring 3 legally distinct low-poly geometric parody characters, deadpan robotic TTS voices (`Montse` formant/pitch-shifted + bitcrushed for CA; `Kathy`/`Fred`/`Junior` for EN), distorted cheesy retro MIDI jingle, eerie VHS hum, cartoon Golden Spatula launch, descending spinning `MOTOR BRAWL '98` jewel case, and TV-static smash cut into fresh 1080p60 gameplay.
  - Captured fresh 2026-12-16 1080p60 Metal GPU gameplay set to `Psx98_InGame_OST_1.wav` showcasing Main Menu `'98 Edition`, Road Mode item chaos (Spatula, Paint, rear Oil, Bomb Jump, Black Hole), Derby Arena Smash KOs & Box Frenzy, Toilet Arena flushing vortex, crisp 360p zero-flicker Race Mode (Construction Yard Figure-8 & Coastal Circuit), 3D Hats Garage, clean Hero Outro CTA card, and a post-credits crowned aggressive MotorBrawl car crashing through the kitchen wall.
  - Encoded both single-pass 1080p60 H.264 High Profile + 48 kHz 256 kbps stereo AAC trailers (`Trailers/MotorBrawl_Meme_Trailer_CA.mp4` `36.69 MB`, `Trailers/MotorBrawl_Meme_Trailer_EN.mp4` `36.74 MB`, `47.65s` each) and visually verified decoded frames from both final MP4s.
- **Verification Results**: `63/63` EditMode passed (`0` failures), `82/82` PlayMode passed (capture test skips automatically when `MOTORBRAWL_MEME_TRAILER_DIR` is unset; `MemoryBudgetPlayModeTests` `delta=0`), and macOS Universal build (`2026-12-16/MotorBrawl.app`) succeeded with `0` errors.

---

## Fixes F-165 & F-166 (`features/gemini-2026-12-04`): Serialized Race Standings UI Smoothing & Rotating Menu '98 Sticker Clearance
- **F-165 — Stabilized, Serialized Race Mode Standings UI (`RaceCircuitEngine.cs`, `RaceCircuitManager.cs`)**:
  - Upgraded `RaceCircuitEngine.ProjectPosition` with sub-segment continuous projection (`RefineSampleOnAdjacentSegments`) to eliminate discrete 3m sample-boundary jumps, and added `ComputeContinuousRaceProgress` so progress stays seamless across checkpoint triggers and Start/Finish wrap-around.
  - Added pure deterministic `RaceCircuitEngine.RaceStandingsHudSmoother` wired into `RaceCircuitManager.UpdateRaceHud` (offline & online): every committed rank swap runs its complete smooth cubic ease-in-out glide (`0.58s`) + calm post-swap settle hold (`0.42s`) before another position change can start, while pairwise hysteresis (`0.022` laps, exceeding Online's `1/63` quantization step) + close-overtake dwell (`0.45s`) prevent neck-and-neck cars from flickering positions back and forth (lap counts and KO metadata still update live without shifting ranks mid-slide).
- **F-166 — Rotating `'98 EDITION` Menu Sticker Without Screen-Edge Clipping (`SceneUIBeautifier.cs`)**:
  - Restored `CursedUiWobble` rotation (`BaseAngleZ = -5.5°`, `WobbleDegrees = 2.6°`, `WobbleSpeed = 3.2`, `PulseAmount = 0.035`) on the non-interactive bottom-left `MB_CursedSticker` (`>> 100% REAL '98 EDITION <<`) with centered `(0.5, 0.5)` pivot and generous `(230, 82)` bottom-left inset so all 4 rotated & pulsed corners maintain `>= 30px` clearance from screen edges and zero overlap with Menu buttons or Title across aspect ratios.
- **Test Hardening (`BackendHardeningPlayModeTests.cs`)**:
  - Updated `F158_Spatula_ExtendsStraightNotCurved_AndThrowsNearbyEnemy` to track peak upward launch velocity across frames so slow headless physics frames cannot flake on post-launch gravity decay.
- **Verification Results**: `64/64` EditMode passed (added `F165` smoother & continuous projection tests; `0` failures), `83/83` PlayMode passed (added `F165` live HUD serialization/anti-flicker test and `F166` wobble + screen-bounds clearance assertions; `MemoryBudgetPlayModeTests`: `234 -> 234` materials, `delta=0`, `555.2 -> 555.2 MB`), and macOS Universal build (`2026-12-17/MotorBrawl.app`) succeeded with `0` errors.

---

## Fix F-167 (`features/gemini-2026-12-04`): Regenerated Trailers With Frame-Synced Authentic MotorBrawl SFX & Clean Outro (CA & EN)
- **Frame-Accurate In-Game SFX Telemetry & Authentic PSX Sound Mix (`AudioManager.cs`, `MemeTrailerCapturePlayModeTests.cs`, `Trailers/MotorBrawl_Meme_Trailer_CA.mp4`, `Trailers/MotorBrawl_Meme_Trailer_EN.mp4`)**:
  - Added optional zero-overhead `AudioManager.OnSfxPlayed` event hook (`null` in normal gameplay) and updated `MemeTrailerCapturePlayModeTests.cs` to export all 22 `PsxRetroAudioSynthesizer` SFX WAV clips (`sfx_bank/`) plus record every live gameplay SFX event (`sfx_events.json`) stamped to its exact captured 60 fps video frame across Road Mode, Derby Arena, Toilet Arena, Race Mode Figure-8 & Coastal, and 3D Hats Garage.
  - Replaced mismatched legacy bomb-whistle SFX and removed the incoherent ending `FireworksEffect.wav` ("petards") from the Hero Outro completely, replacing it with authentic `Psx98_CountdownGo_SFX` + `Psx98_Ignition2_SFX` arcade slam, real `waterEffectSound` scoped strictly to Toilet Arena, synced kitchen & aggressive-car stinger PSX SFX (`UmbrellaWhoosh`, `Explosion`, `JumpSpring`, `PlayerKO`, `Ignition`, `CarHit`, `Boost`, `FallWhistle`), and clean silence cut on the ending black frames.
  - Re-captured fresh 1080p60 footage showcasing F-165 & F-166 updates and mastered 48 kHz stereo AAC + H.264 High Profile MP4s (`MotorBrawl_Meme_Trailer_CA.mp4`: `36.99 MB`, `MotorBrawl_Meme_Trailer_EN.mp4`: `36.79 MB`, `48.00s` each).
- **Verification Results**: `64/64` EditMode passed (`0` failures), `83/83` PlayMode passed (`MemoryBudgetPlayModeTests`: `233 -> 233` materials, `delta=0`, `557.6 -> 557.6 MB`), macOS Universal build (`2026-12-17/MotorBrawl.app`) succeeded with `0` errors, and visually/loudness-verified both regenerated MP4s.

---

## Fix F-168 (`features/gemini-2026-12-04`): Pixel-Exact Overhead Player Tag Alignment in Captured Trailers (CA & EN)
- **Root Cause & Fix (`OverheadPlayerTagHUD.cs`, `MemeTrailerCapturePlayModeTests.cs`)**:
  - Exposed `OverheadPlayerTagHUD.RefreshPositionsForCamera(Camera targetCam)` using the exact same projection math as `LateUpdate()`.
  - Updated `MemeTrailerCapturePlayModeTests.CaptureCameraFrame` to bind the `1920x1080` `16:9` capture `RenderTexture` and call `cam.ResetAspect()` FIRST, switch `ScreenSpaceOverlay` canvases to `ScreenSpaceCamera` + `Canvas.ForceUpdateCanvases()`, and then invoke `OverheadPlayerTagHUD.RefreshPositionsForCamera(cam)` and `HotPotatoBombVisual.UpdateScreenSpaceBadgePosition()` right before `cam.Render()` — eliminating the `4:3` batchmode GameView vs `16:9` RenderTexture radial projection offset so every `P1..P4` overhead arrow sits dead-center over its car identically to live 1080p gameplay.
  - Re-captured and re-encoded both trailers with real runtime SFX pitches preserved (`Trailers/MotorBrawl_Meme_Trailer_CA.mp4` `36.81 MB`, `Trailers/MotorBrawl_Meme_Trailer_EN.mp4` `36.69 MB`, `1080p60`, `48.00s`).
- **Verification Results**: Visually verified aligned overhead tags across Derby Arena, Toilet Arena, Figure-8 Race, and Coastal Race in both CA & EN captures, `64/64` EditMode passed (`0` failures), `83/83` PlayMode passed (`MemoryBudgetPlayModeTests`: `234 -> 234` materials, `delta=0`, `530.3 -> 530.3 MB`), and macOS Universal build (`2026-12-17/MotorBrawl.app`) succeeded with `0` errors.

---

## Feature F-170 (`features/gemini-2026-12-04`): Vertical 9:16 Reel Trailer Adaptation & Localized Steam Wishlist CTA (CA & EN)
- **Native `1080×1920` (9:16, 60fps) Reel Capture Pipeline & Localized Steam Wishlist Outro (`MemeTrailerCapturePlayModeTests.cs`, `Trailers/MotorBrawl_Meme_Reel_CA.mp4`, `Trailers/MotorBrawl_Meme_Reel_EN.mp4`, `Trailers/MotorBrawl_Meme_Trailer_CA.mp4`, `Trailers/MotorBrawl_Meme_Trailer_EN.mp4`)**:
  - Added `MOTORBRAWL_TRAILER_FORMAT=reel` support inside `MemeTrailerCapturePlayModeTests.cs` capturing native vertical `1080×1920` 60fps frames with vertical FOV overrides (`CaptureCameraFrame`), expanded kitchen stage ceiling/walls, reframed kitchen/stinger shots (including unobstructed Kid close-up beside the crowned red car), Instagram/TikTok/Shorts safe-zone subtitles & top-center section banners, uncluttered vertical arena HUD (`RaceTopBar` shifted cleanly into top safe zone with instant frame-accurate `LocalizationUIBridge` sync), and a smooth horizontal camera pan across all 4 cars in the 3D Hats Garage.
  - Updated the Hero Outro CTA card (Steam-blue arcade pill with gold outline) across both 9:16 Reels and 16:9 trailers to promote Steam Wishlisting in each version's language: `"AFEGEIX-LO A LA LLISTA DE DESITJOS DE STEAM!"` (CA) and `"WISHLIST NOW! ON STEAM"` (EN).
  - Mastered all four `48.00s` `60fps` H.264 High Profile + 48 kHz stereo AAC MP4s with live frame-synced `PsxRetroAudioSynthesizer` SFX and zero fireworks: `MotorBrawl_Meme_Reel_CA.mp4` (`34.42 MB`, `1080×1920`), `MotorBrawl_Meme_Reel_EN.mp4` (`34.36 MB`, `1080×1920`), `MotorBrawl_Meme_Trailer_CA.mp4` (`37.04 MB`, `1920×1080`), and `MotorBrawl_Meme_Trailer_EN.mp4` (`36.93 MB`, `1920×1080`).
- **Verification Results**: Visually verified captured CA & EN frames across all scenes in both 9:16 and 16:9, verified all 4 final MP4s with `ffprobe`, `64/64` EditMode passed (`0` failures), `83/83` PlayMode passed (`MemoryBudgetPlayModeTests`: `235 -> 235` materials, `delta=0`, `542.2 -> 542.2 MB`), and macOS Universal build (`2026-12-17/MotorBrawl.app`) succeeded with `0` errors.

---

## Feature F-171 (`features/gemini-2026-12-04`): Max-Dopamine Brainrot Parody Upgrade, Rock-Solid Reel Car Showcase & Banner/Dialogue Polish (CA & EN)
- **Reel 9:16 Car Showcase Background Fix (`MemeTrailerCapturePlayModeTests.cs`)**:
  - Replaced the parallax-mismatched legacy 16:9 `Cars BackGrounds` / `Background Bg` / `BG` color-stripe backdrop and horizontal camera pan during Beat 2F with a static full-bleed PSX '98 arcade showroom backdrop (`URP Unlit` — zero vertex jitter, zero top/bottom cutoff gaps, measured backdrop stability `max diff = 0.707 / 255`), fixed camera, and symmetrical **2×2 vertical 4-car showcase** displaying all four cars and hats simultaneously with arcade pop-flashes on color/hat swaps.
- **High-Dopamine Brainrot Meme Upgrade & Copy Updates (`MemeTrailerCapturePlayModeTests.cs`, `Trailers/*.mp4`)**:
  - Upgraded Part 1 (`0.00s–15.00s`) and Part 3 (`41.50s–48.00s`) with triple Vine-Boom zoom punches, glowing yellow laser eyes, tilted neon pop-up stickers (`SOPAR DELICIÓS??`, `ADÉU MARE!!`, `MARE: K.O.!!`, `MOTOR BRAWL!!`, `SOM-HI!!`, `AGRESSIU!!`, `PARE: K.O.!!` + English equivalents), center MLG hitmarker K.O. flashes, deep-fried red/gold flashes, rainbow rave jewel-case descent, 5-frame impact freeze-frame on the aggressive-car smash, and synthesized Vine Boom, hitmarker, and hype brass audio stings alongside live frame-synced PSX SFX.
  - Updated Catalan dialogue (`"Som-hi!"` in subtitles + TTS) and section banners across both CA & EN (Reels + 16:9): `"ARENA DERBY - DESTRUCCIÓ TOTAL"` / `"DERBY ARENA - TOTAL DESTRUCTION"`, `"MODE CARRERES"` / `"RACE MODE"`, and `"BARRETS · CAMPANYA · 4P ONLINE"` / `"HATS · CAMPAIGN · 4P ONLINE"` (keeping exact localized Steam Wishlist CTAs intact).
  - Regenerated all four `48.00s` `60fps` MP4s: `MotorBrawl_Meme_Reel_CA.mp4` (`38.43 MB`), `MotorBrawl_Meme_Reel_EN.mp4` (`38.37 MB`), `MotorBrawl_Meme_Trailer_CA.mp4` (`39.34 MB`), and `MotorBrawl_Meme_Trailer_EN.mp4` (`39.43 MB`).
- **Verification Results**: Visually verified all upgraded CA & EN frames across 9:16 & 16:9, verified all four MP4s with `ffprobe`, `64/64` EditMode passed (`0` failures), `83/83` PlayMode passed (`MemoryBudgetPlayModeTests`: `233 -> 233` materials, `delta=0`, `536.9 -> 536.9 MB`), and macOS Universal build (`2026-12-17/MotorBrawl.app`) succeeded with `0` errors.

---

## Feature F-172 (`features/gemini-2026-12-04`): 5-Second Full-Throttle Brainrot Hook Straight Into Live Gameplay at 5.00s (CA & EN)
- **Blistering 5.00s Intro Pacing -> Instant 200 km/h Gameplay (`MemeTrailerCapturePlayModeTests.cs`, `Trailers/*.mp4`)**:
  - Compressed Part 1 from `15.00s` down to an exact `5.00s` (`300` frames) high-retention speedrun: `0.00–1.40s` turbo Mom slide & sad dinner cube gag (`"SOPAR DELICIÓS??"` / `"DELICIOUS DINNER??"`), `1.40–2.25s` blistering `0.10s`-cadence triple Vine-Boom zoom + hitmarker Golden Spatula Mom K.O., `2.25–4.20s` deep-fried Dad command + descending rave `'98` PSX Jewel Case (`"MOTOR BRAWL!!"`), and `4.20–5.00s` hyper-zoom bug-eyed Swirl-Kid (`"Som-hi!"` / `"Here we go!"`) -> 9-frame CRT static smash cut.
  - Removed the `2.5s` static Main Menu pause so live 200 km/h Road Mode gameplay kicks in **dead-on at `5.00s`** (`frame 300`) followed by Derby (`9.00s`), Toilet (`13.00s`), Race Figure-8 & Coastal (`17.00s–23.00s`), static 2×2 Hats showcase (`23.00s–26.00s`), localized Steam Wishlist Hero Outro (`26.00s–29.00s`), and the aggressive-car post-credits stinger (`29.00s–35.50s`).
  - Re-timed all TTS lines & synthesized Vine Boom / hitmarker / hype brass / live PSX SFX cues to the exact `35.50s` timeline and regenerated all four MP4s (`MotorBrawl_Meme_Reel_CA.mp4` `27.76 MB`, `MotorBrawl_Meme_Reel_EN.mp4` `27.59 MB`, `MotorBrawl_Meme_Trailer_CA.mp4` `28.51 MB`, `MotorBrawl_Meme_Trailer_EN.mp4` `28.54 MB`, all `35.50s @ 60fps`).
- **Verification Results**: Visually verified key frames including exact `5.00s` gameplay entry, verified all 4 MP4s with `ffprobe`, `64/64` EditMode passed (`0` failures), `83/83` PlayMode passed (`MemoryBudgetPlayModeTests`: `234 -> 234` materials, `delta=0`, `517.1 -> 517.1 MB`), and macOS Universal build (`2026-12-17/MotorBrawl.app`) succeeded with `0` errors.

---

## Feature F-173 (`feature/tournamentMode`): Mario Kart-Style Grand Prix Tournament Mode, Post-Round Points List & 3D Golden Cup Podium
- **Pure Core Engine & Multi-Mode Cup Config (`TournamentEngine.cs`, `GameModeConfig.cs`, `CampaignEngine.cs`, `OnlineProtocol.cs`)**:
  - Added deterministic `TournamentEngine` & `TournamentSession` implementing Mario Kart-style descending placement scoring awarded to every active player each round (`1st: +10 pts`, `2nd: +6 pts`, `3rd: +3 pts`, `4th: +1 pt`) with multi-tier tie-breaking (Total Points -> Round Wins -> Most Recent Win Round -> Human before CPU -> Slot Index).
  - Supports **all game modes and maps** across 6 configurable Cup presets (`All Modes Grand Prix` mixing Road, Derby, Toilet, Crown Rush & Race circuits; `Road Cup`; `Derby Cup`; `Race Cup`; `Crown Cup`; and `Random Mix`) and `3 / 4 / 5` rounds (`4` default).
  - Added persisted `GameModeConfig.IsTournamentModeEnabled`, `TournamentRoundCount`, and `CurrentTournamentCup` (mutually exclusive with Random/explicit single-mode selection and Campaign) plus backwards-compatible `OnlineLobbyState` fields and `OnlineTournamentSyncPacket` binary serialization.
- **Runtime Orchestration, Post-Round Points List & 3D Cup Podium Ceremony (`TournamentBootstrap.cs`, `TournamentRuntimeManager.cs`, `TournamentPodiumCeremony.cs`)**:
  - Tracks real 1st–4th finishing placements across every mode (Deathmatch elimination order + remaining lives, Crown Rush final scores, and Race Mode lap/spline standings) and automatically resets eliminated vehicles, lives, paint colors, and 3D hats across consecutive rounds while suppressing repeated tutorial popups on Round 2+.
  - Intercepts `RoundManager.OnRoundFinished` to display an animated **Between-Round Mario Kart Points List** (`1ST..4TH`, car color swatches, round placement, `+10/+6/+3/+1` pop badges, live score count-up, next event preview, and `NEXT ROUND >` / `EXIT TOURNAMENT` with full mouse, keyboard, gamepad, and Online Host sync).
  - After the final round, launches an isolated **3D Grand Prix Cup Podium Ceremony** (`TournamentPodiumCeremony`) with dedicated URP camera, sunset backdrop, checkered Grand Prix arch, fluttering pennants, confetti, real player car meshes with paint colors & 3D hats, a sculpted spinning **3D Golden Grand Prix Cup** hovering above 1st Place (`1ST` Gold center step, `2ND` Silver left step, `3RD` Bronze right step), **4th Place standing explicitly off the podium on the ground floor** with sulking tilt & defeat smoke puffs, full Final Points Strip, and zero leaked GPU resources (`OnDestroy` destroys every owned Material, Mesh, Texture2D, and GameObject).
- **UI, Online Multiplayer & Localization (`MainMenuModeSelectorUI.cs`, `DoneButtonManager.cs`, `OnlineMultiplayerManager.cs`, `OnlineMenuUI.cs`, `InGameMenu.cs`, `FinishRoundMenu.cs`, `en.json`, `ca.json`)**:
  - Added `ModeCard_Tournament` as the 5th Mode Select carousel card (`5 / 5`) with Cup preset & Rounds selectors, Lobby Header Ribbon Tournament row, Online Room Tournament sync (`MsgTournamentState` + `MsgTournamentNextRound`), and 100% EN/CA localization parity.
- **Verification Results**: Visually verified live Metal GPU renders of the Main Menu Tournament card (EN & CA), Between-Round Mario Kart Points List, and Final 3D Golden Cup Podium Ceremony (EN & CA — 1st + Golden Cup, 2nd, 3rd on podium, 4th off podium); `67/67` EditMode passed (added `TournamentEditModeTests`, `0` failures), `85/85` PlayMode passed (added `TournamentPlayModeTests`, `MemoryBudgetPlayModeTests`: `234 -> 234` materials, `delta=0`, `546.7 -> 546.7 MB`), and macOS Universal build (`2026-12-20/MotorBrawl.app`) succeeded with `0` errors.

---

## Fixes F-174, F-175, F-176 & F-177 (`feature/tournamentMode`): Distinct CPU Colors, 4-Stage Animated Standings, Factory-Wheel Animated Podium Ceremony & Multi-Round Spawn Grid Lock
- **F-174 — Distinct Vibrant CPU Colors & Unobstructed HUD (`ChangeColor.cs`, `DoneButtonManager.cs`, `TournamentBootstrap.cs`, `TournamentRuntimeManager.cs`)**:
  - Added idempotent `ChangeColor.EnsureColorAssignedNow()` invoked synchronously by `DoneButtonManager` right after enabling AI slots so bots no longer start on default `Cars_Blue` before `ChangeColor.Start()` runs.
  - Upgraded `TournamentBootstrap.CaptureRosterAndStartTournament` to a two-pass color assignment (Pass 1 captures exact human player colors; Pass 2 guarantees every CPU bot receives a strictly distinct vibrant unused paint from `OnlineLobbyState.VibrantColorPreferenceOrder` and applies it immediately).
  - Synced `PlayersHUD.ApplyPlayerColor` to every active Tournament car color in `TournamentRuntimeManager.RefreshSlotVisualsFromLiveCars()` and moved `TournamentRoundPill` cleanly to top-left (`(18, -16)`), 100% clear of the bottom-center `HOLD GAS!` start-boost gauge and right-side HUD cards.
- **F-175 — 4-Stage Choreographed Mario Kart Scoreboard (`TournamentEngine.cs`, `TournamentRuntimeManager.cs`, `en.json`, `ca.json`)**:
  - Extended `TournamentStandingEntry` with `PreviousRank`, `PreviousPoints`, and `RankChange`, snapshotting pre-round standings before awarding points in `RecordRoundPlacements` and reconstructing pre-round order in `FromNetworkPacket` for Online Clients.
  - Built a full 4-stage unscaled-time animation in `TournamentRuntimeManager`: Stage 1 (`PREVIOUS STANDINGS` with prior ranks/scores/bars) -> Stage 2 (staggered 4th-to-1st `+1/+3/+6/+10` pop badges & rising chimes) -> Stage 3 (integer-by-integer ticking count-up with rising SFX & expanding car-colored score bars) -> Stage 4 (physical cubic ease-in-out vertical row swaps with arc lift, 3D coin-flipping rank medals, emerald `+N ▲` / coral `-N ▼` badges, leader shimmer, victory sting, and sliding Next Round / Final Podium preview).
  - Final round plays the complete 4-stage animated `FINAL STANDINGS` with a golden `3D CUP PODIUM >` button before entering the 3D Podium; added 6 matching EN/CA localization keys.
- **F-176 — Pristine Factory-Wheel Podium Cars, Smooth Fade Transition & 4-Act MotorBrawl '98 Animated Podium Ceremony (`TournamentRuntimeManager.cs`, `TournamentPodiumCeremony.cs`)**:
  - Added `SmoothTransitionToPodiumCoroutine` (`0.42s` fade-to-black curtain) into `TournamentPodiumCeremony` (`0.45s` fade-in) eliminating abrupt scene snaps after the final standings.
  - Replaced live runtime car cloning (which inherited crashed/offset `WheelCollider` poses) with pristine factory `Resources.Load<GameObject>("Prefabs/Player/Vehicle Set 1")` visuals (`TryBuildPristinePrefabCarVisual`) so every wheel sits flush inside its wheel arch and spins during drive-in, with all 4 cars oriented front-grilles toward the camera and name badges cleanly above 3D hats.
  - Choreographed a 4-act ceremony in pure MotorBrawl '98 style: Act 1 (1st–3rd drive out from under the Checkered Grand Prix Arch onto hydraulically rising podium pillars with chimes), Act 2 (4th place drives in late from the right, skids/bonks to a halt OFF the podium on ground level with drooping hood smoke & `4TH` floor plaque slam), Act 3 (crane zoom onto 1st + descending spinning 3D Golden Cup + fanfare + 3D sky fireworks + confetti + Champion Ribbon), and Act 4 (hero pull-back + Final Points Strip + Action Bar; Enter/Space/A skips intro cleanly).
- **F-177 — Multi-Round Spawn Grid Lock & Clean AI/Death-State Reset (`IA.cs`, `PlayerVehicleScript.cs`, `VehicleTriggerAndCollisionEvents.cs`, `InitPlayerManager.cs`, `DerbyArenaManager.cs`, `RaceCircuitManager.cs`, `TournamentBootstrap.cs`)**:
  - Added `IA.ResetForNewRound()` and guarded `IA.FixedUpdate()` so CPU bots never run `IAMovement()` or stuck-reverse recovery outside arena scenes or before `GO`.
  - Added `VehicleTriggerAndCollisionEvents.ResetForNewRound()` clearing stale `exitCamera`, `inmunity`, `ghostTextureEnabled`, `applyingForce`, decals, and layer 9 across consecutive rounds, and suppressed spurious countdown `exitCamera`/flip triggers while keeping genuine cliff fall-respawn tests intact.
  - Reset Lobby `0.8` parent scale to `Vector3.one`, cleared `RigidbodyConstraints.FreezeAll` & wheel torques across all spawn placers (`InitPlayerManager`, `DerbyArenaManager`, `RaceCircuitManager`, `TournamentBootstrap`), and added `PlayerVehicleScript.SetCountdownGridAnchor` locking horizontal lane position and upright heading during `3-2-1` countdown until `GO`.
- **Verification Results**: Visually verified live Metal GPU renders (`f174_road_distinct_colors.png`, `f175_stage1_before.png`, `f175_stage4_midswap.png`, `f175_stage4_after.png`, `f176_podium_act2_fourth.png`, `f176_podium_act3_cup.png`, `tournament_podium_en.png`, `tournament_podium_ca.png`, `f177_road_grid_countdown.png`); `68/68` EditMode passed (`0` failures), `87/87` PlayMode passed (`MemoryBudgetPlayModeTests`: `236 -> 236` materials, `delta=0`, `588.8 -> 588.8 MB`), and macOS Universal build (`2026-12-20/MotorBrawl.app`) succeeded with `0` errors.

---

## Fixes F-178, F-179, F-180 & F-181 (`feature/tournamentMode`): Dedicated PSX '98 Grand Prix Cup Finale OST, Derby AI Orbit Deadlock Breaker, Arena Dash Impact Protection & Immediate Full-Blade Spatula Throw
- **F-178 — Dedicated PSX '98 Grand Prix Cup Finale / Podium Ceremony OST (`Psx98_Podium_OST.wav`, `PsxRetroAudioSynthesizer.cs`, `AudioManager.cs`, `TournamentRuntimeManager.cs`, `TournamentPodiumCeremony.cs`)**:
  - Composed and ear-verified `"Golden Cup Parade '98"` (`Assets/Resources/Audio/OST/Psx98/Psx98_Podium_OST.wav`: `32000 Hz` stereo, `32.00s` exact 16-bar @ `120 BPM` tail-wrapped seamless loop, `RMS = -11.7 dBFS` matching the existing `Psx98` OST suite) in bright celebratory F-Major street-funk with sunlit 90s Rhodes chords, bouncy Moog funk bass, swung boom-bap groove + handclaps, warm velvet PS1 brass section & Korg M1 piano stabs, Golden Cup chime sparkles, vinyl turnaround scratches, and stereo SPU reverb + dotted-8th ping-pong delay.
  - Wired `"PodiumMusic_OST"` through `PsxRetroAudioSynthesizer.TryGetRetroTrack` and `AudioManager.Play_OST` (cleanly stopping/restarting from `time = 0f`), faded out gameplay OST during `TournamentRuntimeManager.SmoothTransitionToPodiumCoroutine`, disabled lingering `BGSong` on podium entry, and routed podium ceremony SFX through `AudioManager.ConfigureExternalSfxSource` with harmonizing chime accents.
- **F-179 — Derby Arena AI Circular-Pursuit Deadlock Breaker (`DerbyArenaEngine.cs`, `IA.cs`)**:
  - Replaced pure tail-chasing in Derby/Toilet Arena with predictive velocity-lead interception (`DerbyArenaEngine.ComputeDerbyInterceptPoint`) so bots cut across the interior chord of turning rivals instead of orbiting their tails.
  - Added `DerbyArenaEngine.DerbyOrbitDeadlockTracker` (detecting sustained high-speed same-direction circling with per-slot staggered trigger thresholds to shatter symmetry) and `ComputeDerbyOrbitBreakGoal` cycling cleanly across interior chord slashes, 360° arena-wide item-box hunts (`UpdateCachedPickupTarget` upgraded to 360° radius in Derby), and tight brake-pivot counter-turns, resetting immediately on car collisions.
- **F-180 — Arena Dash Impact Protection (`BoostModifierScript.cs`, `VehicleTriggerAndCollisionEvents.cs`, `PlayerVehicleScript.cs`)**:
  - Added `BoostModifierScript.CancelDashOnImpact` (restoring drag, clearing `player.dash` & stun, zeroing upward bounce/spin, and braking residual horizontal velocity to `<= 3.5 m/s`) and atomic Derby/Toilet Arena Dash collision handling in `VehicleTriggerAndCollisionEvents.OnCollisionEnter` so ONLY the struck rival launches violently (`26..38 m/s` + upward arc + `0.68s` stun) while the dashing attacker stays firmly planted with immediate steering control (and head-on double-dash clashes separate safely without double-suicide launches); guarded pre-throttle `PlayerVehicleScript.FixedUpdate` velocity clear behind `!dash`.
- **F-181 — Immediate Full-Blade Spatula Throw Across All Modes (`Spatula.cs`, `SpatulaIgnition.cs`)**:
  - Removed the legacy `2.6s` dead window (`spatulaTimer <= 2.4f`) so Spatula arms immediately after its `0.08s` pop-in across Road, Derby, Toilet, and Race modes, with a `0.65s` re-arm cooldown and a true upward pancake-flip visual animation inside the exact `(0, y, z, 0)` vertical swing plane.
  - Upgraded `SpatulaIgnition` (`IsRivalInSpatulaZone`) to check planar distance along the full blade segment and front-bumper scoop cone (not just the far tip point), and gave Road Mode Spatula an unmistakable upward (`22 m/s`) + outward (`16.5 m/s`) tumble launch with `0.65s` knockback stun + SFX so ground grip/`SpeedRegulation` can never cancel the throw.
- **Verification Results**: Ear-verified `Psx98_Podium_OST.wav` end-to-end; `69/69` EditMode passed (added `F179` intercept & orbit-breaker tests, `0` failures), `89/89` PlayMode passed (added `F178` Podium OST switch check, `F180` Derby Dash impact test, and `F181` Road + Derby immediate Spatula throw test; `MemoryBudgetPlayModeTests`: `234 -> 234` materials, `delta=0`, `518.1 -> 518.1 MB`), and macOS Universal build (`2026-12-20/MotorBrawl.app`) succeeded with `0` errors.

---

## Fix F-182 (`feature/tournamentMode`): Road Mode Spatula Backward Flip Direction
- **Road Mode Backward Throw (`SpatulaIgnition.cs`, `DerbyArenaPlayModeTests.cs`)**:
  - Updated Road Mode Spatula (`!isDerby`) in `SpatulaIgnition.ThrowPlayer()` to flip hit rivals cleanly **up (`22.0 m/s`) and backward (`16.5 m/s` along `-roadForward` / `-caster.forward`)** over the caster toward the scrolling camera's rear elimination zone while preserving the crisp pancake-flip arc, tumble spin, `0.65s` stun, immediate activation, and leaving Derby/Toilet/Race outward launch untouched.
- **Verification Results**: `69/69` EditMode passed (`0` failures), `89/89` PlayMode passed (updated `F181`/`F182` PlayMode assertions verifying Road backward `-Z` velocity & Derby outward `+Z` velocity; `MemoryBudgetPlayModeTests`: `234 -> 234` materials, `delta=0`, `572.5 -> 572.5 MB`), and macOS Universal build (`2026-12-21/MotorBrawl.app`) succeeded with `0` errors.

---

## Fixes F-183 & F-184 (`feature/tournamentMode`): Restored Road Spatula Outward Flip & Supercharged Arena Dash Rival Knockback
- **F-183 — Road Mode Spatula Balance Restore (`SpatulaIgnition.cs`, `DerbyArenaPlayModeTests.cs`)**:
  - Restored Road Mode Spatula's balanced outward (`flingDir * 16.5f`) + upward (`22.0 m/s`) pancake-flip launch from F-181 (reverting F-182's backward throw into the rear camera kill line) while keeping the immediate trigger, full-blade hit zone, tumble spin, and `0.65s` stun intact.
- **F-184 — Supercharged Arena Dash Rival Launch With Impact-Only Attacker Braking (`VehicleTriggerAndCollisionEvents.cs`, `BoostModifierScript.cs`, `DerbyArenaPlayModeTests.cs`)**:
  - Boosted Derby/Toilet Arena Dash impact knockback on the struck rival to `46..54 m/s` outward + `15.5 m/s` upward arc + `1.05s` flight stun + tumble spin + amplified sparks & camera shake, while keeping the attacker planted ONLY upon colliding with another car (`CancelDashOnImpact(2.2f)`, zero self-launch/stun) with no edge auto-brake so missing a Dash off the arena edge still drops naturally.
- **Verification Results**: `69/69` EditMode passed (`0` failures), `89/89` PlayMode passed (`F183` outward Road Spatula + `F184` `> 38 m/s` Arena Dash rival launch & `< 6 m/s` attacker stop; `MemoryBudgetPlayModeTests`: `234 -> 234` materials, `delta=0`, `539.7 -> 539.7 MB`), and macOS Universal build (`2026-12-21/MotorBrawl.app`) succeeded with `0` errors.

---

## Fix F-185 (`feature/tournamentMode`): Anti-Kamikaze Plunger Whip-Deflect & Safe Anchor Guard in Derby/Toilet Arena
- **Arena Plunger Anti-Kamikaze Protection (`plungerInstance.cs`, `PlayerVehicleScript.cs`, `VehicleTriggerAndCollisionEvents.cs`, `DerbyArenaPlayModeTests.cs`)**:
  - Tagged hooked rivals with `MarkPlungerHookedBy(playerNum)` so a rival yanked toward the shooter at `~20 m/s` in Derby/Toilet Arena triggers a clean whip-deflect launch (`28 m/s` outward + `9.0 m/s` upward pop + `0.65s` stun + sparks/shake/SFX) right on arrival (`<= 3.8m`) and keeps a multi-collider protection window on `OnCollisionEnter`, preventing the hooked rival from Smash-launching the Plunger shooter off the arena (`<= 3.0 m/s` shooter clamp, zero self-launch/stun).
  - Retracted non-car Plunger shots cleanly when they hit the outer cliff rim (`>= 0.78 * radius`) or Toilet Bowl rim so missed shots never kamikaze-reel the shooter into the void or toilet drain.
- **Verification Results**: `69/69` EditMode passed (`0` failures), `90/90` PlayMode passed (added `F185_DerbyPlunger_YanksAndWhipsRival_WithoutKamikazeLaunchingShooter`; `MemoryBudgetPlayModeTests`: `232 -> 232` materials, `delta=0`, `559.0 -> 559.0 MB`), and macOS Universal build (`2026-12-21/MotorBrawl.app`) succeeded with `0` errors.

---

## Feature F-186 (`feature/tournamentMode`): Falling Platforms Arena ("Plataformes que Cauen")
- **Pure Core Engine (`FallingPlatformsEngine.cs`)**:
  - Added deterministic 3×3 grid geometry (`9` color-coded numbered bumper-car platforms `#1..#9`, `TileSize = 18.8m`, `TileStride = 19.6m`), 5-phase cycle state machine (`Idle -> Warning -> Dropping -> DroppedHold -> Rising`) with escalating safe-tile counts (`3 -> 2 -> 1`, zero consecutive repeats), safe spawn/respawn/box point sampling strictly over solid/safe platforms, overhead framing camera rig, and platform-aware AI navigation (`ComputeFallingPlatformsAiGoal`) that sprints bots onto safe platforms during warnings and brawls inside surviving islands.
- **Procedural 3D Arena & Synthesized Audio (`FallingPlatformsArenaBuilder.cs`, `DerbyArenaManager.cs`)**:
  - Built 9 independently animated numbered tiles (`#1..#9`) with glowing perimeter LED rails, tall emerald corner safe-beams + spinning overhead golden diamonds on surviving platforms, flashing crimson hazard X-overlays + mechanical shake on doomed tiles, deep drop beneath the turquoise bay (`DropDepthY = -42m`) with zero Z-fighting, floating corner winch-towers + carnival bunting, and synthesized Warning Beep / Drop Rumble / Rise Chime SFX (100% registered in `_ownedAssets`, `0` leaks).
  - Wired dynamic HUD countdown banner (`SAFE: #2 #5 #8 (3s)` / `SEGURES: #2 #5 #8 (3s)`), safe-platform item-box spawning & mid-air dropped-box cleanup, and disabled conflicting circular Sweeper/Bombardment events and circular outer-rim drag on the square 3×3 deck.
- **Full Mode, AI, Online, Tournament & UI Integration**:
  - `GameModeConfig.cs`: added `ArenaMapType.FallingPlatforms = 3`, `IsFallingPlatformsArena`, `ToggleMapType` 4-map cycle (`Road -> DerbyArena -> ToiletArena -> FallingPlatforms`), and 10-combo `RandomMatchCombos`.
  - `OnlineProtocol.cs` / `OnlineMultiplayerManager.cs` / `OnlineMenuUI.cs`: widened lobby `MapType` serialization to `0..3`, added `OnlineWorldObjectAction.FallingPlatformsState = 7` for Host-authoritative cycle/safe-mask replication (including late-syncing clients), and added `"MAP: FALLING PLATFORMS"` to Online Lobby.
  - `MainMenuModeSelectorUI.cs`, `TournamentEngine.cs`, `InitPlayerManager.cs`, `IA.cs`, `plungerInstance.cs`, `CrownRushManager.cs`, `VehicleTriggerAndCollisionEvents.cs`, `LocalizationManager.cs`, `en.json`, `ca.json`: fitted the 5-pill top bar cleanly inside the 1220px Mode Select window, added Falling Platforms rounds to `DerbyCup` / `CrownCup` / `AllModesGrandPrix` / `RandomMixCup`, prevented kamikaze Plunger grappling into missing tiles, kept loose Crown Rush crowns on safe platforms, and verified 100% EN/CA parity.
- **Verification Results**: Visually verified all 5 live Metal GPU captures (`f186_menu_en.png`, `f186_menu_ca.png`, `f186_arena_idle.png`, `f186_arena_warning.png`, `f186_arena_dropped.png`); `70/70` EditMode passed (`0` failures), `91/91` PlayMode passed (`MemoryBudgetPlayModeTests`: `236 -> 236` materials, `delta=0`, `537.2 -> 537.2 MB`), and macOS Universal build succeeded with `0` errors (`443 MB`).

---

## Feature F-187 — Milestone 1 (`feature/tournamentMode`): FERRALLA / SCRAP Playable Co-op PvE Core (2–4 Players)
- **Architecture Plan (`docs/F187-FERRALLA-PLAN.md`)**: Authored by Opus 5.6 (`hand/f187-ferralla-plan-12280021`), merged with `--no-ff` (`a468ab29`).
- **Pure Core Engine (`Assets/Scripts/Core/Scrap*.cs`)**:
  - `ScrapDefinitions.cs`, `ScrapWaveTable.cs`, `ScrapCombatMath.cs`, `ScrapEnemyBrain.cs`, `ScrapAllyPlanner.cs`, `ScrapMatchEngine.cs`: deterministic 5-wave M1 playable co-op run (`Elimination`, `Defense`, `Survival`), 5 active M1 archetypes (`Rookie`, `Sprinter`, `Hunter`, `Kamikaze`, `Tank`) scaled across 2–4 players and 5 difficulties, persistent central Reactor (`2000 HP`), shared Scrap wallet payouts, downed/2s teammate rescue & 15s auto-respawn, wave-retry snapshots, and hit-first safe Derby-adapted ram combat.
- **Visuals, Silhouettes, Reactor, Pools & HUD (`Assets/Scripts/Scrap/`)**:
  - Merged Astra 6.3 (`hand/f187-m1-visuals-12280042`, `--no-ff`): `ScrapEnemyMeshFactory.cs` (all 15 distinct procedural silhouettes sharing 1 palette texture + 2 materials, `0` leaks), `ScrapReactor.cs` (pulsing central plasma core + rotating gear turbine + damage states), `ScrapFxPool.cs` (pre-warmed pooled sparks/explosions/gate warnings), `ScrapPickupPool.cs` (pooled magnetic golden scrap gears), `ScrapHud.cs` (non-overlapping top Wave/Reactor dashboard + bottom 2–4P team strip + world-space rescue ring), and `ScrapResultUI.cs` (Victory/Defeat/Retry modal).
  - AGY runtime orchestrators & hooks: `ScrapBootstrap.cs`, `ScrapGameManager.cs`, `ScrapEnemyUnit.cs`, `ScrapEnemyPool.cs`, `ScrapPlayerBinding.cs` (Drift -> Turbo + downed control/kinematic lock), and `ScrapItemBridge.cs` wiring all 9 existing MotorBrawl items (`Shockwave`, `Spatula`, `Bomb Jump`, `Black Hole`, `Plunger`, `Oil`, `Paint`, `Boost`, `Hot Potato Bomb`) against enemies with zero friendly fire + AI teammate planning in `IA.cs`.
  - Menu & Localization: added 6th carousel card `SCRAP` / `FERRALLA` (`ScrapCardSlotIndex = 6`) in `MainMenuModeSelectorUI.cs`, `MatchMode.Scrap = 4` in `GameModeConfig.cs` (local-only until M4 via `ScrapOnlineEnabled = false`), Derby Reactor center exclusion in `DerbyArenaManager.cs`, and full `501/501` EN/CA JSON key parity.
- **Verification Results**: Visually verified live Metal GPU captures (`f187_m1_menu_en/ca.png`, `f187_m1_combat_en/ca.png`); `79/79` EditMode passed (`0` failures), `93/93` PlayMode passed (`MemoryBudgetPlayModeTests`: `232 -> 232` materials, `delta=0`, `550.3 -> 550.3 MB`), and macOS Universal build succeeded with `0` errors.

---

## Fix F-189 (`feature/tournamentMode`): Linux Case-Sensitivity Unification (`Assets/scripts` -> `Assets/Scripts`)
- **Root Cause**: The git index tracked 237 legacy files under `Projecte_III/Assets/scripts/` (plus `Assets/scripts.meta`) alongside 192+ newer files under `Projecte_III/Assets/Scripts/`. On case-sensitive Linux filesystems, Unity flagged *"same name, differs only in casing"* and ignored one of the folders.
- **Fix**: Unified all 237 `Projecte_III/Assets/scripts/...` entries and `Assets/scripts.meta` cleanly via `git mv -f` into `Projecte_III/Assets/Scripts/...` (`Assets/Scripts.meta`), preserving 100% of `.meta` GUIDs and reducing repository-wide file and directory case clashes to **0 / 0**.
- **Verification Results**: `79/79` EditMode passed (`0` failures); verified `0` case-insensitive file or directory collisions across all 6,800+ tracked paths.

---

## Feature F-187 — Milestone 2 (`feature/tournamentMode`): FERRALLA / SCRAP Upgrade Shop, 6 Co-op Combos, Rage/Frenzy & 4 Special Enemies (8 Waves)
- **Pure Core (`Assets/Scripts/Core/Scrap*.cs`)**:
  - `ScrapUpgradeLedger.cs`: all 10 upgrades (`Engine`, `Acceleration`, `Armor`, `Mass`, `Resistance`, `Stability`, `Turbo`, `Regeneration`, `Repair`, `Destruction`) with exact scaled prices (`base * {1, 1.5, 2.2, 3, 4}`), stored paid-price Shop-only single/full refunds, paid Reactor repair (`10 scrap -> +40 HP`, non-refundable), wave-start retry snapshots, 30-bit network level packing, and CPU auto-buy order.
  - `ScrapComboTracker.cs`: all 6 physical co-op combos (`Sandwich 3x`, `Pass / Alley-Oop 2x`, 2P-compatible `Pinball` 6m 80-damage AoE blast, `Save` +10 team scrap once per enemy, `Domino` chain scrap multiplier up to `2.5x`, `Revenge` -6s ally respawn timer) with strictly non-stacking max damage multiplier.
  - `ScrapRageMeter.cs`: shared team `0..100` Rage meter auto-activating 12-second `FRENZY` / `FRENESÍ` (permanent turbo, 2x impact force, zero player knockback, 1.5x scrap; no Rage fill during Frenzy; retry halves Rage).
  - `ScrapWaveTable.cs` / `ScrapMatchEngine.cs` / `ScrapEnemyBrain.cs`: expanded run to **8 waves** with exact deterministic `GetWavePreviewCounts` matching real spawns, 35s Shop phase + 5% free `WaveCleared` Reactor maintenance, Regeneration (+1%/s after 5s out of combat) & Repair revive acceleration, and full pure state machines for **Mechanic** (`12 HP/s` heal within 7m, 2s hit pause, 9m player keep-away), **Rammer** (`0.9s` telegraph -> `1.4s` 22 m/s charge -> `1.5s` `1.5x`-dmg stun), **Guardian** (`6m` non-stacking 50% DR aura, never self-protecting), and **Splitter** (2 sideways Minis on combat death, never on ring-out, pool-reserved).
- **Shop UI, Combo/Frenzy HUD & Runtime (`Assets/Scripts/Scrap/`)**:
  - Merged Astra 6.3 (`hand/f187-m2-shop-ui-12280142`, `--no-ff`): `ScrapShopUI.cs` (simultaneous 2–4P edge-triggered navigation + P1 mouse, live Next-Wave Preview, CPU auto-upgrade cards) and `ScrapComboFrenzyFX.cs` (animated Rage/Frenzy bar, pulsing screen-edge glow, 3-slot comic combo callout stack).
  - Wired `ScrapGameManager.cs`, `ScrapEnemyUnit.cs`, `ScrapEnemyPool.cs` (pooled zero-leak Rammer ground telegraph stripe & Guardian 6m aura ring), `ScrapPlayerBinding.cs` (live `IsCpu`, Shop control lock, upgraded Turbo cooldown & permanent Frenzy turbo), and `en.json` / `ca.json` (`525/525` strict key parity).
- **Verification Results**: Visually verified all 4 live Metal GPU captures (`f187_m2_shop_en/ca.png`, `f187_m2_combat_frenzy_en/ca.png`); `84/84` EditMode passed (`0` failures), `94/94` PlayMode passed (`MemoryBudgetPlayModeTests`: `232 -> 232` materials, `delta=0`, `547.1 -> 547.1 MB`), `0` Linux case clashes, and macOS Universal build (`2026-12-28/MotorBrawl.app`) succeeded with `0` errors (`443 MB`).

---

## Feature F-187 — Milestone 3 (`feature/tournamentMode`): FERRALLA / SCRAP Full 10-Wave Run, All 8 Objectives, Titan, 3-Phase Boss, Roguelite Mutator Votes & 5 Difficulties + Endless
- **Pure Core (`Assets/Scripts/Core/Scrap*.cs`)**:
  - `ScrapMutators.cs`: all 8 player-voted risk/reward mutators (`Heavyweight`, `War Economy`, `Last Chance`, `Vampirism`, `Duplication`, `No Brakes`, `Pro Mechanics`, `All or Nothing`) + 3 Nightmare adverse mutators (`Rusty Core`, `Hot Engines`, `Scrap Tax`), deterministic non-repeating 1-of-3 vote rolls with seeded tie-breaking, and isolated stat modifier resolution.
  - `ScrapObjectives.cs`: deterministic rules & path geometry for all 8 objectives (`Elimination`, `Defense`, `Survival`, `Interception` 3 spiral Convoys, `Escort` allied 2-lap `600 HP` truck, `Territory` 3 capture zones at `r=14m` with contested lock, `Hunt` 3-route Fugitive, `Boss`), Wave 5 `ScrapTitanBrain` (alternating `9m` `25dmg` stomp + `3`-Rookie summon every `7s`), and Wave 10 `ScrapBossState` ("THE SHREDDER / LA TRITURADORA" with Phase 1 front `-80%` armor, Phase 2 vacuum pull + stomp, Phase 3 `1.4x` triple-charge + bumper `4s` stun, and strict single-phase clamping so one huge hit never skips a phase).
  - `ScrapWaveTable.cs` / `ScrapMatchEngine.cs` / `ScrapAllyPlanner.cs`: full 10-wave run (`20–30 min` pacing) + deterministic seeded Endless generator (`wave 11+`, Boss every 10th wave), `Vote` phase every 2 waves (`12s`), Nightmare dual adverse mutator triggers, Endless infinite progression, and AI teammate objective planning across all 8 objectives.
- **Vote UI, Boss/Objective HUD & Runtime (`Assets/Scripts/Scrap/`)**:
  - Merged Astra 6.3 (`hand/f187-m3-vote-boss-ui-12280201`, `--no-ff`): `ScrapVoteUI.cs` (3 comic risk/reward cards, 4 simultaneous human cursors + P1 mouse, live voter badges) and `ScrapBossHud.cs` (lower-center Boss/Titan phase bar with 3-phase divider ticks + top-left Objective progress pill + 3-zone ownership dots + active mutator chips).
  - Built zero-leak `ScrapObjectiveActors.cs` (3 dynamically-tinted Territory capture rings + beacons, Escort orbital track ring, Hunt overhead Fugitive beacon) & `ScrapBossController.cs` (Titan/Boss stomp warning rings, Phase 1 front armor energy shield, Phase 2 swirling vacuum ring escaped by Turbo, Phase 3 bumper stun), wired `Duplication` 2x item charges in `RandomModifierGet.cs` and `No Brakes` 35% braking/reverse in `PlayerVehicleScript.cs`, and expanded `en.json` / `ca.json` (`580/580` strict key parity).
- **Verification Results**: Visually verified all 5 live Metal GPU captures (`f187_m3_vote_en/ca.png`, `f187_m3_territory_en.png`, `f187_m3_boss_en/ca.png`); `92/92` EditMode passed (`0` failures), `95/95` PlayMode passed (`MemoryBudgetPlayModeTests`: `234 -> 234` materials, `delta=0`, `538.5 -> 538.5 MB`), `0` Linux case clashes, and macOS Universal build (`2026-12-28/MotorBrawl.app`) succeeded with `0` errors (`443 MB`).

---

## Feature F-187 — Milestone 4 (`feature/tournamentMode`): FERRALLA / SCRAP Online Co-op (2–4 Players) & PSX '98 Frenzy OST
- **Pure Core Protocol (`ScrapOnlineProtocol.cs`, `OnlineProtocol.cs`)**:
  - Added 4 fixed/bounded SCRAP network packets matching the exact architecture contract: `ScrapStatePacket` (`80 B`, 10 Hz Unreliable + Reliable on phase/shop/vote changes), `ScrapEnemySnapshotPacket` (`10 + 13 * count`, max 32 enemies = `426 B` < `1200 B` MTU, generation-tagged for zero-slide pool reuse), `ScrapEventPacket` (`13 B`, ReliableSequenced), and `ScrapCommandPacket` (`6 B`, ReliableSequenced) with `ScrapCommandValidator` (sender-ClientId authority + per-slot monotonic sequence deduplication).
  - Widened `OnlineProtocol` mode clamp (`3 -> 4`) and appended `OnlineLobbyState.ScrapDifficulty` as an optional backward-compatible trailing byte while keeping `OnlineWorldSnapshot`, `OnlineCarState`, and `OnlineInputPacket` byte-for-byte identical.
- **Online Sync, Remote Turbo & Online Room (`ScrapNetSync.cs`, `OnlineMultiplayerManager.cs`, `OnlineMatchSync.cs`, `OnlineMenuUI.cs`, `PlayerInputs.cs`, `GameModeConfig.cs`)**:
  - Registered `MB_ScrapState`, `MB_ScrapEnemies`, `MB_ScrapEvent`, and `MB_ScrapCommand` across `OnlineMultiplayerManager` with late-loader arena-ready full state + open vote replay, `2..4` player minimum enforcement in `TransitionToOnlineArenaCoroutine`, and mid-match Client disconnect handover to CPU (`HandleDisconnectedSlotBecameCpu`: preserves wallet, auto-shops & readies so Shop never stalls).
  - Built `ScrapNetSync.cs`: Host-authoritative state/enemy/event broadcasting & sender-verified command execution; Client interpolation mirror with instant teleport on pool generation change, 2-missed-snapshot cleanup, and strict Host-confirmed Shop/Vote updates.
  - Added `PlayerInputs.ParsecPlayer.drift` (`OnlineMatchSync.HandleRemoteInput` -> `ScrapPlayerBinding.Tick`) so remote online players trigger Drift Turbo cleanly; enabled SCRAP mode + 5-difficulty cycling in `OnlineMenuUI` and flipped `GameModeConfig.ScrapOnlineEnabled = true`.
- **PSX '98 Frenzy OST (`Psx98_ScrapFrenzy_OST.wav`, `PsxRetroAudioSynthesizer.cs`, `ScrapGameManager.cs`)**:
  - Composed and ear-verified `Resources/Audio/OST/Psx98/Psx98_ScrapFrenzy_OST.wav` (32 kHz stereo, 13.913s click-free 8-bar loop @ 138 BPM E-minor overdrive big-beat funk), wired `TryGetRetroTrack` before fallback branches, and switched gameplay OST cleanly on Frenzy start/end across local, Host, and Client.
- **Verification Results**: Ear-verified `Psx98_ScrapFrenzy_OST.wav`; `96/96` EditMode passed (`0` failures), `96/96` PlayMode passed (`MemoryBudgetPlayModeTests`: `234 -> 234` materials, `delta=0`, `559.2 -> 559.2 MB`), `0` Linux case clashes, and macOS Universal build (`2026-12-28/MotorBrawl.app`) succeeded with `0` errors.

---

## Tuning F-192 (`feature/tournamentMode`): FERRALLA / SCRAP 1–4 Players (Solo Support) & Harder Challenge Rebalance
- **True 1–4 Player Support (Local & Online)**:
  - `GameModeConfig.cs`: removed the 2-player floor in `ComputeTotalActivePlayers` so `1 human + 0 AI` launches true 1-player solo cleanly.
  - `ScrapMatchEngine.cs`: relaxed `Begin` fallback clamp (`2 -> 1`) so solo 1-player matches run with `ActivePlayerCount == 1` (getting downed triggers `WaveLost` cleanly, centered 1P Shop & HUD work out of the box).
  - `ScrapDefinitions.cs`: expanded `GetTeamCountScale` (`1P: 0.85x, 2P: 1.00x, 3P: 1.25x, 4P: 1.50x`) and `GetTeamHpScale` (`1P: 0.90x, 2P: 1.00x, 3P: 1.15x, 4P: 1.30x`).
  - `OnlineMultiplayerManager.cs`: removed forced AI bot fill (`Mathf.Max(0, 2 - humans)`) in `TransitionToOnlineArenaCoroutine` so solo online SCRAP with `AI BOTS: 0` stays 1 player.
  - `MainMenuModeSelectorUI.cs` + `en.json` / `ca.json`: updated SCRAP mode card, modal badge, and mode info strings from `2-4` to `1-4` (`580/580` strict EN/CA key parity).
- **Harder Challenge Across All 5 Difficulties**:
  - `ScrapDefinitions.cs` / `ScrapMatchEngine.cs`: lowered `BaseReactorMaxHp` (`2000 -> 1500`), tightened `WaveClearedFreeReactorHealFraction` (`5% -> 3%`) and `RetryReactorMinFraction` (`35% -> 30%`), increased enemy speeds ~15–20% and contact/Reactor damage ~35–40% across all enemy classes (`KamikazePlayerDamage` `25 -> 32`, `Kamikaze` Reactor blast `120 -> 165`), ramped all 5 difficulty tiers (`Normal` now finite `3` retries + `1.25x HP / 1.35x dmg / 1.20x count / 15%` special swaps; `Hard` `2` retries + `1.45x / 1.55x / 1.30x / 30%`; `Expert` `1` retry + `1.70x / 1.80x / 1.40x / 45%`; `Nightmare` `0` retries + `2.00x / 2.15x / 1.50x / 60%`; `Endless` `0` retries + `1.30x / 1.35x / 1.25x / 35%`), and steepened per-wave escalation (`+10% HP/wave`, `+8% dmg/wave`).
  - `ScrapEnemyBrain.cs` / `ScrapObjectives.cs` / `ScrapCombatMath.cs` / `ScrapWaveTable.cs`: tightened Rammer telegraph (`0.90s -> 0.75s`) & charge (`22 -> 25 m/s`), boosted Mechanic heal (`12 -> 16 HP/s`), Titan stomp (`25 -> 36`, `7.0s -> 5.8s`), Boss Phase 2 stomp (`32 -> 42`) & Phase 3 Kamikaze cadence (`12s -> 9.5s`), tightened `PlayerContactDamageThreshold` (`0.45 -> 0.35`) so careless head-on trades punish players, tightened wave spawn pacing ~15%, and added early Sprinters/Hunters/Rammers starting Wave 1–3.
- **Verification Results**: `97/97` EditMode passed (`0` failures), `97/97` PlayMode passed (`MemoryBudgetPlayModeTests`: `234 -> 234` materials, `delta=0`, `544.0 -> 544.0 MB`, including new solo 1P PlayMode test), `580/580` EN/CA JSON parity, `0` Linux case clashes, and macOS Universal build (`2026-12-28/MotorBrawl.app`) succeeded with `0` errors.

---

## Fixes F-193 & F-194 (`feature/tournamentMode`): FERRALLA / SCRAP Enemy Combat Reliability, Rock-to-Roll Flipped Self-Righting & Zero-Nuisance Co-op AI
- **Enemy Attack / Ramming Reliability Fixes (F-193)**:
  - **Root Cause #1 (Permanent Layer-9 Ghost Lock)**: `VehicleTriggerAndCollisionEvents.GrantScrapReviveImmunity` set `stopGhost = false` + `SetLayerRecursively(transform, 9)`, which ignored Layer-3 `ScrapEnemyUnit` colliders permanently after any revive, auto-respawn, or wave retry when not exiting an overlapping player collider! Fixed by keeping SCRAP player cars solid on Layer 3 during post-revive / post-fall blink immunity (enforcing damage immunity directly in `ScrapGameManager.IsPlayerDamageImmune`), guarding `PlayerGhostTrigger` in SCRAP, and adding a per-tick Layer-3 fail-safe in `ScrapPlayerBinding`.
  - **Root Cause #2 (`OnCollisionStay` & Bumper-to-Bumper Grinding)**: added `OnCollisionStay` + `Decals.ResolvePlayer` to `ScrapEnemyUnit.cs`, added `ScrapCombatMath.ComputeEffectiveRamVelocity` active-throttle/Turbo/Frenzy velocity floor in `ScrapGameManager.HandlePlayerEnemyCollision`, stopped consuming `PairHitCooldownSec` on zero-impact brushes, added Hot Potato Bomb proximity pass (`2.8m`) onto nearby enemies, and upgraded Plunger yank stun (`0.45s -> 1.15s`) + whip-deflect damage in `ScrapItemBridge.cs` / `plungerInstance.cs`.
- **Physics Rock-to-Roll Flipped-Car Self-Righting (F-193 / F-194)**:
  - Because `DerbyArenaDeck` is tagged `"Road"` (not `"ground"`), overturned cars in SCRAP never triggered legacy flip recovery. Implemented `ScrapCombatMath.ComputeOverturnedRollAssist` + `ScrapPlayerBinding.FixedTickOverturnedRoll` so steering Left/Right or holding throttle/Drift while overturned/sideways physically rocks and rolls the car back onto its wheels (with landing roll-spin damping, automatic uprighting on in-place revives, and a 2.2s wedged / 3.0s untouched safety upright hop).
- **Zero-Nuisance Co-op AI Teammates & Default 0 AI Bots in SCRAP (F-194)**:
  - Added dedicated `GameModeConfig.ScrapAiPlayerCount` (default `0` / `AI BOTS: OFF (0)` when playing FERRALLA while keeping PvP `AiPlayerCount` default `3`), wired across `MainMenuModeSelectorUI`, `DoneButtonManager`, `OnlineMenuUI`, and `OnlineMultiplayerManager`.
  - When `1–3` AI teammates ARE enabled: disabled PhysX collider-vs-collider blocking between allied player cars (`ScrapGameManager.SetAlliedPlayerCollisionsIgnored`, cleanly restored on `OnDestroy`), lowered Reactor target clearance (`6.5m -> 3.1m`) so bots smash enemies attacking the Reactor at `4.6m`, added per-bot target de-duplication & human personal-space steering (`ScrapEnemyPool.FindBestTargetForAiBot` + `ScrapAllyPlanner`), wired loose Scrap pickup collection (`ScrapPickupPool.FindNearestPickup`), enabled AI Drift Turbo charges (`ScrapPlayerBinding.TryTriggerAiTurbo`), and fixed `IA.cs` probe tags + exact Shockwave/Black Hole enemy counts.
- **Verification Results**: `98/98` EditMode passed (`0` failures), `98/98` PlayMode passed (`MemoryBudgetPlayModeTests`: `234 -> 234` materials, `delta=0`, `544.4 -> 544.4 MB`, including new F-193/F-194 PlayMode test), `580/580` EN/CA JSON parity, `0` Linux case clashes, and macOS Universal build (`2026-12-28/MotorBrawl.app`) succeeded with `0` errors.

---

## Fixes F-195, F-196, F-197, F-198 & F-199 (`feature/tournamentMode`): FERRALLA Defeat Screen, Solo +1 Co-op AI, Lobby Polish, Downed Immobilization & Rescue Rings, Rare Hot Potato Drop, and Race/Derby Rock-to-Roll
- **F-195 (Immediate FERRALLA Defeat Screen & Solo Minimum 1 Co-op AI)**:
  - `ScrapMatchEngine.cs` / `ScrapGameManager.cs` / `ScrapResultUI.cs` / `ScrapNetSync.cs`: `TriggerWaveLost` now enters `ScrapPhase.Defeat` immediately whenever the Reactor breaks, all players go down, or an objective fails — opening the full `DEFEAT` / `DERROTA` screen (showing exact reason, stats, remaining `RETRY WAVE (N)` button if retries remain, `PLAY AGAIN`, and `BACK TO LOBBY`, plus WASD + Space navigation and locked cars behind the modal).
  - `GameModeConfig.cs` / `OnlineMultiplayerManager.cs` / `ScrapGameManager.cs` / `MainMenuModeSelectorUI.cs` / `en.json` / `ca.json`: solo play (`1 human`) in FERRALLA always includes at least 1 co-op AI teammate (`AI BOTS: AUTO (1 SOLO)` / `BOTS IA: AUTO (1 SOL)`), while `2–4` human players can play with `0` CPUs locally and online.
- **F-196 (Clean 3-Button Lobby Header Bar)**:
  - Removed the redundant `[B] DONE` / `MODE [SELECT]` toggle button from the left of the Lobby top bar in `MainMenuModeSelectorUI.cs` and symmetrically spaced `< MODE > | MAP | AI` across `780px` while keeping the `Select / B` gamepad shortcut intact.
- **F-197 (Instant Downed Immobilization & Unmistakable Revive Feedback)**:
  - `ScrapPlayerBinding.cs` / `IA.cs`: downed cars immediately zero `motorTorque`, lock `5000f` `brakeTorque`, cancel any active Boost dash, lock `Rigidbody.isKinematic = true` on deck, pin their anchor pose while downed, and skip `IA` movement so dead cars NEVER drive, drift, or roll.
  - `ScrapObjectiveActors.cs` / `ScrapHud.cs` / `ScrapGameManager.cs` / `ScrapNetSync.cs` / `en.json` / `ca.json`: added 4 pooled zero-leak 3D `3.6m` Rescue Rings + spinning SOS beacons on the arena floor (pulsing crimson/gold waiting -> bright emerald green reviving), distress sparks, a bold overhead `"DRIVE NEAR TO REVIVE!"` / `"APROPA'T PER REANIMAR!"` prompt pill, and a top HUD alert banner when a teammate goes down.
- **F-198 (Rare Hot Potato Bomb Spawn Rate in Derby & Road Mode)**:
  - `GameModeConfig.cs` / `PlayersHUD.cs`: reduced Hot Potato Bomb item box roll weight from `100` (~11.1%) down to `18` (~2.2% rare wildcard) in Derby Mode and Road Mode while keeping normal `100` weight in SCRAP co-op.
- **F-199 (Rock-to-Roll Flipped-Car Self-Righting Across Race Mode & Derby Arenas)**:
  - `PlayerVehicleScript.cs` / `VehicleTriggerAndCollisionEvents.cs`: added `TickOverturnedRockToRoll` across Race Mode (Coastal Circuit & Construction Yard) and all Derby arenas (Derby, Toilet, Falling Platforms) so steering/moving while overturned physically rocks and rolls the car upright onto its wheels with landing spin damping and an in-place safety fallback hop.
- **Verification Results**: `98/98` EditMode passed (`0` failures), `98/98` PlayMode passed (`MemoryBudgetPlayModeTests`: `234 -> 234` materials, `delta=0`, `542.6 -> 542.6 MB`), `585/585` EN/CA JSON parity, `0` Linux case clashes, and macOS Universal build (`2026-12-28/MotorBrawl.app`) succeeded with `0` errors.

---

## Fixes & Polish F-200, F-201, F-202, F-203 & F-204 (`feature/tournamentMode`): FERRALLA Wave-End 50% Revive + Shop Car Heal, Next-Wave Unfreeze Fix, Cohesive MotorBrawl Enemy Fleet, Balanced SFX Mix, and Clear Player Damage Feedback
- **F-200 (Wave-End 50% HP Revive & Purchasable Car Heal in Shop — Local & Online)**:
  - `ScrapMatchEngine.cs` / `ScrapUpgradeLedger.cs`: when surviving teammates finish a wave while an ally is downed, `CompleteCurrentWave()` immediately revives every downed teammate at **50% HP** (`WaveClearReviveHpFraction = 0.50f`) and preserves player HP out of the between-wave Shop into the next wave (only full-resetting on Wave 1 start or Retry). Added `TryHealPlayer(slot)` (`+50% MaxHP` for `15 Scrap` in Shop, auto-used by AI teammates when `< 85% HP`).
  - `ScrapShopUI.cs` / `ScrapGameManager.cs` / `ScrapOnlineProtocol.cs` / `ScrapNetSync.cs` / `en.json` / `ca.json`: added live color-coded `HP {0}/{1}` / `VIDA {0}/{1}` header pill and 4-button Shop action bar with `HEAL CAR (+50% / 15)` / `CURAR COTXE (+50% / 15)`, full keyboard/gamepad/mouse nav, and `ScrapCommandType.HealCar` online command sync.
- **F-201 (Fixed Dead-at-Wave-End Permanent Movement Lock in Next Wave)**:
  - Root cause: `PrepareWave` cleared `IsDowned = false` without firing `OnPlayerRevived` or releasing `ScrapPlayerBinding`'s `IsDownedLocked` / `Rigidbody.isKinematic` / `5000f` wheel brake lock!
  - Fix (`ScrapMatchEngine.cs`, `ScrapPlayerBinding.cs`, `ScrapGameManager.cs`): wave-end revival now fires `OnPlayerRevived(slot, WaveClearReviveHelperSlot)` immediately, `SetShopLocked(false)` releases residual brakes/kinematic lock on living cars, and `ScrapGameManager.Update()` + `CloseShopAndVoteAndUnlockCars()` continuously reconcile `!Engine.IsDowned && binding.IsDownedLocked`.
- **F-202 (Authentic MotorBrawl Art-Coherent SCRAP Enemy Vehicles)**:
  - Created `ScrapVehicleKit` (`Assets/Resources/Scrap/ScrapVehicleKit.asset` + `ScrapVehicleKitBuilder.cs`) linking MotorBrawl's real `Toon Vehicles Free` prefabs (`Sedan`, `Hatchback`, `Police`, `Ambulance` + `BaseS`/`BaseM` wheels) and `Cars_Black` material.
  - Rebuilt `ScrapEnemyMeshFactory.cs`, `ScrapEnemyPool.cs`, and `ScrapEnemyUnit.cs` so all 15 enemy kinds render with authentic MotorBrawl car bodies, spinning wheels, `CarToonStylizer` `CarToonOutline` Gradient paints (with dark obsidian/olive/industrial armor tints for `Boss`, `Titan`, `Tank`, `Convoy`), and welded `CarToonOutline`-matched scrapyard role attachments (GT wing, bull-bar fangs, roof TNT bomb, bulldozer plow, emerald repair cross & crane, spiked wedge ram, cyan shield dish, twin splitter pods, Titan smokestacks, and Shredder jaws), with zero runtime instantiations and zero material leaks.
- **F-203 (Balanced FERRALLA SFX Volume & Anti-Stacking Limiter)**:
  - `AudioManager.cs` / `PsxRetroAudioSynthesizer.cs` / `ScrapGameManager.cs`: added per-clip anti-stacking burst deduplication (`0.04s..0.11s`), rolling 0.24s polyphony gain attenuation (`1 / sqrt(1 + concurrent * k)`), FERRALLA combat headroom scaling (`0.82x`), per-channel SCRAP SFX throttles (Reactor hits, collisions, blasts, pickups, player hurt), and balanced `Psx98_Explosion_SFX` / `Psx98_CarHit_SFX` saturation drive so simultaneous explosions, collisions, and pickup clusters never spike louder than normal.
- **F-204 (Unmistakable Player Damage Feedback in FERRALLA — Local & Online)**:
  - `ScrapMatchEngine.cs` / `ScrapEnemyMeshFactory.cs` / `ScrapPlayerBinding.cs` / `ScrapHud.cs` / `ScrapGameManager.cs` / `ScrapNetSync.cs` / `en.json` / `ca.json`: wired `Engine.OnPlayerDamaged` to synchronized hurt feedback: crimson car flash (`0.22s`, shared zero-leak material) + `0.40s` post-hit damage grace, pooled overhead floating `"-HP"` damage popups, bottom HUD player card red flash + scale punch, crimson hit sparks, subtle human screen-edge red damage vignette, distinct heavy hull-thud hurt SFX, and a concise Wave 1 combat rule tip (`"RAM FAST TO ATTACK SAFELY • DODGE ENEMY CHARGES & BLASTS!"`).
- **Verification Results**: Visually inspected live Apple Metal GPU renders of the redesigned enemy fleet and EN/CA Shop Car Heal UI; `99/99` EditMode passed (`0` failures), `99/99` PlayMode passed (`MemoryBudgetPlayModeTests`: `233 -> 233` materials, `delta=0`, `568.1 -> 568.1 MB`), `589/589` EN/CA JSON parity, `0` Linux case clashes, and macOS Universal build (`2026-12-28/MotorBrawl.app`, `444 MB`) succeeded with `0` errors.

---

## Visual Polish F-206 (`feature/tournamentMode`): Compact Item-Only Player HUD Cards in Co-op (FERRALLA) & Crown Rush + Non-Overlapping Wave 1 Combat Tip
- **F-206 (Hide 3 Stock Life Icons in Infinite-Lives Modes)**:
  - `GameModeConfig.cs`: added `ShouldHidePlayerLivesHud => IsScrapMode || IsCrownRush`.
  - `PlayersHUD.cs` / `SceneUIBeautifier.cs`: in FERRALLA / SCRAP (co-op) and Crown Rush (Corones), hid the 3 stock car life icons (`Child 1`) and `deadLine` (`Child 3`), and compacted each top-right player card (`408x98` -> `112x98` anchored at `x = 878`, preserving exact `26px` right margin) into a sleek item-only badge (`[P1..P4]` medallion + `80x80` item slot) while keeping the full 3-life card intact in Deathmatch and Race Mode.
  - `ScrapHud.cs`: moved the Wave 1 combat rule tip pill (`CombatTip`) from `y = -226` (top, where it overlapped the `Rage 0%` bar) cleanly above the bottom team bar (`anchor (0.5, 0), y = 132`) with zero overlap.
- **Verification Results**: Visually verified live Apple Metal GPU captures of both SCRAP co-op and Crown Rush HUD layouts; `99/99` EditMode passed (`0` failures), `99/99` PlayMode passed (`MemoryBudgetPlayModeTests`: `234 -> 234` materials, `delta=0`, `557.2 -> 557.2 MB`), `0` Linux case clashes, and macOS Universal build (`2026-12-28/MotorBrawl.app`) succeeded with `0` errors.

---

## Fixes & Polish F-207, F-208 & F-209 (`feature/tournamentMode`): Pause Layering Above SCRAP HUD, Endless `∞` Wave Indicator, and Top-Docked Rage Bar
- **F-207 (Pause Menu Layering & World-Marker Suppression in SCRAP)**:
  - `InGameMenu.cs`: added static `IsPauseOpenStatic`, `PauseOverlaySortingOrder = 180`, `PauseSettingsSortingOrder = 185`, and `EnsureTopOverlaySorting(panel, sortingOrder)` (attaching an `overrideSorting` `Canvas` + `GraphicRaycaster` to `menuSet` and `menuSettings`) so the Pause card & Settings always render cleanly above all SCRAP UI canvases.
  - `ScrapHud.cs` / `ScrapShopUI.cs` / `ScrapVoteUI.cs`: suppress overhead downed revive badges, `"-HP"` damage popups, and damage vignette while Pause / Settings / blocking modals are open (restoring cleanly on resume), and pause Shop/Vote `LateUpdate` input polling while paused.
- **F-208 (Endless Mode `∞` Wave Counter Across All SCRAP Screens)**:
  - `ScrapDefinitions.cs`: added `ScrapCatalog.FormatWaveLabel(waveFormat, wave, totalWaves)` rendering `WAVE {0} / ∞` (`\u221E`) whenever `totalWaves <= 0`.
  - `ScrapHud.cs` / `ScrapShopUI.cs` / `ScrapResultUI.cs` / `ScrapGameManager.cs` / `ScrapNetSync.cs`: pass `0` for `totalWaves` in Endless mode (`ScrapDifficulty.Endless`) across HUD, Intro banner, Shop header, Results, and online client mirror so Endless displays `WAVE 3 / ∞` / `ONADA 3 / ∞` instead of `3 / 3`.
- **F-209 (Top-Docked Rage Bar Above Arena Playfield)**:
  - `ScrapComboFrenzyFX.cs` / `ScrapHud.cs`: relocated the `Rage` dock from `y = -222` (`32px`, floating over the upper arena rim and car tags) up to `y = -139` (`28px`, bar `22px`) snugly tucked under the top Reactor dashboard (bottom at `-120`), and shifted the transient alert banner cleanly beneath it (`y = -188`, `56px`) with zero overlap.
- **Verification Results**: Visually verified live Apple Metal GPU captures (`f207_pause_over_scrap.png`, `f208_f209_endless_rage_en.png`, `f208_f209_endless_rage_ca.png`, confirming crisp `∞` glyph rendering and unobstructed Pause & Rage positioning); `99/99` EditMode passed (`0` failures), `99/99` PlayMode passed (`MemoryBudgetPlayModeTests`: `233 -> 233` materials, `delta=0`, `561.4 -> 561.4 MB`), `589/589` EN/CA JSON parity, `0` Linux case clashes, and macOS Universal build (`2026-12-28/MotorBrawl.app`, `444 MB`) succeeded with `0` errors.

---

## Visual Polish F-210 (`feature/tournamentMode`): Hide Legacy Parsec Lobby Button on All Platforms
- **F-210**:
  - `SceneUIBeautifier.cs`: unconditionally hides the legacy Parsec globe button (`Online Button` / Parsec button) in the Lobby on Windows, macOS, and Linux instead of only macOS.
  - `OnlineMenuUI.cs`: defensively hides `"Online Button"` on build and docks `OnlineMultiplayerEntryBtn` flush at the top-right corner (`(-20, -14)`) across all platforms.
  - `OnlineMultiplayerPlayModeTests.cs`: added regression assertions confirming `"Online Button"` is hidden and `OnlineMultiplayerEntryBtn` docks flush at `x = -20`.
- **Verification Results**: `99/99` EditMode passed (`0` failures), `99/99` PlayMode passed (`MemoryBudgetPlayModeTests`: `232 -> 232` materials, `delta=0`, `528.7 -> 528.7 MB`), and macOS Universal build (`2026-12-28/MotorBrawl.app`) succeeded with `0` errors.

---

## Major Update F-211, F-212, F-213 & F-214 (`feature/tournamentMode`): 9-Stage 3×3 Campaign + 3 New Hats + Scrapyard Boss Finale, Lively SCRAP Victory/Defeat Showcase, Runtime Mutator Audit + Regeneration Fix + Lifesteal Upgrade, and Custom Cartoon Icons for All 22 Co-op Modifiers
- **F-211 (9-Stage 3×3 Single-Player Campaign & 3 New Sculpted Hats)**:
  - `CosmeticHats.cs` / `CarHatAttachment.cs` / `HatIconFactory.cs` / `HatPickerLobbyUI.cs`: expanded cosmetic catalog to 12 hats by adding sculpted 3D cartoon-outlined `Hard Hat` (`9`), `Racing Helmet` (`10`), and `Scrap Welder` (`11`) + matching 128×128 icons, moving `Golden Hat` unlock to Stage 9 (`Complete Campaign`), and expanding the Lobby Hats Gallery (`720px`, 6×2 grid).
  - `CampaignEngine.cs` / `ScrapWaveTable.cs` / `ScrapMatchEngine.cs`: expanded Campaign from 6 to **9 stages** covering every current map & mode: Lv 6 `HEX COLLAPSE` (Falling Platforms Deathmatch -> `Hard Hat`), Lv 7 `COASTAL GRAND PRIX` (Coastal Circuit Race -> `Racing Helmet`), Lv 8 `CONSTRUCTION RALLY` (Construction Yard Race -> `Scrap Welder`), and Lv 9 FINAL `SCRAPYARD SIEGE` (curated 3-wave SCRAP Boss Siege with Titan Mini-Boss, Vote + Shop, and The Shredder Boss -> `Golden Hat`).
  - `CampaignMenuUI.cs` / `CampaignRuntimeManager.cs` / `ScrapBootstrap.cs` / `ScrapGameManager.cs`: upgraded Campaign menu to a 3×3 `1420x888` grid (`432x224` cards), wired Stage 9 `ScrapBootstrap` + `HandleScrapCampaignOutcome` Victory/Defeat modal routing, and adjusted 9-pip spacing.
- **F-212 (Lively SCRAP Victory & Defeat Showcase with Prominent Waves Survived)**:
  - `ScrapDefinitions.cs` / `ScrapResultUI.cs` / `ScrapGameManager.cs`: rebuilt Victory & Defeat modals with rotating radial sunburst rays, pooled UI particles (44 Victory confetti/stars; 28 Defeat rising wreck smoke & sparks), 3 staggered Victory stars with chimes / Defeat slam-shake with scrolling yellow-black hazard stripes, SFX mixer stingers, pulsing CTA button, hidden combat overlays while open, and a prominent hero `WAVES SURVIVED` / `ONADES SOBREVIVIDES` plaque with reached-wave pill (`WAVE 10 / 10` or `STOPPED AT WAVE 3 / 10` / `∞`) and 10 color-coded wave progress pips.
- **F-213 (Runtime Co-op Modifier Audit, Regeneration Fix & New `LIFESTEAL` / `ROBAVIDA` Upgrade)**:
  - `ScrapDefinitions.cs` / `ScrapUpgradeLedger.cs` / `ScrapMatchEngine.cs` / `ScrapMutators.cs`: added 11th Shop upgrade `ScrapUpgrade.Lifesteal` (`+6%/+12%/+18%` damage dealt stolen as HP, exact 30-bit `uint32` network packing keeping `ScrapStatePacket` at 80 bytes), fixed `Regeneration` so dealing damage never cancels regen (`2.5s` delay, `2.5%/s` per level), upgraded `Vampirism` with `+8%` hit lifesteal + `+6 HP/kill` and floating emerald `"+HP"` popups (`ScrapHud.ShowHeal`).
  - `RandomModifierGet.cs` / `ScrapGameManager.cs` / `ScrapNetSync.cs` / `PlayerVehicleScript.cs`: fixed `Duplication` double-firing both charges in 20ms & mirrored `ClientMutatorBits` online, added missing `14m` protective shockwave on `LastChance` save, applied `Heavyweight` to area item blasts & Spatula, applied `AllOrNothing` to Domino & Save toast, passed dynamic `ProMechanics` `+60 HP` repair label into `ScrapShopUI`, and reset `ExternalBrakeReverseMult = 1f` on `PlayerVehicleScript.Init()`.
- **F-214 (Custom 128×128 Cartoon Icons for All 11 Shop Upgrades & All 11 Mutators)**:
  - Created `ScrapIconFactory.cs` (static `DontUnloadUnusedAsset`-cached 128×128 cartoon-outlined sprites for all 11 Shop upgrades + all 11 Vote/Nightmare mutators), wired framed `34x34` upgrade icons across all 11 `ScrapShopUI` rows (6 left + 5 right) and `90x90` Mutator Artwork Medallions with corner `1/2/3` pips across all `ScrapVoteUI` cards.
- **Verification Results**: Visually verified live Apple Metal GPU renders (`f211_campaign_9stages_en/ca.png`, `f200_shop_heal_ca.png`, `f187_m3_vote_ca.png`, `f212_scrap_defeat_en/ca.png`, `f212_scrap_victory_en.png`); `99/99` EditMode passed (`0` failures), `99/99` PlayMode passed (`MemoryBudgetPlayModeTests`: `253 -> 253` materials, `delta=0`, `557.3 -> 557.3 MB`), `610/610` unique EN/CA JSON parity, `0` Linux case clashes, and macOS Universal build (`2026-12-28/MotorBrawl.app`, `444 MB`, `21.6s`) succeeded with `0` errors.

---

## Polish & Balance F-216 & F-217 (`feature/tournamentMode`): Lively SCRAP Round Timer & Enemy Counter HUD Feedback + Tougher Normal Difficulty & Rebalanced Sustain
- **F-216 (Rich Round-Timer & Remaining-Enemy Feedback in FERRALLA / SCRAP HUD)**:
  - `ScrapIconFactory.cs`: added two static zero-leak 128×128 cached cartoon icons (`GetHudClockIcon()` stopwatch & `GetHudEnemyIcon()` enemy target reticle).
  - `ScrapHud.cs` / `en.json` / `ca.json`: upgraded the top dashboard (`736px`) and counter pill (`246×38`) with crisp cartoon icons, high-contrast white outlined labels (`TIME 0:04` / `TEMPS 0:04`, `ENEMIES 3/12` / `ENEMICS 3/12`, `READY 3` / `LLEST 3`, `CLEAR!` / `SUPERADA!`), live draining progress fill bar tracking wave starting totals seamlessly across local & online modes, instant ease-out scale punch + bright impact flash + floating right-edge delta popup (`-1`, `4!`, `CLEAR!`) on every enemy drop / urgent countdown tick, golden climax pulse at `<= 3` remaining enemies, warning amber (`<= 15s`) -> urgent crimson heartbeat (`<= 5s`) with rising `Psx98_CountdownBeep_SFX` / `Psx98_UiClick_SFX` / `Psx98_CountdownGo_SFX` ticks, and live EN/CA re-translation of the Wave 1 combat tip.
- **F-217 (Tougher Normal Co-op Difficulty & Rebalanced Regeneration / Lifesteal Sustain)**:
  - `ScrapUpgradeLedger.cs` / `ScrapMatchEngine.cs` / `ScrapMutators.cs`: tuned `Regeneration` (`2.5% -> 1.0%/s` per level -> `1%/2%/3%/s` max, base cost `40 -> 65`, out-of-damage delay `2.5s -> 4.5s` with exact tick-clamped `activeDt`, still never canceled by dealing damage), `Lifesteal` (`+6% -> +3%` per level -> `3%/6%/9%` max, base cost `40 -> 55`), and `Vampirism` hit lifesteal (`8% -> 4%`, keeping `+6 HP/kill` & `30%` revive tradeoff), updating `GetEffectiveStats()` to read directly from `Defs[].PerLevelDelta`.
  - `ScrapDefinitions.cs` / `ScrapGameManager.cs`: ramped `Normal` enemy scaling (`EnemyHpMult 1.25 -> 1.45`, `EnemyDamageMult 1.35 -> 1.65`, `EnemyCountMult 1.20 -> 1.32`, `SpecialSwapFraction 0.15 -> 0.25`) alongside Hard/Expert/Nightmare/Endless ladder, steeper per-wave HP (`+12%/wave`) & damage (`+11%/wave`), and difficulty/wave-scaled enemy movement pace (`GetEnemySpeedScale`: `1.08x` Normal -> `1.26x` Nightmare + wave bonus).
- **Verification Results**: Visually verified live Apple Metal GPU renders (`f208_f209_endless_rage_ca.png`, `f216_hud_timed_urgent_ca.png`, `f216_hud_enemies_climax_en.png`); `99/99` EditMode passed (`0` failures), `99/99` PlayMode passed (`MemoryBudgetPlayModeTests`: `252 -> 252` materials, `delta=0`, `558.1 -> 558.1 MB`), `614/614` unique EN/CA JSON parity, `0` Linux case clashes, and macOS Universal build (`2026-12-28/MotorBrawl.app`, `444 MB`) succeeded with `0` errors.

---

## Balance Polish F-218 (`feature/tournamentMode`): Fair Wave 1 Opening Ramp in FERRALLA / SCRAP Co-op
- **F-218 (Smooth Zero-Upgrade Wave 1 Opening While Keeping Full Wave 3+ Challenge)**:
  - `ScrapDefinitions.cs`: added `GetEarlyWaveDamageRamp` (`0.55x` Wave 1 -> `0.80x` Wave 2 -> `1.00x` Wave 3+), `GetEarlyWaveHpRamp` (`0.78x` Wave 1 -> `0.90x` Wave 2 -> `1.00x` Wave 3+), and Wave 1/2 speed easing (`0.92x` / `0.97x` -> full `1.00x` Wave 3+) so zero-upgrade 100 HP players aren't 3-shotted in Wave 1 while Wave 3+ delivers full F-217 Normal+ toughness.
  - `ScrapWaveTable.cs`: blocked `SpecialSwapFraction` from swapping Wave 1 Rookies into heavy/explosive `Rammer`/`Kamikaze` enemies (light swaps only in Wave 2, full swaps from Wave 3+), gently eased Wave 1 count scale (`0.84x`), paced Wave 1 over `26s`, and bumped Wave 1 bonus to `35` Scrap.
  - `ScrapCombatMath.cs` & `ScrapPlayerBinding.cs`: raised `PlayerContactDamageThreshold` from `0.35f -> 0.48f` so winning a ram with higher closing speed is genuinely safe as advertised, and increased post-hit hurt grace from `0.40s -> 0.65s` to prevent instant multi-car stunlock deletions.
  - `ScrapEditModeTests.cs`: added F-218 regression assertions for Wave 1 zero-Rammer/Kamikaze swaps, Wave 1 damage cap (`<=18`), Wave 3+ full ramp (`>32`), and faster-ram player safety.
- **Verification Results**: `99/99` EditMode passed (`0` failures), `99/99` PlayMode passed (`MemoryBudgetPlayModeTests`: `253 -> 253` materials, `delta=0`, `545.3 -> 545.3 MB`), `0` Linux case clashes, and macOS Universal build (`2026-12-29/MotorBrawl.app`, `444 MB`) succeeded with `0` errors.

---

## UX Clarity F-219 (`feature/tournamentMode`): Unmistakable Reactor Repair & Revive Speed Labels in SCRAP Shop
- **F-219**:
  - `en.json` / `ca.json` / `ScrapShopUI.cs`: renamed the ambiguous bottom Shop button (`REPAIR (+40 HP / 10)` / `REPARA (+40 HP / 10)`) to **`FIX REACTOR (+40 / 10)`** / **`REPARA REACTOR (+40/10)`** (preserving dynamic `+60` `ProMechanics` substitution) and the ally revive-speed upgrade (`REPAIR` / `REPARACIÓ`) to **`REVIVE SPEED`** / **`REANIMACIÓ`** so it is immediately distinct from `HEAL CAR (+50% / 15)` and `ARMOR`.
- **Verification Results**: Visually verified EN & CA live Metal GPU Shop renders (`f200_shop_heal_en.png`, `f200_shop_heal_ca.png`, zero clipping); `99/99` EditMode passed, `99/99` PlayMode passed (`MemoryBudget`: `254 -> 254`, `delta=0`), `614/614` EN/CA parity, and macOS Universal build (`2026-12-29/MotorBrawl.app`) succeeded with `0` errors.

---

## Balance & Feel F-220 (`feature/tournamentMode`): Fast Race Mode Leader Pace & Balanced Position Catch-Up
- **F-220**:
  - `RaceCircuitEngine.cs` / `PlayerVehicleScript.cs`: raised 1st-place base top speed (`RaceMaxSpeedMultiplier`: `1.72 -> 2.15`, ~`25.8 -> 32.3 m/s`), acceleration (`1.95 -> 2.25`), and cornering grip/yaw (`LateralGrip 18.5 -> 20.5`, `Yaw 3.85/3.35 -> 4.05/3.55`), while tightening trailing catch-up from extreme `+32%` (`1.32x`) down to a crisp balanced `+14%` (`1.14x`) and removing the extra `1.15x` acceleration exaggeration so pulling into 1st place feels fast and smooth instead of slamming into mud.
  - `RaceModeEditModeTests.cs` & `RaceModePlayModeTests.cs`: updated F-220 assertions verifying fast leader base speed (`>= 2.10x`) and balanced catch-up (`1.12x..1.18x`).
- **Verification Results**: `99/99` EditMode passed, `99/99` PlayMode passed (`MemoryBudget`: `253 -> 253`, `delta=0`, `560.0 -> 560.0 MB`), and macOS Universal build (`2026-12-29/MotorBrawl.app`) succeeded with `0` errors.

---

## Bugfixes F-221 & F-222 (`feature/tournamentMode`): Fix Race Mode Intermittent Slowdowns & Central SCRAP Reactor Car Trap
- **F-221 (Eliminated Race Mode Intermittent Slowdown Bugs)**:
  - `BoostModifierScript.cs`: fixed Race Mode Boost item previously clamping velocity down to Derby's `25.2 m/s` (slower than Race's `32.3..36.8 m/s` top speed!) — Race Boost now surges cleanly at `>= 1.38×` current Race top speed with crisp `0.82s` dash duration.
  - `PlayerVehicleScript.cs`: added high-speed Race/Derby WheelCollider micro-bounce protection (`0.14s` coyote ground grace + short deck raycast fallback) so triangle seams/curbs at 32+ m/s never flicker `touchingGround = false` into `FallFunction()` air drag; replaced coroutine-based `SetInitialTurbo`/`EndInitialTurbo` with a deterministic `_initialTurboTimer` (zero overlapping-coroutine `0.22x` STUN leaks); added Race Mode `FixedUpdate` self-healing guards for `vehicleMaxSpeed`, `vehicleAcceleration`, `vehicleRB.drag`, and `dashCollided`; and set `startAcceleration = true` immediately on GO if throttle is held.
  - `VehicleTriggerAndCollisionEvents.cs` & `ChangeCarFriction.cs`: shortened Race Mode dash-graze `dashCollided` lockout (`1.0s -> 0.22s`) and guarded `OnSand`/`ChangeCarFriction` out of Race Mode.
- **F-222 (Fixed Car Trapped Under Central SCRAP Reactor)**:
  - `ScrapReactor.cs`: replaced the sphere-collapsed `CapsuleCollider` (`height 5.6 < 2 * 3.1`, which curved inward at bumper height creating an overhanging lip!) with a tall strictly-vertical cylinder-wall `CapsuleCollider` (`center y=0.5m, height=14.0m, r=3.15m`, vertical from `y=-3.35m..+4.35m`) + owned zero-friction `PhysicMaterial`.
  - `ScrapGameManager.cs`: added `EnforceReactorAntiWedge()` every `FixedUpdate` to smoothly eject any penetrating active player car outside `MinPlayerClearanceRadius` (`4.40m`) while preserving tangential sliding velocity.
- **Verification Results**: Added F-221 Race Boost/self-heal PlayMode assertions, F-222 Reactor vertical collider + anti-wedge ejection PlayMode assertions, and stabilized the `F165_RaceModeHud` headless timing check; `99/99` EditMode passed, `99/99` PlayMode passed (`MemoryBudget`: `253 -> 253`, `delta=0`), and macOS Universal build (`2026-12-29/MotorBrawl.app`) succeeded with `0` errors.

---

## Bugfixes & Balance F-224, F-225, F-226 (`feature/tournamentMode`): Clean Hot Potato Bomb Passing, Visible SCRAP `x2` Duplication HUD & Fair Co-op Ramming / Boss Item Pace
- **F-224 (Prevented Hot Potato Bomb Duplication When Passing)**:
  - `HotPotatoBombModifier.cs`: guarded `Activate()` against spawning local bombs on Online Clients (`IsOnlineSessionActive && IsClientOnly`); updated `TryTakeBombFrom(slot)` to remove all matching tags and purge stray visuals; rewrote `NotifyCarCollision(playerA, playerB)` so colliding when both cars hold bombs never swaps/stacks, transfers cleanly from holder to non-holder, deduplicates redundant tags on the same holder, and invokes `PurgeStrayVisualsOnCar` on both old and target cars.
- **F-225 (Visible SCRAP `Duplication` `x2` Item Badge & Reliable Second Use)**:
  - `PlayersHUD.cs`: added a high-contrast golden cartoon **`x2`** corner pill badge (`MB_ItemChargesBadge`, `56×34`, `26pt` bold, smooth `Update()` spring ease) via `SetModifierCharges(int)` + `PulseModifierIcon()` + Online Client `NetworkRollCoroutine` sync.
  - `RandomModifierGet.cs`: prevented `FixedUpdate()` from calling `playerHud.ClearModifiers()` after Use #1 when `_scrapDuplicateCharges > 0` — keeps the item visibly armed for Use #2, hides the `x2` badge cleanly, and pulses the item icon (`0.35s` cooldown + release guard); calls `SetModifierCharges` immediately inside `SetModifier()`.
- **F-226 (Safer Offensive Ramming & Faster Boss Item Combat in SCRAP Co-op)**:
  - `ScrapCombatMath.cs` & `ScrapGameManager.cs` & `ScrapPlayerBinding.cs`: made aggressive offensive rams (`>= 12 m/s` & `>= 85%` enemy closing, or Boss/Titan rams `>= 9 m/s` & `>= 90%`, or Dash/Frenzy) take **0** self-damage; capped single-hit contact damage (`24 HP` regular / `30 HP` Boss-Titan, eliminating 150 HP Boss 1-shots) and Boss Stomp (`<= 42 HP`); added clean stun-free peel-away bounce (`8.5..13 m/s`) + `0.55s` `GrantHurtGrace` off Boss/Titan chassis; scaled player item hits by `RamDamageMult` + Boss-Breaker damage (`1.8×` Titan / `2.6×` Boss).
  - `DerbyArenaManager.cs` & `PlayersHUD.cs`: accelerated SCRAP item box spawning (`0.65s` / cap `18`, boosted to **`0.45s` in pairs up to `22` simultaneous boxes** during Boss/Titan waves) and shortened SCRAP item roulette spin time from `2.25s` down to **`~0.58s`** so players can always grab and fire items in time against Bosses.
- **Verification Results**: Visually verified live Apple Metal GPU render (`f225_duplication_x2_hud.png` showing crisp `x2` badge & dense arena item boxes); added F-224/F-225/F-226 EditMode & PlayMode assertions; `99/99` EditMode passed (`0` failures), `99/99` PlayMode passed (`MemoryBudget`: `255 -> 255` materials, `delta=0`, `539.4 -> 539.4 MB`), and macOS Universal build (`2026-12-29/MotorBrawl.app`) succeeded with `0` errors.

---

## Bugfixes F-227 & F-228 (`feature/tournamentMode`): Derby Mode Plunger Physics Overhaul & Reliable Crown Rush Car-to-Car Transfer
- **F-227 (Fixed Derby Mode Plunger Collisions, Rope, Obstacle Anchoring, Whip & Speed Clobbering)**:
  - `plungerInstance.cs`: added `DisablePlungerPhysics()` (immediately disables solid `BoxCollider`s & sets `body.isKinematic = true` on latch and destroy so the 10-kg plunger never causes PhysX depenetration explosions inside hooked rival cars); initialized `LineRenderer` on frame 0 and updated in `LateUpdate()` (hiding cleanly on destroy, eliminating the `(0,0,0)` spawn flash); moved hooked-rival yank and Derby whip-deflect to deterministic `FixedUpdate()` with `4.6m` trigger margin (preventing premature 22 m/s head-on PhysX spikes into the shooter), antipodal-Slerp guard for backward throws, and impact-axis-only recoil cancellation so driving shooters aren't dead-stopped; immediately retracted missed Derby shots hitting bumpers/obstacles/floor or dropping below `-1.5m`, and released tethers if either car falls below `-2.5m` or enters Toilet flush; started forward SphereCast `0.8m` behind the plunger so close-range rivals aren't skipped.
  - `PlayerThrowPlunger.cs` & `DerbyArenaManager.cs` & `VehicleTriggerAndCollisionEvents.cs`: removed stale `vehicleMaxSpeed = savedMaxSpeed` speed-slashing, made `DerbyBumperBehaviour` ignore non-vehicle/Plunger colliders, and aligned collision hook whip & shooter velocity preservation.
- **F-228 (Fixed Unreliable Crown Rush Car-to-Car Crown Transfer)**:
  - `CrownRushEngine.cs`: tightened `DefaultStealCooldown` (`0.85s -> 0.55s`) and tracked `_lastCrownDonorId` so previous-holder anti-ping-pong stays protected while a 3rd challenger can steal cleanly after `0.18s`.
  - `CrownRushManager.cs` & `VehicleTriggerAndCollisionEvents.cs`: added `OnCollisionStay` Crown/Bomb contact notification, robust `Decals.ResolvePlayer(collision.collider)` resolution, continuous `CheckProximityCrownSteal()` (`3.15m` XZ, `1.85m` Y) fallback in `Update()` for WheelCollider grazes & cooldown/immunity-expiry grinds, and active-slot `Engine.PlayerCount` sizing across local & online modes.
- **Verification Results**: Added F-227 Derby Plunger (kinematic/no-collider latch, bumper retract, speed integrity) and F-228 Crown Rush (3rd-party steal + proximity sustained-contact transfer) tests in `DerbyArenaPlayModeTests`, `CrownRushEditModeTests`, and `CrownRushPlayModeTests`; `99/99` EditMode passed (`0` failures), `99/99` PlayMode passed (`MemoryBudget`: `255 -> 255` materials, `delta=0`, `530.1 -> 530.1 MB`), and macOS Universal build (`2026-12-29/MotorBrawl.app`) succeeded with `0` errors.

---

## Polish, Bugfix & Balance F-229, F-230, F-231 (`feature/tournamentMode`): SCRAP Wave-Clear Positive Reinforcement, Orientation-Aware Reactor Anti-Wedge & Complete Boss/Titan Rebalance
- **F-229 (Juicy Positive Reinforcement on SCRAP Wave Clear)**:
  - `ScrapHud.cs`, `ScrapFxPool.cs`, `ScrapGameManager.cs`, `en.json`, `ca.json`: built a zero-leak animated Wave Cleared centerpiece celebration (rotating 8-ray golden sunburst, bouncy Emerald & Gold comic stamp with rotating EN/CA team praise, staggered `+SCRAP BONUS!` / `REACTOR +HP` / `ALLIES REVIVED!` pills, 24-piece gravity confetti burst, emerald/gold joy screen-edge flash, rising 3-note arcade fanfare chord, and 3D Reactor firework rings + player car sparks), with Pause/Vote/Shop auto-hide and full Online Client parity.
- **F-230 (100% Orientation-Aware SCRAP Reactor Anti-Wedge Fix)**:
  - `ScrapReactor.cs`, `ScrapGameManager.cs`, `ScrapPlayerBinding.cs`: replaced the fixed `4.40m` clearance with `ScrapReactor.ComputeOrientedPlayerClearance()` matching `Vehicle Set 1`'s true `3.90m × 1.96m` footprint (`~4.33m` broadside, `~5.31m` nose-in, `~5.45m` corner-in) so the car nose can never penetrate the `3.15m` Reactor cylinder; also covers downed cars (nudging their revive anchor outside), levels tilted cars upright (`Vector3.Dot(up, Vector3.up) < 0.90`), and gives a clean `4.5 m/s` outward slide deflection.
- **F-231 (Complete SCRAP Boss & Titan Balance Overhaul)**:
  - `ScrapDefinitions.cs`, `ScrapObjectives.cs`, `ScrapCombatMath.cs`, `ScrapGameManager.cs`, `PlayersHUD.cs`: toned down Titan/Boss Reactor damage (`32`/`38` at `2.60s`/`2.80s` intervals, capped `<= 75`/`<= 95` per hit so they threaten the Reactor over 45-55s instead of melting it in 8-13s); applied fair Boss/Titan HP scaling (`0.36x` Boss / `0.58x` Titan inside `ComputeScaledEnemyHp` -> ~`3,900 HP` Normal W10 Boss vs old `10,858 HP`); widened stomp telegraphs to genuinely dodgeable windows (`1.50s`/`1.55s`, tighter `8.5m`/`7.5m` radius, `<= 26 HP` stomp cap, gentler `7.2 m/s` vacuum pull); made deliberate Boss/Titan rams (`>= 5.5 m/s`) take `0` self-damage with `+40%` ram damage, `0.85s` post-ram grace & `9.5..14 m/s` peel-away bounce; boosted Boss-Breaker item damage (`3.4×` Boss / `2.4×` Titan) and shortened SCRAP item roulette spin to `~0.27s`.
- **Verification Results**: Visually verified live Metal GPU captures (`f229_wave_cleared_ca.png`, `f229_wave_cleared_en.png`, zero overlap); `621/621` EN/CA JSON parity; added F-229, F-230 (nose-in tilted car at `4.60m` ejected upright to `>= 5.25m`), and F-231 EditMode/PlayMode assertions; `99/99` EditMode passed (`0` failures), `99/99` PlayMode passed (`MemoryBudget`: `252 -> 252` materials, `delta=0`, `537.5 -> 537.5 MB`), and macOS Universal build (`2026-12-29/MotorBrawl.app`) succeeded with `0` errors.

---

## Bugfix F-232 (`feature/tournamentMode`): Freeze Falling Platforms, Chaos Events & Obstacles Until Countdown Finishes
- **F-232 (Prevent Falling Platforms From Acting Before Countdown / During Tutorial)**:
  - `DerbyArenaManager.cs`: added `HasDerbyMatchStarted()` (false while any blocking arena modal such as `TutorialWindow` / Pause / Victory is open OR while no active car has finished the 3-2-1 countdown `raceStarted && timerStartRace <= 0f`) and `CurrentFallingPhaseElapsed`; gated `UpdateFallingPlatformsArena`, `UpdateChaosEvents`, and arena obstacle spawning on `HasDerbyMatchStarted()` so all 9 platforms stay completely still & solid in `Idle` (`0.0s`) with zero warnings/beeps/drops until `GO!`.
  - `DerbyArenaPlayModeTests.cs`: expanded `F186_FallingPlatformsArena_Builds9Tiles_WarnsDropsRecovers_AndCapturesVisualChecks` to assert platforms stay frozen at `Idle` (`0.0s`) both while `TutorialWindow` is open and during the 3-2-1 countdown, and advance normally once `GO!` fires.
- **Verification Results**: `99/99` EditMode passed (`0` failures), `99/99` PlayMode passed (`MemoryBudget`: `251 -> 251` materials, `delta=0`, `552.6 -> 552.6 MB`), and macOS Universal build (`2026-12-31/MotorBrawl.app`) succeeded with `0` errors.


---

## Feature F-233 (`feature/game-engagement`): Deep Career Progression, Rotating Contracts, Mode Mastery, Unlockable 3D Armory & Online Multiplayer Level/Title Showcase
- **Core Persistence & Economy (`Assets/Scripts/Core/PlayerProgressionStore.cs`)**:
  - Built pure C# persistent career engine (`motorbrawl_progression_v1.json`, auto-isolated to temp path during automated tests) powering **Driver XP Levels 1–50 & Prestige Stars** (`+15%` permanent XP multiplier & `+500` Coins per Prestige + `Mythic Brawler` title), **Brawl Coins**, **Win Streaks** (up to `+50%` Streak XP), **Daily First-Win Bonus** (`+120 XP` & `+75 Coins` once per UTC day), **3 Rotating Active Contracts** (12 templates across all modes with automatic refill on completion & 25-coin reroll), **5 Mode Mastery Tracks** (`Rank 0..10` across Deathmatch, Crown Rush, Race Mode, SCRAP Co-op, and Tournament with rank-up coin payouts), and dual-path **Armory Unlocks** (auto-unlock at Level milestones OR buy early with Coins):
    - **8 Exhaust/Tire Trails** (`Standard Exhaust`, `Turbo Sparks`, `Blaze Flame`, `Acid Slime`, `Cyber Bolts`, `Party Confetti`, `Royal Plasma`, `Rainbow Nitro`).
    - **8 Car Underglows** (`No Underglow`, `Street Cyan`, `Champion Gold`, `Inferno Red`, `Radioactive Green`, `Royal Amethyst`, `Arctic Crystal`, `Chroma RGB`).
    - **12 Driver Titles** (`Rookie Driver` -> `Mythic Brawler`) and **7 Career Rank Tiers** (`Rookie` -> `Mythic`).
- **Online Multiplayer Sync & Showcase (`OnlineProtocol.cs`, `OnlineMultiplayerManager.cs`, `OnlineMenuUI.cs`, `PlayersHUD.cs`)**:
  - Extended `OnlineSlotInfo`, `OnlineLobbyState` (compactly appending the 24-byte progression tail only when non-default so legacy default-slot packet byte layouts stay 100% unchanged), and `OnlineLobbyUpdatePacket` (10-byte progression tail while preserving 2-byte/3-byte legacy compatibility) to replicate each player's **Level, Prestige Star, Equipped Title, Trail, and Underglow** live across Host & Clients.
  - Upgraded Online Room player bay cards (`OnlineMenuUI.cs`) to showcase every connected driver's rank-colored **`LV X` / `P1 LV X` badge**, colored **Driver Title banner**, and equipped **Hat & FX kit**; added crisp corner career level badges (`MB_DriverLevelBadge`) to Arena `PlayersHUD` cards.
- **Zero-Leak 3D Car Visuals & Interactive Career UI (`Assets/Scripts/Engagement/`)**:
  - `CarProgressionVisuals.cs`: renders speed-scaled exhaust particle trails and pulsing dual-layer neon underglow halos (including smooth HSV rainbow cycling) on Lobby & Arena cars using statically cached meshes, `CartoonParticleMaterials`, and `MaterialPropertyBlock` tinting (`0` per-car/per-frame material leaks!).
  - `EngagementBootstrap.cs` & `ProgressionHubUI.cs`: auto-mounts a sleek clickable top-left **Driver Profile Card** on Main Menu (hidden cleanly during the studio intro splash and sub-modals) and an aligned **Career Pill** on Lobby (`Current Building Scene`), opening the full 5-tab Cartoon Arcade **CAREER & ARMORY** hub (`CAREER`, `TRAILS`, `UNDERGLOW`, `TITLES`, `MILESTONES`) with full input modal guards (`MainMenuManageInputs`, `BackButtonScript`, `DoneButtonScript`, `ChangeColor`, `HatPickerLobbyUI`, `MainMenuModeSelectorUI`).
  - `MatchEngagementTracker.cs`, `PostMatchProgressionUI.cs`, `RandomModifierGet.cs`: tracks live match performance across EVERY game mode (Deathmatch, Hot Potato, Crown Rush steals, Race Mode placements, SCRAP Co-op waves & enemy wrecks, Tournament, Campaign clears, items used) and displays a non-blocking animated **MATCH REWARDS** breakdown card alongside Victory/Defeat screens with XP/Coin count-up, animated XP bar & Level-Up celebration, completed Contracts, new Armory unlocks, and the **Next Unlock** teaser.
- **Localization (`en.json` & `ca.json`)**: Added 98 EN/CA progression & mode keys (`719/719` exact 1:1 parity, `0` missing keys).
- **Verification Results**:
  - Live Metal GPU visual verification across 6 captures (`f233_menu_profile_en.png`, `f233_career_hub_ca.png`, `f233_armory_trails_en.png`, `f233_lobby_3d_visuals_en.png`, `f233_online_room_flex_en.png`, `f233_postmatch_xp_ca.png`), zero overlap and zero missing glyphs.
  - Added 6 EditMode tests (`GameEngagementEditModeTests`) and 3 PlayMode tests (`GameEngagementPlayModeTests`).
  - Full EditMode: **`105/105` passed (`0` failures)**.
  - Full PlayMode: **`102/102` passed (`0` failures)** (`MemoryBudget`: `255 -> 255` materials, **`delta=0`**, `539.1 -> 539.1 MB`).
  - macOS Universal build (`2026-12-31/MotorBrawl.app`): **Succeeded (`0` errors)**.


---

## Fixes F-234, F-235 & F-236 (`feature/game-engagement`): Gamepad Item Auto-Fire Guard, Native UI Integration & Complete Gamepad Menu Navigation Overhaul
- **F-234 (Eliminate Accidental Gamepad Item Auto-Activation — `InputSystem.cs`, `QuadControls.inputactions`, `QuadControls.cs`, `RandomModifierGet.cs`, `OnlineMatchSync.cs`)**:
  - Updated `InputSystem.IsActionPressed()` to check digital `ButtonControl.isPressed` instead of raw analog magnitude `> 0.3f` bleed.
  - Removed `<Gamepad>/dpad/*` bindings from `Quad.ShootForward/ShootBackwards/ShootLeft/ShootRight` (matching official Tutorial gamepad controls `Y/A/X/B` while keeping `BuildingMenu` D-pad bindings intact) so steering thumb-brush or stick/D-pad mirror modes never auto-fire items.
  - Added strict human rising-edge press detection, a held-button release gate (`_waitHumanFireRelease`) across item pickup (`SetModifier`) and closing blocking modals (`ExternalControlLock` / `SceneUIBeautifier.IsBlockingArenaModalOpen()`), a `0.14s` pickup arming delay (`_humanPickupArmDelay`), and full AI trigger cleanup in `ResetModifiers()`.
  - Updated `OnlineMatchSync.ReadLocalControls()` to match Tutorial gamepad controls (`RT/LT/LS/LB/RB` + `wasPressedThisFrame` on `Y/A/X/B` with `Gamepad.all` fallback) instead of right-stick drift auto-fire.
- **F-235 (Deep Native UI Integration Matching Hats — `PlayerProgressionStore.cs`, `SceneUIBeautifier.cs`, `EngagementBootstrap.cs`, `HatPickerLobbyUI.cs`, `ProgressionHubUI.cs`, `PostMatchProgressionUI.cs`, `en.json`, `ca.json`)**:
  - Removed the disconnected floating corner Driver Profile Card on Main Menu and top-bar Career Pill on Lobby.
  - Integrated a native `CareerButton` (`GARAGE` + inline rank-colored `LV` pill) directly into the 6-button `MainMenuButtons` stack right beneath `CAMPAIGN`, styled by `SceneUIBeautifier.LayoutMainMenuButtons()`.
  - Expanded Lobby bays (`Current Building Scene`) to 4 inline navigable rows (`COLOR`, `HAT`, `TRAIL`, `NEON`) with per-slot 3D live car preview (`EngagementBootstrap.SyncAllCarVisuals`), unified the bottom `CosmeticsFooter` into a single native progression ribbon (`FooterLevelCircle` + stats + XP bar + `GARAGE & CAREER` button), fixed `UnlockTag` `RectTransform` creation, and merged **Hats** directly as Tab 2 inside the unified 6-tab **GARAGE & CAREER** Locker (`CAREER | HATS | TRAILS | NEON | TITLES | MILESTONES`).
  - Docked `PostMatchProgressionUI` cleanly as a centered `780px` horizontal progression strip right underneath `FinishRoundMenu` (or top-center above `ScrapResultUI`), matching MotorBrawl's native result screen layout (`726/726` exact EN/CA localization parity).
- **F-236 (Complete Gamepad Menu Navigation Repair — `GlobalMenuInputs.cs`, `PlayerMenuInputsPressed.cs`, `MainMenuManageInputs.cs`, `InitCutscene.cs`, `SettingsMenuScript.cs`, `SettingsOptionSlider.cs`, `SettingsOptionResolution.cs`, `SettingsOptionScreenMode.cs`, `MainMenuModeSelectorUI.cs`, `CampaignMenuUI.cs`, `OnlineMenuUI.cs`, `DoneButtonScript.cs`, `InGameMenu.cs`, `FinishRoundMenu.cs`, `ProgressionHubUI.cs`)**:
  - Rebuilt `GlobalMenuInputs` (`[DefaultExecutionOrder(-200)]`) and `PlayerMenuInputsPressed` (`[DefaultExecutionOrder(-150)]`) with true every-frame rising/falling edge detection (eliminating the legacy alternating-frame toggle that dropped ~50% of crisp gamepad taps), direct `Gamepad.all` + `Keyboard.current` (Arrows + WASD + Enter/Space + Esc/Backspace) fallback with accurate `deviceId`, and `ConsumePressedEdges()` modal-close suppression.
  - Added full gamepad card/item/tab navigation inside `ProgressionHubUI` (`LB/RB` tabs, `D-pad / LeftStick` selection highlight across all 6 tabs, `A` equip/buy/reroll/prestige, `B` close, plus Lobby `Y` shortcut), Main Menu `X` Online shortcut + golden focus border + same-frame modal-close bleed guards, Mode Select SCRAP `Up/Down` & universal `X` AI-bot cycling, Settings slider hold-repeat + golden title focus + `A` confirm on Screen Mode/Resolution, `Gamepad.all` fixes in `CampaignMenuUI` and `OnlineMenuUI` (+ Online Lobby `LB/RB/Start`), and `EventSystem` focus clearing in `InGameMenu` & `FinishRoundMenu`.
- **Verification Results**:
  - Visually inspected all 4 live Metal GPU captures (`f235_menu_integrated_en.png`, `f235_unified_hats_tab_en.png`, `f235_lobby_inline_bays_ca.png`, `f235_postmatch_integrated_ca.png`), zero overlap and zero exceptions.
  - Full EditMode: **`105/105` passed (`0` failures)**.
  - Full PlayMode: **`103/103` passed (`0` failures)** including `MainMenu_F236_GamepadNavigation_WorksAcrossAllMenusAndUnifiedGarage` and `MemoryBudgetPlayModeTests` (`256 -> 256` materials, **`delta=0`**, `552.5 -> 552.6 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.


---

## Feature F-238 (Pillar 1 — `feature/game-engagement`): Rocket League-Style Live Interactive 3D Garage Showroom & Deep Unlockable Car Customization
- **Deep Pure-Gameplay Unlockable Catalog (`PlayerProgressionStore.cs`, `OnlineProtocol.cs`, `OnlineMultiplayerManager.cs`)**:
  - Expanded the Garage & Career catalog with 5 brand-new Rocket League-style customization layers unlocked strictly through gameplay Levels, Brawl Coins, and guaranteed post-match Item Drops (every Win or every 2 matches -> `MatchRewardSummary.DroppedGarageItemLabel`):
    - **12 Inventory-Linked Car Colors** (`Cars_Red`, `Cars_Blue`, `Cars_Yellow`, `Cars_Green`, `Cars_Orange`, `Cars_White` starter + `Cars_Turquoise`, `Cars_Pink`, `Cars_Violet`, `Cars_BlueDark`, `Cars_Gray`, `Cars_Brown` unlockable via Garage/drops; connected directly to local multiplayer Lobby `ChangeColor.cs` so Player 1 starts on their Garage color and players cycle unlocked inventory colors).
    - **10 Object-Space 3D Paint Finishes & Wraps** (`Standard`, `RacingStripes`, `CheckeredFlag`, `CarbonFiber`, `HazardChevron`, `CamoTactical`, `HotFlames`, `CyberGrid`, `GoldPlated`, `GalaxyNebula`) rendered directly inside `MotorBrawl_CarToonOutline.shader` (`_PaintFinishId` masked cleanly to painted body panels `uv.x > 0.502 && uv.y > 0.502` so headlights, taillights, tinted windows, grilles & license plate stay 100% crisp with `0` Texture2D allocations via `CarPaintTextureFactory.cs`).
    - **8 Sculpted 3D Wheel Rim Styles** (`Standard`, `NeonCyanRim`, `GoldAlloys`, `CrimsonTurbo`, `ToxicHazard`, `RoyalSpikes`, `IceCrystal`, `ChromaPulse`) mounted cleanly on all 4 spinning wheels (`Wheel_FL/FR/BL/BR`).
    - **8 Sculpted 3D Rear Spoilers & Accessories** (`None`, `StreetLip`, `GtWing`, `TwinTurbine`, `SharkFin`, `GoldCrownWing`, `DevilHorns`, `HoloBlade`) mounted flush on the rear trunk (`CarProgressionVisuals.cs`).
    - **8 KO Explosion VFX Styles** (`Standard`, `ConfettiParty`, `FlameNova`, `GoldenTrophy`, `CyberPulse`, `LightningStrike`, `GalacticVortex`, `RainbowSupernova`) triggered live on Arena rival knockouts (`MatchEngagementTracker.cs`) and testable on-demand in the Garage Showroom (`TEST KO FX [Y]`).
  - Extended `OnlineSlotInfo`, `OnlineLobbyState` (backward-compatible 16-byte tail only when non-default), and `OnlineLobbyUpdatePacket` (`14` bytes with progression) to sync all new customization layers cleanly across Host & Clients.
- **Live Interactive 3D Garage Showroom (`GarageShowroom3D.cs`, `ProgressionHubUI.cs`, `CartoonParticleMaterials.cs`, `EngagementBootstrap.cs`, `PostMatchProgressionUI.cs`, `HatPickerLobbyUI.cs`, `en.json`, `ca.json`)**:
  - Built an off-world (`y = -185`) interactive 3D studio (`640x640` `RenderTexture`, 3-point lighting, gold/cyan arcade turntable pedestal, zero-physics cloned `Vehicle Set 1` with live spinning wheels, auto-spin, mouse drag & Right-Stick 360° spin).
  - Upgraded `ProgressionHubUI` into a Rocket League-style 2-pane `1380x796` Showroom with live hover/D-pad preview on the 3D car across all 10 category tabs (`COLOR | PAINT | HATS | WHEELS | SPOILER` / `TRAILS | NEON | KO FX | TITLES | CAREER`), full gamepad navigation (`LB/RB` tabs, `D-pad` live preview, `A` equip/buy, `Y` test KO FX, `R-Stick` spin, `B` back), fixed URP 14 `_DstBlendAlpha` RenderTexture alpha preservation in `CartoonParticleMaterials.cs`, and added Post-Match `[DROP!]` item notifications (`788/788` exact EN/CA parity).
- **Verification Results**:
  - Visually inspected live Metal GPU captures (`f238_garage_3d_paint_en.png`, `f238_garage_3d_spoilers_ca.png`, `f238_garage_3d_hats_ca.png`) confirming crisp Racing Stripes, centered glowing Neon Cyan Rims, glowing Champion Gold Underglow, Carbon GT Wing, and zero UI overlap.
  - Full EditMode: **`106/106` passed (`0` failures)**.
  - Full PlayMode: **`103/103` passed (`0` failures)** including `MemoryBudgetPlayModeTests` (`266 -> 266` materials, **`delta=0`**, `557.0 -> 557.0 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.


---

## Feature F-238 (Pillar 2 — `feature/game-engagement`): Big New Maps Pack (+4 Playable Arenas & +3 Playable Race Circuits — 13 Total Maps)
- **4 Brand-New Playable Themed Arenas (`NewArenasBuilder.cs`, `DerbyArenaManager.cs`, `PlayerVehicleScript.cs`)**:
  - **`VolcanoArena` (`VOLCANO CRATER` / `CRÀTER VOLCÀ`)**: Obsidian crater island with glowing magma floor veins over a caldera lava sea, 4 looming volcanic peak cones with lava falls, 4 lava-rock pinball bumpers, rising ember particles, and **4 live cycling Magma Geyser Vents** (`VolcanoGeyserBehaviour`: Idle -> Orange Warning Pulse -> Erupting Magma Plume launching cars skyward with spark bursts & camera shake!).
  - **`IceArena` (`ICE GLACIER` / `GLACERA DE GEL`)**: Translucent frost-cracked polar ice rink over an arctic fjord with 8 floating icebergs, snow-capped pine trees, cartoon snowmen, icy crystal bumpers, falling snow flurries, and **controllable icy powerslide drift physics** (`0.48x` lateral grip on `IceArena` in `PlayerVehicleScript.cs`).
  - **`RooftopArena` (`NEON ROOFTOP` / `TERRAT NEÓ`)**: High-altitude `64m × 64m` retro '98 skyscraper helipad deck (`H` landing pad + yellow/black hazard drop ledges + cyan/magenta neon edge rails) surrounded by 18 glowing skyline skyscraper towers, overhead neon billboard arch, 4 HVAC bumpers, and **4 corner Neon Turbo Launch Strips** (`CreateThemedBoostPad`).
  - **`PirateArena` (`PIRATE GALLEON` / `VAIXELL PIRATA`)**: Hand-painted wooden plank galleon deck with brass compass rose over turquoise Caribbean waves, 4 tropical sandbar palm islands, 2 towering north pirate masts with striped sails, 4 cannon-barrel bumpers with treasure chests, and **segmented physical ship railings alternating with 4 open "Walk-the-Plank" diagonal ring-out chutes**.
- **3 Brand-New Playable Race Circuits (`RaceCircuitEngine.cs`, `NewRaceCircuitsBuilder.cs`, `RaceCircuitManager.cs`)**:
  - **`DesertCanyon` (`DESERT CANYON` / `CANYÓ DEL DESERT`)**: `455m` sweeping red-rock desert Grand Prix (`minEdgeDot = +0.648`, `minClearance = 25.5m`) with terracotta layered mesas, 2 natural sandstone canyon arches spanning overhead, 20 saguaro cacti, and orange/cream curbs.
  - **`SnowCircuit` (`ALPINE SNOW PASS` / `PAS ALPÍ DE NEU`)**: `413m` winter mountain circuit (`minEdgeDot = +0.978`, `minClearance = 32.2m`) with snow-capped pine forests, 6 cozy wooden ski chalets with warm glowing windows, a shimmering frozen glacial lake, cyan/snow curbs, and crisp alpine rally drift feel (`0.78x` lateral grip).
  - **`NeonCircuit` (`NEON SPEEDWAY` / `CIRCUIT NEÓ`)**: `446m` synthwave night speedway (`minEdgeDot = +0.975`, `minClearance = 32.7m`) with glowing cyan/magenta curbs, 6 giant Tron laser arches spanning over the highway, laser-grid abyss, and 18 cyber skyline monoliths.
- **Full Mode, Online, Tournament, Random & UI Wiring (`GameModeConfig.cs`, `OnlineProtocol.cs`, `TournamentEngine.cs`, `MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`, `en.json`, `ca.json`)**:
  - Expanded `ArenaMapType` (`0..7`), `RaceMapType` (`0..4`), `RandomMatchCombos` (`21` total Mode×Map combos across Deathmatch/CrownRush/Race), `TournamentEngine` Cup schedules (`DerbyCup`, `RaceCup`, `CrownCup`, `RandomMixCup`), and `OnlineLobbyState` wire clamps (`0..7` / `0..4`).
  - Upgraded Main Menu Mode Select (`MainMenuModeSelectorUI.cs`) with a zero-overlap 2-row map selector showing all 8 Arenas or all 5 Race Circuits immediately at a glance, synced Lobby & Online Room map pills, and added 27 EN/CA localization keys (`815/815` exact 1:1 parity).
- **Verification Results**:
  - Visually inspected all 8 unobstructed live Metal GPU renders (`f238_modeselect_8arenas_ca.png`, `f238_map_volcano.png`, `f238_map_ice.png`, `f238_map_rooftop.png`, `f238_map_pirate.png`, `f238_race_desert.png`, `f238_race_snow.png`, `f238_race_neon.png`).
  - Full EditMode: **`107/107` passed (`0` failures)** including mathematical zero-pinch ribbon verification across all 3 new circuits.
  - Full PlayMode: **`104/104` passed (`0` failures)** including `F238_NewMapsPack_BuildsAll4NewArenasAnd3NewRaceCircuits_WithZeroLeaks` and `MemoryBudgetPlayModeTests` (`272 -> 272` materials, **`delta=0`**, `525.3 -> 525.3 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.


---

## Fixes & Features F-240–F-245 (`feature/game-engagement`): Paint Skin Visibility/Zero-Flicker, Per-Mode Random Map, Neon Rooftop Polish, Lobby Map Debounce, Circuit Prop Clearance & Catalan Barretina Hat
- **F-240 (Car Paint Skin Disappearing & Flickering — `CarProgressionVisuals.cs`, `OnlineCarColorUtility.cs`)**:
  - Fixed `CarProgressionVisuals.ApplyPaintFinish()` to synchronize BOTH `_vehicleEvents.DefaultMaterial` and `_bodyRenderer.sharedMaterial` (preserving active respawn ghost-blink and clean un-skinned `_originalBodyMaterial` tracking), preventing `VehicleTriggerAndCollisionEvents.Update()` from overwriting painted car bodies every frame across Lobby, Garage, Arena, and Online.
  - Updated `OnlineCarColorUtility.ApplyColorToCar()` to preserve active `PaintFinishId` across Online color sync updates.
- **F-241 (Per-Mode Selectable Random Map — `GameModeConfig.cs`, `OnlineProtocol.cs`, `OnlineMultiplayerManager.cs`, `DoneButtonManager.cs`, `HotPotatoBootstrap.cs`, `CampaignEngine.cs`, `MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`, `en.json`, `ca.json`)**:
  - Added persisted `GameModeConfig.IsRandomMapEnabled`, `SelectExplicitArenaMap`, `SelectExplicitRaceMap`, `CycleMapOrRandom()`, and `RollRandomMapForCurrentMode()` so players can select **Random Map** inside any concrete mode (Deathmatch / Crown Rush across all 8 Arenas; Race Mode across all 5 Race Circuits), staying armed across rematches with match-start toast announcements.
  - Packed `OnlineLobbyState.RandomMapEnabled` into bit 1 of the existing 1-byte `RandomMatchEnabled` slot (**0 extra wire bytes**, 100% backward-compatible) and wired clickable `RANDOM MAP` / `MAPA ALEATORI` toggles in Mode Select, Lobby, and Online Room.
- **F-242 (Neon Rooftop Audio Spam & Visual Z-Fighting — `NewArenasBuilder.cs`, `DerbyArenaManager.cs`)**:
  - Moved the 4 Neon Rooftop turbo launch strips off the diagonal `(±17.3, ±17.3)` car spawn corners onto inner cardinal runways `(±12.5, 0.20, 0)` and `(0, 0.20, ±12.5)`, gated `DerbyBoostPadBehaviour.ApplyPadBoost` behind `HasDerbyMatchStarted()` & `car.raceStarted` (`0.85s` cooldown), subdivided `CreateSquareTopQuadMesh` into a `16×16` `70m` grid, recessed `RooftopMainSkyscraper` to `-0.85m`, and elevated `NeonEdge` rails cleanly to `y = 0.28m`.
- **F-243 (Lobby Map Button Double-Trigger Fix — `MainMenuModeSelectorUI.cs`)**:
  - Added `Navigation.Mode.None` + `ClearLobbyEventSystemSelection()` on Lobby top-bar buttons so `A`/`Enter`/`Space` never fires both Unity UI `Submit` and custom Lobby navigation, added `0.18s` unscaled pointer-click debounce (`OnLobbyMapButtonPointerClick`), `0.16s` `UpdateLobbyModeGamepadNavigation` cooldown, and Left-Stick hysteresis (`0.62` engage / `0.30` release).
- **F-244 (Race Circuit Track-Overlapping Roofs & Props — `NewRaceCircuitsBuilder.cs`)**:
  - Added strict spline clearance filtering (`IsClearOfTrack`) across all Desert Mesas, Cacti, Alpine Ski Chalets, Alpine Pines, and Neon Monoliths; moved Alpine Snow Pass chalets well clear of the circuit with roofs strictly below road deck (`y <= -2.7m`), and capped inner Desert Mesas below road deck (`-1.5m`).
- **F-245 (Sculpted 3D Catalan Barretina Hat — `CosmeticHats.cs`, `CarHatMeshFactory.cs`, `CarHatAttachment.cs`, `HatIconFactory.cs`, `ProgressionHubUI.cs`, `GarageShowroom3D.cs`, `en.json`, `ca.json`)**:
  - Added `HatId.Barretina = 12` (`AlwaysUnlocked` starter hat) with sculpted 3D crimson drooping wool sack, folded jet-black headband cuff, and rolled seam (~1,200 tris), custom `128×128` cartoon icon (`DrawBarretina`), compact Garage `HatCardsGrid` (`70px` rows) fitting all 13 hats cleanly without clipping, refined Showroom framing (`z=7.55`, `pitch=14.8°`), and full EN/CA localization (`822/822` exact 1:1 parity).
- **Verification Results**:
  - Visually verified live Metal GPU renders (`f240_lobby_skin_fixed.png`, `f238_map_rooftop.png`, `f245_shots/f238_garage_3d_hats_ca.png`).
  - Full EditMode: **`108/108` passed (`0` failures)**.
  - Full PlayMode: **`104/104` passed (`0` failures)** including F-240 35-frame zero-flicker check, F-242 Rooftop spawn clearance, F-244 Alpine Snow Pass track clearance, F-245 Barretina Showroom/icon checks, and `MemoryBudgetPlayModeTests` (`275 -> 275` materials, **`delta=0`**, `528.7 -> 528.7 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.


---

## Feature F-246 (`feature/game-engagement`): Collaborative Creative Sandbox Arena ("ARENA CREATIVA") with Multi-Gamepad Pre-Match Construction & 3D Flushing Toilet Trap
- **Pure Deterministic 7×7 Grid Blueprint Engine (`CreativeArenaEngine.cs`)**:
  - Added `ArenaMapType.BuilderArena = 8` (`CREATIVE ARENA` / `ARENA CREATIVA`) selectable across Main Menu Mode Select (Row 2 6-pill bar), Lobby header, and Online Room for Deathmatch & Crown Rush (`GameModeConfig.cs`, `MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`, `OnlineProtocol.cs`).
  - Built a 7×7 (`58.8m × 58.8m`) tileable sky-workshop grid with 4 protected color-coded corner spawn pads (`(0,0)`, `(6,6)`, `(0,6)`, `(6,0)`), a playable starter cross + 3×3 central plaza (`17` solid tiles + `32` open sky slots), 2-step erase (removes prop first, then carves Void holes), auto-floor underlay when placing traps on empty sky, compact 32-bit cell wire packing, safe solid respawn sampling, and void-aware AI navigation (`IA.cs`).
- **Simultaneous Multi-Player Gamepad + Keyboard/Mouse Build Phase & 12 Build Pieces (`CreativeArenaController.cs`, `DerbyArenaManager.cs`, `TutorialWindow.cs`, `InitPlayerManager.cs`, `VehicleTriggerAndCollisionEvents.cs`, `PlayerVehicleScript.cs`, `SceneUIBeautifier.cs`, `OnlineMultiplayerManager.cs`)**:
  - Jumps straight into a **45-second** (or instant all-Ready) collaborative Build Phase where every active local human player (plus drop-in Gamepads up to P1–P4 simultaneously, Keyboard+Mouse on P1, and connected Online Clients via `MsgCreativeEdit` + `CreativeCellUpdate`/`CreativePhaseState`) drives their own color-coded 3D frame cursor + translucent rotatable 3D hologram ghost over the 7×7 grid (`[L-Stick/D-Pad]` Move with crisp hold-repeat, `[LB/RB]` Cycle 12 Pieces, `[A/Space]` Place, `[X/Del]` Erase, `[Y/R]` Rotate 90°, `[Start/Enter]` Ready, `[Select/F]` Random Chaos Preset).
  - Implemented all **12 live playable tiles & traps**: `SolidFloor`, `FallingTile` (staggered Warning -> Drop -> Rise cycle), `IceTile` (dynamic `0.48x` icy powerslide drift), `VolcanoGeyser` (erupting magma vent), `TurboPad` (rotatable directional Neon launch strip), `JumpPad`, `Bumper`, `ExplosiveBarrel` (respawning TNT station), `OilPuddle`, `WoodenWall` (rotatable Pirate railing barrier), **`FlushToilet`** (sculpted 3D porcelain cartoon Toilet with swirling turquoise water, animated golden flush lever, water splash fountain, synthesized flush/splash SFX & skyward launch!), and `ItemBoxSpawner` (respawning modifier boxes).
  - Seamlessly hides the Build HUD/grid, unfreezes all 4 cars cleanly on their corner pads, triggers the 3-2-1-GO countdown, and launches straight into Deathmatch/Crown Rush on the exact arena players built (`843/843` exact EN/CA parity).
- **Verification Results**:
  - Visually verified 3 unobstructed live Metal GPU captures (`01_mode_select_creative.png`, `02_creative_build_phase.png`, `03_creative_combat_phase.png`) confirming zero UI overlap, sculpted 3D Toilet & all traps, 4 live cars parked on corner spawns, and full 3-life transition into Combat.
  - Full EditMode: **`109/109` passed (`0` failures)** including `F246_CreativeArenaEngine_BlueprintPlacementEraseToiletOnlinePackAndAi_WorkCleanly`.
  - Full PlayMode: **`105/105` passed (`0` failures)** including `F246_CreativeArena_GamepadBuildsCustomTilesTrapsAndToilet_TransitionsToCombat` and `MemoryBudgetPlayModeTests` (`274 -> 274` materials, **`delta=0`**, `566.1 -> 566.1 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.


---

## Refinement F-248 (`feature/game-engagement`): Snappy 22s Arcade Creative Arena Controls, Auto-Dealing Hand & Color-Coded Gamepad Button Prompts
- **Snappy 22s Timer, Auto-Deal Hand & Smart Auto-Orientation (`CreativeArenaEngine.cs`, `CreativeArenaController.cs`)**:
  - Shortened Creative Build Phase from `45s` to **`22s`** (`CreativeArenaEngine.DefaultBuildDuration = 22.0f`) with faster cursor stepping (`0.16s` initial, `0.08s` hold-repeat).
  - Replaced manual 12-card left/right hunting with an effortless **3-button pure-arcade loop**: dropping with **`A`** (`Space`/Click) automatically deals a fresh piece into your hand (`PickNextArcadePiece`), tapping **`Y`** (`RB`/`LB`/`E`/`Q`/Scroll) swaps cleanly to the next piece, **`X`** erases, and **`START / B`** toggles Ready.
  - Added movement-driven **Smart Auto-Orientation** (`ComputeSmartAutoRotation`) so `TurboPad` aims along your last cursor step, `WoodenWall` aligns perpendicular to your path, and `FlushToilet` faces toward center automatically (no rotation button needed).
- **Crystal-Clear On-Screen Controls & Sleek Arcade Hand Cards (`CreativeArenaController.cs`, `en.json`, `ca.json`)**:
  - Replaced the 12-card bottom palette with big, readable **Arcade Player Hand Cards** (`CreativeHandBar`) showing each player's active piece badge, localized name, and clickable `NEXT` preview chip, plus live `P#: <PIECE>` floating text directly beneath each 3D cursor.
  - Added **5 chunky color-coded Gamepad Button Pills** (`[STICK] MOVE`, `[A] DROP (+NEW)`, `[Y / RB] SWAP PIECE`, `[X] ERASE`, `[START / B] READY!`) right above the hand cards (`849/849` EN/CA parity).
- **Verification Results**:
  - Visually verified updated live Metal GPU capture (`02_creative_build_phase.png`) confirming unobstructed 4-corner spawn framing, color-coded gamepad button pills, 22s timer, and sleek Player Hand Card.
  - Full EditMode: **`109/109` passed (`0` failures)**.
  - Full PlayMode: **`105/105` passed (`0` failures)** including F-248 `Y`-swap & `A`-auto-deal Gamepad assertions and `MemoryBudgetPlayModeTests` (`276 -> 276` materials, **`delta=0`**, `544.4 -> 544.4 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.


---

## Feature F-249 (`feature/game-engagement`): Absurd Comedy Arenas Pack (+2 Playable Arenas: Giant Frying Pan & Giant Pool Table — 11 Arenas Total)
- **Giant Frying Pan Arena (`ArenaMapType.FryingPanArena = 9` — `FRYING PAN` / `PAELLA GEGANT`, `AbsurdArenasBuilder.cs`, `PlayerVehicleScript.cs`)**:
  - Cast-iron sizzling skillet (`r = 35m`) hovering over a glowing blue/orange gas stove burner and checkered kitchen tablecloth, ringed by giant Salt & Pepper shakers, Ketchup & Mustard squeeze bottles, curved rim walls with 4 diagonal pour-spout drop-offs, and a drivable 22m cast-iron skillet handle bridge (`SkilletHandleBridge`).
  - Live comedy hazards (`FryingPanArenaBehaviour`): center **Giant Sunny-Side-Up Fried Egg Yolk Trampoline** (squash-and-stretch `BOING!` sky-launch), **3 sizzling melting Butter Pats** (`0.28x` super-slippery buttery powerslide drift in `PlayerVehicleScript.cs`), **4 exploding Giant Popcorn Kernels** (swell/shake warning -> fluffy white popcorn cloud blast), and a **Giant Stirring Wooden Chef's Spoon** sweeping around the skillet.
- **Giant Pool Table Arena (`ArenaMapType.PoolTableArena = 10` — `POOL TABLE` / `TAULA DE BILLAR`, `AbsurdArenasBuilder.cs`, `InitPlayerManager.cs`, `DerbyArenaManager.cs`)**:
  - Championship emerald-felt billiard table (`67.2m × 47.2m`) built from exact non-overlapping `Road` collider slabs framing **6 real open drop-off Billiard Pockets** (deep black pocket holes ringed by brass collars & hanging mesh nets), 6 mahogany & emerald bouncy cushion rails with brass sight dots, and giant blue chalk cubes.
  - Live comedy physics (`PoolTableArenaBehaviour`): **5 Giant Rolling 3D Numbered Billiard Balls** (Cue Ball, 8-Ball, #1, #2, #3) with real elastic ball-ball, ball-rail, ball-car collisions and pocket-drop respawns, PLUS a **34m Animated Giant Wooden Pool Cue** with glowing aiming laser that pulls back and smacks the Cue Ball & cars across the table every ~7.2s.
- **Symmetrical 6 + 6 Mode Select Grid & Full Wiring (`GameModeConfig.cs`, `OnlineProtocol.cs`, `MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`, `en.json`, `ca.json`)**:
  - Reflowed Mode Select into a symmetrical `6 + 6` pill bar (`182px` pills fitting all **11 Arenas + Random Map** cleanly with zero overlap), tucked `AI BOTS` cleanly into the upper-right header flanking `SELECT GAME MODE`, expanded Random Match to `25` combos (10 instant-play Arenas × 2 + 5 Circuits), wired Lobby & Online Room pills, and added EN/CA localization (`855/855` exact parity).
- **Verification Results**:
  - Visually verified all 3 unobstructed live Metal GPU renders (`01_frying_pan.png`, `02_pool_table.png`, `03_mode_select_11arenas.png`) with zero Z-fighting and zero UI overlap.
  - Full EditMode: **`109/109` passed (`0` failures)**.
  - Full PlayMode: **`105/105` passed (`0` failures)** including `MemoryBudgetPlayModeTests` (`275 -> 275` materials, **`delta=0`**, `541.4 -> 541.4 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.



---

## Feature F-250 & Fix F-251 (`feature/game-engagement`): Creative Custom Race Circuit (`CREATIVE CIRCUIT`) + Creative Arena Bottom-Player Camera Framing Fix
- **Creative Custom Race Circuit (`RaceMapType.CustomCircuit = 5` — `CREATIVE CIRCUIT` / `CIRCUIT CREATIU`, `CreativeRaceEngine.cs`, `CreativeRaceController.cs`, `RaceCircuitEngine.cs`, `RaceCircuitManager.cs`)**:
  - Added `RaceMapType.CustomCircuit = 5` selectable across Main Menu Mode Select (completing Row 1's 6-pill Race Circuit bar alongside `RANDOM MAP` in Row 2), Lobby header, Online Room, and `OnlineLobbyState` wire protocol (`GameModeConfig.cs`, `OnlineProtocol.cs`, `MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`, `en.json`/`ca.json` at `859/859` exact parity).
  - Built a deterministic 24-station × 3-lane (`72` track spots, safely clearing the Start/Finish F1 grid zone) spline-slot blueprint engine (`CreativeRaceEngine.cs`) and a pre-race **22-second** collaborative multi-gamepad arcade Build Phase controller (`CreativeRaceController.cs`): simultaneous P1–P4 Gamepad cursors + Keyboard/Mouse on P1 + Online sync (`OnlineMultiplayerManager.cs`), `[STICK/DPAD]` zip around track stations & lanes, `[A]` Drop (+auto-deals fresh piece!), `[Y/RB]` Swap piece, `[X]` Erase, `[START/B]` Ready, `[SELECT/F]` Randomize, with 5 chunky color-coded Gamepad Button Pills and Arcade Player Hand Cards.
  - Implemented all **10 live Race Mode track pieces & hazards** gated strictly on `RaceCircuitManager.HasRaceMatchStarted()`: `TurboStrip` (neon chevron launch), `JumpRamp` (skyward ramp), `IcePatch` (`0.48x` icy drift in `PlayerVehicleScript.cs`), `OilSlick`, `BumperPillar` (bouncy pinball pillar), `TntBarrel` (respawning TNT), `VolcanoVent` (cycling magma geyser), **`FlushToilet`** (sculpted 3D porcelain toilet with swirling water, animated gold lever, water fountain & splash/flush SFX), `ChicaneWall` (single-lane pirate barrier), and `ExtraItemBox` (respawning modifier boxes), seamlessly launching straight into the 3-lap Grand Prix race!
- **Creative Arena Bottom-Player Camera Framing Fix (F-251 — `CreativeArenaEngine.cs`)**:
  - Replaced Creative Arena's centroid-biased shallow Derby camera with a dedicated AABB-centered `CreativeArenaEngine.ComputeCombatCameraRig()` using true bounding-box midpoint + southward perspective-foreshortening compensation (`southBias = 2.0..5.4m`) and a clean steep `0.48` back-ratio (`height = 34..72m`), eliminating bottom-edge clipping of `P1` (SW) and `P4` (SE) in 2, 3, and 4-player matches.
- **Verification Results**:
  - Visually verified live Metal GPU renders of both Creative Race Circuit (`01_creative_race_build_ca.png`, `02_creative_race_live.png`) and Creative Arena post-F-251 (`02_creative_build_phase.png`, `03_creative_combat_phase.png`) confirming crisp framing and zero bottom clipping.
  - Full EditMode: **`110/110` passed (`0` failures)** including `F250_CreativeRaceEngine_BlueprintSpotPosesPackOnlineAndLocalization_WorkCleanly` and F-251 3D camera frustum projection checks for 3-player and 4-player corner spawns.
  - Full PlayMode: **`106/106` passed (`0` failures)** including `F250_CreativeRaceCircuit_GamepadBuildsTrapsAndToilet_TransitionsToRace` and `MemoryBudgetPlayModeTests` (`275 -> 275` materials, **`delta=0`**, `551.9 -> 551.9 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.



---

## Feature F-252, F-253 & Fixes F-254, F-255 (`feature/game-engagement`): Soccer Stadium & Nuclear Red-Phone Desk Derby Arenas (13 Arenas Total) + Vivid Lobby Trail/Neon/Color & Unobstructed 3D Spoilers
- **Soccer Stadium Derby Arena (`ArenaMapType.SoccerArena = 11` — `SOCCER STADIUM` / `CAMP DE FUTBOL`, `SoccerAndNukeArenasBuilder.cs`, `DerbyArenaManager.cs`, `InitPlayerManager.cs`)**:
  - 66m × 46m two-tone mowed emerald grass stadium pitch with crisp white chalk touchlines, center circle, penalty & 6-yard boxes, twin 3D tubular white football goals (West Blue / East Red glow strips + translucent nets), bouncy flank ad-boards with wide open midfield & corner cliff drop-offs, 4 animated corner flags, 4 flank sprint boost pads, 4 towering stadium floodlight masts, tiered colorful spectator grandstands, and a world-space animated Jumbotron.
  - Live comedy physics (`SoccerArenaBehaviour`): **Giant 6m Classic Black-and-White Pentagon Soccer Ball** with full 3D bounce arcs, spin, car kicks & rival impacts; blasting the ball into either goal triggers a massive Rocket-League-style **`GOOOOL!!`** confetti/spark explosion, flashing Jumbotron & **34m radial shockwave** sending nearby cars flying!
- **Nuclear Red-Phone War-Room Desk Arena (`ArenaMapType.NukeDeskArena = 12` — `NUKE DESK` / `DESPATX NUCLEAR`, `SoccerAndNukeArenasBuilder.cs`, `PlayerVehicleScript.cs`)**:
  - 68m × 48m polished mahogany presidential executive desk with brass trim, emerald stitched leather desk blotter, giant executive swivel chair, DEFCON radar wall, spinning World Globe, green Banker's Desk Lamp, Top-Secret dossier folder, brass nameplate, and a spilling Giant Ceramic Coffee Mug (`0.38x` slippery coffee slick in `PlayerVehicleScript.cs`), with 4 wide-open cliff drop-offs around the desk.
  - Live comedy physics (`NukeDeskArenaBehaviour`): **Giant Red Cold-War Hotline Phone & Glass-Domed Big Red Button** — ramming the phone leaps/shakes the ringing handset, spins twin corner DEFCON red alert sirens, plays synthesized klaxon audio, locks a glowing radioactive target reticle onto rivals, drops a **Giant Cartoon ACME Nuclear Missile** from the sky, and detonates a **Massive 3D Cartoon Mushroom Cloud** + `21.5m` nuclear shockwave sending cars flying off the desk!
- **Symmetrical 7 + 7 Mode Select Grid & Full Wiring (`GameModeConfig.cs`, `OnlineProtocol.cs`, `MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`, `en.json`/`ca.json` at `865/865` exact parity)**:
  - Reflowed Mode Select into a symmetrical `7 + 7` pill bar (`156px` pills fitting all **13 Arenas + Random Map** cleanly with zero overlap), expanded Random Match to `29` combos (`12` instant arenas × 2 + `5` circuits), and wired Lobby & Online Room pills.
- **Vivid Lobby Customization Showcase & Unobstructed 3D Garage Spoilers (F-254 & F-255 — `CarProgressionVisuals.cs`, `MotorBrawl_CarToonOutline.shader`, `PsxUglyAssetStyler.cs`, `GarageShowroom3D.cs`, `ProgressionHubUI.cs`)**:
  - Updated `CheckeredFlag` & `CarbonFiber` shaders so chosen Lobby car `COLOR` always pops vividly through patterned wraps.
  - Upgraded Lobby `TRAIL` showcase emitter (`localRotation` angled cleanly past rear flank + vivid non-additive alpha particles + instant 24-particle showcase burst on swap) so every Trail change is unmistakably visible in the Lobby bay.
  - Added a crisp shared zero-leak **3D Glowing Neon Tube Ring (`MB_UnderglowRing`)** around all 4 tires alongside widened floor halos so every `NEON` color & Chroma Rainbow shines unmistakably against any Lobby backdrop.
  - Removed the hardcoded rusty `PsxSpoiler*` wing from `PsxUglyAssetStyler.BuildJunkerDetailsUnder` (preserving `MB_PsxJunkerDetails` CB whip antenna & upturned exhausts), lifted & scaled all 7 sculpted Garage Spoilers cleanly onto the rear trunk deck (`ComputeTrunkMountLocalPosition`), and auto-swung the 3D Garage Showroom to rear-3/4 view when opening the `Spoilers` or `Trails` tabs.
- **Verification Results**:
  - Visually verified 4 live Metal GPU captures (`01_soccer_stadium.png`, `02_nuke_desk.png`, `03_mode_select_13arenas.png`, `04_garage_spoiler_neon_trail.png`) plus Lobby bay showcase confirming zero Z-fighting, unobstructed GT Wing spoiler, blazing flame/lightning trails, and crisp 3D glowing neon ring.
  - Full EditMode: **`110/110` passed (`0` failures)**.
  - Full PlayMode: **`106/106` passed (`0` failures)** including `MemoryBudgetPlayModeTests` (`278 -> 278` materials, **`delta=0`**, `551.0 -> 551.0 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.



---

## Feature F-256 & Fixes F-257, F-258 (`feature/game-engagement`): Absurd Comedy Pirate Galleon Overhaul + 3D Tournament Podium Custom Skins & Clean Red Carpet + Sleek Underbody Lobby Neon Ring
- **Absurd Comedy Pirate Galleon Overhaul (F-256 — `NewArenasBuilder.cs`, `PlayerVehicleScript.cs`, `GameEngagementPlayModeTests.cs`)**:
  - Overhauled `ArenaMapType.PirateArena` (`PIRATE GALLEON` / `VAIXELL PIRATA`) with `PirateComedyArenaBehaviour` packing live hilarious deck hazards:
    - **Giant Googly-Eyed Purple Kraken** wearing a tiny Pirate Captain Hat rising behind the stern rim, slamming **3 Giant Suction-Cup Tentacles** onto glowing deck warning lanes to launch cars skyward (`KrakenSlamClip` synthesized & tracked in `ownedAssets`).
    - **4 Goofy Broadside Pirate Cannons** firing **Giant Bouncing Yellow Rubber Duckies** wearing pirate eyepatches across the deck with synthesized squeak-honk audio (`DuckySqueakClip`) and bouncy knockback.
    - **Center Jack-in-the-Box Exploding Giant Treasure Chest** popping open its lid, erupting 48 golden doubloon sparks, and launching nearby cars skyward.
    - **2 Tipped-Over Spilled Rum Barrels** (`PirateComedyArenaBehaviour.IsPointOnSpilledRum`) pouring amber rum puddles triggering `0.26x` tipsy-drunk rum drift in `PlayerVehicleScript.cs`.
    - **Giant Flapping Cartoon Pirate Parrot** on the port rim, **Circling Giant Shark Fin** orbiting the hull, and **3 Oversized Floating Sea Rubber Duckies**.
- **3D Tournament Podium Custom Skins & Glitch-Free Red Carpet (F-257 — `TournamentPodiumCeremony.cs`)**:
  - Switched `FrontCarpet`, `FrontCarpetTrimN/S`, `TopCarpet`, `goldTrimMat`, and `navyTrimMat` from PS1-jittering `CarToonOutline` to clean `Universal Render Pipeline/Lit` (`CreateLitMaterial`) with crisp raised Y clearance (`FrontCarpet y=0.055f, h=0.09f`; `TopCarpet y=h+0.045f, h=0.07f`) and `ShadowCastingMode.Off`, eliminating all red-carpet Z-fighting & diagonal glitch tearing.
  - Applied full `CarProgressionVisuals.ApplyFullLoadout(...)` inside `TryBuildPristinePrefabCarVisual` for Online slots AND offline human/P1 slots (`!entry.IsCpu || slotIdx == 0`) so Tournament Podium cars show their exact custom Garage Paint Finish/Skin, 3D Wheel Rims, 3D Spoiler, Exhaust Trail & Underbody Neon.
- **Sleek Underbody Lobby Neon Ring Fix (F-258 — `CarProgressionVisuals.cs`)**:
  - Shrunk oversized golden hula-hoop `MB_UnderglowRing` (`radius 1.82 -> 1.18`, `tube 0.13 -> 0.065`, tight chassis scale `(0.84, 0.50, 1.30)` at `y=-0.32f`) and tightened Lobby glow halo (`2.95 × 4.25`, `additive: false`) so underbody neon hugs sleekly underneath each car footprint with zero overflow into neighboring Lobby bays.
- **Verification Results**:
  - Visually verified live Metal GPU renders (`01_pirate_galleon_absurd.png`, `02_tournament_podium_ca.png`, `03_lobby_neon_fixed.png`) confirming hilarious Pirate Galleon mechanics, razor-sharp glitch-free red carpet on the 3D Tournament Podium, and sleek tucked-in Lobby neon ring.
  - Full EditMode: **`110/110` passed (`0` failures)**.
  - Full PlayMode: **`106/106` passed (`0` failures)** including F-256 Kraken/Chest/Parrot/Rum/Rubber-Ducky assertions, `4/4` `TournamentPlayModeTests`, and `MemoryBudgetPlayModeTests` (`278 -> 278` materials, **`delta=0`**, `543.7 -> 543.7 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.



---

## Feature F-259 (`feature/game-engagement`): Absurd Obstacle-Course Race Circuits Overhaul + 3 Brand-New Absurd Comedy Circuits (`WIPEOUT CARNIVAL`, `KITCHEN CHAOS`, `PINBALL MADNESS` — 9 Circuits Total)
- **Preserved First 2 Classic Circuits + Unified Zero-Leak Obstacle Course Engine (`RaceObstacleCourseBehaviour.cs`, `PlayerVehicleScript.cs`)**:
  - Kept the first 2 Race circuits (**`Coastal Circuit`** and **`Construction Yard`**) 100% pure normal races (`RaceObstacleCourseBehaviour.ActiveInstance == null`).
  - Built modular zero-leak `RaceObstacleCourseBehaviour` supporting 9 trolling live physics hazard archetypes strictly gated on `RaceCircuitManager.HasRaceMatchStarted()` (so 3-2-1 starting grids stay undisturbed) with 4 synthesized comedy `AudioClip`s tracked in `ownedAssets`: against-traffic rolling hazards, rotating sweepers, spring-loaded boxing-glove puncher walls, cycling pop-up launchers, bouncy squash-and-stretch bumpers, slapping mechanical pinball flippers, respawning ACME TNT crates, angled troll turbo-trap strips, and low-grip slippery zones (`IsPointOnSlipperyHazard` wired into `PlayerVehicleScript.cs`).
- **Converted Existing Circuits 3–5 into Comedic Obstacle Gauntlets (`NewRaceCircuitsBuilder.cs`)**:
  - **`Desert Canyon`**: 4 giant rolling Indiana-Jones sandstone boulders, 4 rotating western cactus sweepers, 6 pulsing ACME TNT explosive crates, 4 desert sand-geyser launchers, and 3 canyon tar oil slicks (`0.24x` grip).
  - **`Alpine Snow Pass`**: 4 giant rolling avalanche snowballs, 4 frozen-log ski sweepers, 6 bouncy carrot-nose cartoon snowmen bumpers, 5 mirror black-ice sheets (`0.20x` drift), and 4 erupting cryo-geysers.
  - **`Neon Speedway`**: 4 sweeping synthwave laser-wiper gates, 5 hydraulic pop-up cyber-pistons, 8 neon pinball bumper chicanes, and 5 angled troll turbo-trap launch strips.
- **3 Brand-New Completely Absurd Comedy Race Circuits (`AbsurdRaceCircuitsBuilder.cs`, `RaceCircuitEngine.cs`, `RaceCircuitManager.cs`)**:
  - **`Wipeout Carnival` (`RaceMapType.WipeoutCircuit = 6`, `433.1m`, `minEdgeDot = +0.993`)**: Yellow inflatable pool-arena track with 8 bobbing Big Red Bouncy Balls, 6 rotating red foam Wipeout Sweeper arms, 7 spring-loaded red Boxing-Glove Puncher Walls, 4 trampoline launch pads, floating carnival tents & pool rings.
  - **`Kitchen Chaos` (`RaceMapType.KitchenCircuit = 7`, `415.7m`, `minEdgeDot = +0.989`)**: Giant red-and-white checkered tablecloth kitchen counter with 4 giant rolling wooden rolling pins, 4 bouncing Swiss cheese wheels, 6 chrome pop-up toaster traps blasting toast & cars skyward (`DING!`), 7 sizzling melting butter slip pads (`0.22x` drift), and towering ketchup/mustard bottles.
  - **`Pinball Madness` (`RaceMapType.PinballCircuit = 8`, `443.8m`, `minEdgeDot = +0.999`)**: Glowing neon arcade pinball playfield & towering North backglass marquee with 14 flashing mushroom pop bumpers, 6 giant slapping mechanical pinball flippers, 4 roaming chrome steel pinballs, and 5 super-kicker launch strips.
- **Symmetrical 5 + 5 Race Mode Select Grid, Protocol, Random & EN/CA Parity (`GameModeConfig.cs`, `OnlineProtocol.cs`, `TournamentEngine.cs`, `MainMenuModeSelectorUI.cs`, `OnlineMenuUI.cs`, `en.json`/`ca.json`)**:
  - Centered a symmetrical `5 + 5` Race Mode map bar in Mode Select (5 original circuits on Row 1 + 3 new absurd circuits, `CREATIVE CIRCUIT`, and `RANDOM MAP` on Row 2) while preserving the exact `7 + 7` Arena Mode grid.
  - Expanded Random Match to `32` combos (`12` DM + `12` CR + `8` instant Race circuits), updated Online Lobby wire clamping (`0..8`), and added EN/CA localization (`871/871` exact parity).
- **Verification Results**:
  - Visually verified all 7 live Metal GPU renders (`01_modeselect_race_5x5_ca.png` through `07_neon_obstacles.png`) confirming clean 5+5 Catalan Mode Select UI, opening-straight comedy hazards, and zero Z-fighting.
  - Full EditMode: **`110/110` passed (`0` failures)** verifying smooth non-pinching splines (`minEdgeDot > 0.98`) across all new circuits, `32` Random Match combos, `8` instant Race Random Map rolls, and EN/CA parity.
  - Full PlayMode: **`106/106` passed (`0` failures)** verifying `CoastalCircuit` stays hazard-free, all 6 obstacle/absurd Race circuits spawn `>= 12` live hazards, and `MemoryBudgetPlayModeTests` (`276 -> 276` materials, **`delta=0`**, `540.3 -> 540.3 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.



---

## Balance F-261 & Visual Fix F-262 (`feature/game-engagement`): Wide 22.4m Playable Obstacle-Course Race Circuits + Removed 3D Underbody Neon Ring
- **Wide Super-Highway Obstacle Circuits & Fun Playable Hazard Balance (F-261 — `RaceCircuitEngine.cs`, `RaceObstacleCourseBehaviour.cs`, `NewRaceCircuitsBuilder.cs`, `AbsurdRaceCircuitsBuilder.cs`, `GameEngagementEditModeTests.cs`, `GameEngagementPlayModeTests.cs`)**:
  - Widened all 6 obstacle-course Race circuits (`Desert Canyon`, `Alpine Snow Pass`, `Neon Speedway`, `Wipeout Carnival`, `Kitchen Chaos`, `Pinball Madness`) by **+51%** (`14.8m -> 22.4m`, `ObstacleTrackHalfWidth = 11.2f`, `ObstacleCheckpointTriggerRadius = 15.2f`) with re-smoothed sweeping splines (`minEdgeDot >= +0.984`, `minClearance >= 44.9m`), while keeping `Coastal Circuit`, `Construction Yard`, and `Custom Circuit` untouched at `14.8m`.
  - Cut obstacle count by ~60% down to **9–10 iconic, well-spaced hazards per lap** (always leaving `12–17m` of open racing lane around every obstacle) and softened knockback (`13–15 m/s` playful bonks, `0.18–0.24s` stun, `0.85–1.25s` per-car invulnerability cooldown, controllable `0.40–0.42x` slip zones) so obstacle races feel hilarious and genuinely fun to dodge and overtake.
- **Removed 3D Underbody Neon Ring (F-262 — `CarProgressionVisuals.cs`)**:
  - Removed creation and display of the 3D tube mesh `MB_UnderglowRing` beneath the car chassis, leaving only the clean smooth ground underglow floor halos (`MB_UnderglowOuter` / `MB_UnderglowInner`).
- **Verification Results**:
  - Visually verified live Metal GPU renders of the widened `22.4m` Wipeout, Kitchen, and Pinball circuits confirming huge open passing lanes and zero Z-fighting.
  - Full EditMode: **`110/110` passed (`0` failures)**.
  - Full PlayMode: **`106/106` passed (`0` failures)** including F-261 uncluttered hazard count (`8..12`) & Alpine track-clearance checks and `MemoryBudgetPlayModeTests` (`274 -> 274` materials, **`delta=0`**, `574.5 -> 574.5 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.



---

## Balance & Visual Refinements F-263, F-264, F-265 (`feature/game-engagement`): Disable Neon Speedway & Kitchen Chaos Race Maps + Clean, Calmer Pirate Galleon Derby Arena
- **Disable Neon Speedway & Kitchen Chaos Race Maps (F-263 — `GameModeConfig.cs`, `MainMenuModeSelectorUI.cs`, `TournamentEngine.cs`, `GameEngagementEditModeTests.cs`, `GameEngagementPlayModeTests.cs`)**:
  - Added `GameModeConfig.IsRaceMapSelectable(RaceMapType)` + `SelectableRaceMaps` skipping `RaceMapType.NeonCircuit` and `RaceMapType.KitchenCircuit` across Mode Select (clean centered symmetrical `4 + 4` Race map grid: Coastal, Construction, Desert, Snow on Row 1; Wipeout, Pinball, Creative Circuit, Random Map on Row 2), Lobby/Online map cycling, Race Random Map (`6` active instant circuits), Random Match (`30` combos), Tournament Race Cup (`WipeoutCircuit` replacing `NeonCircuit`), and saved `PlayerPrefs` fallback.
- **Remove Purple Kraken & Reduce Pirate Galleon Derby Chaos (F-264 & F-265 — `NewArenasBuilder.cs`, `PlayerVehicleScript.cs`)**:
  - Completely removed the giant purple Kraken head and its 3 slamming purple tentacles from `BuildPirateGalleonArena` (keeping the rubber-ducky cannons, center treasure chest, spilled rum barrels, giant flapping parrot, circling shark fin, and floating sea duckies).
  - Toned down Pirate Galleon Derby chaos for smooth, enjoyable driving: slower rubber-ducky cannon cadence (`4.4s -> 7.8s`, initial delay `2.2s -> 4.5s`), softer ducky knockback (`20.5 -> 13.0 m/s`, up `9.5 -> 6.0 m/s`, stun `0.28 -> 0.16s`, hit cooldown `0.55 -> 1.10s`), calmer Treasure Chest pops (cooldown `3.4s -> 7.5s`, blast radius `11.5m -> 7.8m`, softer `13.5 m/s` pop), and compact milder spilled-rum puddles (`RumPuddleRadius 5.2 -> 3.6`, slip grip `0.26x -> 0.52x`).
- **Verification Results**:
  - Full EditMode: **`110/110` passed (`0` failures)** including F-263 disabled-map & cycling checks.
  - Full PlayMode: **`106/106` passed (`0` failures)** including F-264 `GiantPirateKraken == null` assertion and `MemoryBudgetPlayModeTests` (`274 -> 274` materials, **`delta=0`**, `551.8 -> 551.8 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.



---

## Fix F-266 & Visual Refinement F-267 (`feature/game-engagement`): Lobby Gamepad Controls & Local Multiplayer Overhaul + Pirate Galleon Parrot Removal
- **Lobby Gamepad Controls & Full Local Multiplayer Overhaul (F-266 — `DoneButtonScript.cs`, `BackButtonScript.cs`, `InputSystem.cs`, `PlayerInputs.cs`, `InactiveScreensManager.cs`, `DoneButtonManager.cs`, `PlayersManager.cs`, `ChangeColor.cs`, `HatPickerLobbyUI.cs`, `SceneUIBeautifier.cs`, `PlayersHUDManager.cs`, `InitPlayerManager.cs`, `DerbyArenaManager.cs`, `RaceCircuitManager.cs`, `CrownRushManager.cs`, `HotPotatoManager.cs`, `CameraNavFollowScript.cs`, `InGameMenu.cs`, `FinishRoundMenu.cs`, `MainMenuModeSelectorUI.cs`)**:
  - **Fixed Gamepad `A` Auto-Pressing Start (`DoneButtonScript.cs`)**: Gamepad Ready toggle now triggers strictly on rising-edge `Start` (`<Gamepad>/start`), never on `A` / `buttonSouth` (`MenuAccept`), with release-arming (`ActivateForPlayer`) + `0.18s` activation debounce so pressing `Start` or `A` to join a bay never auto-readies the player; displays localized `READY!` / `PRESS START` states and locks bay customization once Ready.
  - **Fixed Gamepad `Start` Returning to Menu & Smart Per-Controller `B` (`BackButtonScript.cs`, `SceneUIBeautifier.cs`, `HatPickerLobbyUI.cs`, `MainMenuModeSelectorUI.cs`)**: Disabled `Navigation.Mode.None` across all Lobby `Selectable`s (including `Back Button`, `DoneBttn`, color/hat/trail/neon arrows) and cleared EventSystem selection; replaced legacy `Input.GetKeyDown(KeyCode.Escape)` with physical `Keyboard.current.escapeKey` and explicitly blocked Return-to-Menu whenever any gamepad presses `Start`; pressing `B` (`buttonEast`) on a joined controller now un-readies that player first, drops P2–P4 out of their bay cleanly without kicking P1 to Menu, and returns to Menu cleanly only from an un-readied P1 or empty Lobby.
  - **Hardened 2–4 Player Local Multiplayer Lifecycle (`InputSystem.cs`, `PlayerInputs.cs`, `InactiveScreensManager.cs`, `DoneButtonManager.cs`, `PlayersManager.cs`, `ChangeColor.cs`, arena managers)**:
    - Eliminated phantom Keyboard P2 spawns when clicking Lobby UI controls (mouse join now binds strictly via clicking an unoccupied bay overlay; keyboard join requires intentional gameplay keys; modal/mode-bar overlays block background bay joins; scene-entry held buttons wait for release).
    - Added per-device direct Gamepad menu polling with a `0.58` stick deadzone + Arrow/WASD keyboard parity, live Lobby disconnect cleanup, race-free `InactiveScreensManager` join-in-flight tracking + `DropOutSlot` with clean re-join, scene-handle-scoped `ChangeColor` pool reset + mouse arrow support for all joined bays, and `PlayersManager` duplicate prevention on direct `SceneManager.LoadScene` returns (clearing saved `PlayerInputData` prefs on Menu exit).
    - Updated `DoneButtonManager`, `PlayersManager`, `PlayersHUDManager`, `InitPlayerManager`, `DerbyArenaManager`, `RaceCircuitManager`, `CrownRushManager`, `HotPotatoManager`, `CameraNavFollowScript`, and `InGameMenu` to respect actual joined human/AI slots (including non-contiguous bays after dropout) and multi-player pause handling.
- **Removed Giant Pirate Parrot from Pirate Galleon Arena (F-267 — `NewArenasBuilder.cs`)**:
  - Removed `GiantPirateParrot` geometry, unused parrot materials, and `ParrotPivot`/`ParrotWingL`/`ParrotWingR` wiring from `BuildPirateGalleonArena`.
- **Verification Results**:
  - Full EditMode: **`110/110` passed (`0` failures)**.
  - Full PlayMode: **`107/107` passed (`0` failures)** including new `F266_LobbyGamepadControls_AndLocalMultiplayer_WorkCleanly` (verifying `Navigation.Mode.None`, `A` never triggers Ready, `Start` never goes back and toggles Ready cleanly, `B` un-readies and drops P2 cleanly with re-join + distinct colors, and zero duplicate `PlayersManager`), `F267` `GiantPirateParrot == null` assertion, and `MemoryBudgetPlayModeTests` (`277 -> 277` materials, **`delta=0`**, `580.5 -> 580.6 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.



---

## Fix F-268 (`feature/game-engagement`): Local Multiplayer & Controller Audit Follow-Up (13 Verified Faults)
- **Lobby & Non-Contiguous Local Bay Fixes (`DoneButtonScript.cs`, `TournamentBootstrap.cs`, `PlayerInputs.cs`, `CrownRushEngine.cs`, `CrownRushManager.cs`, `HatPickerLobbyUI.cs`)**:
  - Latched `startPressed` / `_waitReadyRelease` across overlay/Mode-Bar close in `DoneButtonScript` so closing the Lobby top Mode Bar with `Start` (or modals with `Enter`/`Space`) never leaks into `SetReady()`.
  - Updated `TournamentBootstrap.CaptureRosterAndStartTournament` to use `pm.IsSlotActiveForCurrentSession(i)` so non-contiguous local bays (e.g. P1 + P3 after P2 drops out) preserve P3 and never spawn a phantom P2.
  - Restored each bay's saved `PlayerInputData{id}` binding before the sequential join gate (while preserving lower-slot priority on stale duplicate prefs) so returning to Lobby after a non-contiguous match restores P3 straight back into Bay 3.
  - Added optional `activeSlots` bitmask to `CrownRushEngine.Initialize(...)` and skipped inactive slots in standings/win-checks and `CrownRushManager.BuildHud()` so non-contiguous bays never render a phantom `P2` card.
  - Set `interactable = joined` and `blocksRaycasts = joined` on unjoined Lobby bay cosmetic/color/done `CanvasGroup`s so clicks pass through to the dark join overlay.
- **Controller Lifecycle, macOS Bridge & Pause Fixes (`PlayerInputs.cs`, `MotorBrawlGCBridge.m`, `libMotorBrawlGCBridge.dylib`, `MacOSGameControllerBridge.cs`, `InGameMenu.cs`, `SettingsMenuScript.cs`)**:
  - Added mid-match gamepad reconnect recovery in `PlayerInputs` (and `onDeviceChange` refresh in `MONO` mode) so unplugging & reconnecting a controller mid-match automatically rebinds its car.
  - Upgraded `MotorBrawlGCBridge.m` (rebuilt universal `arm64 + x86_64` `libMotorBrawlGCBridge.dylib`) & `MacOSGameControllerBridge.cs` to track each `GCController` by stable native pointer ID and match native Unity Gamepads by controller family/name, eliminating player-swap on unplug and DualSense+Xbox duplication.
  - Released exclusive Pause/Settings managing-device lock when that controller disconnects (preventing `Time.timeScale = 0` soft-locks) and allowed `Start` to close in-game Settings.
- **Mixed Creative, SCRAP Results, Race Camera & CPU Labels (`CreativeArenaController.cs`, `CreativeRaceController.cs`, `ScrapGameManager.cs`, `ScrapResultUI.cs`, `RaceCircuitEngine.cs`, `OverheadPlayerTagHUD.cs`, `CrownRushManager.cs`)**:
  - Fixed mixed Keyboard + Gamepad local cursor assignment in Creative Arena and Creative Circuit (`acceptKbMouse` & no fallback gamepad stealing for keyboard-bound slots).
  - Fixed SCRAP Results `PLAY AGAIN` (reloads Arena / `HostStartMatch`) vs `BACK TO LOBBY` (returns to Lobby without disconnecting Online rooms or wiping local bindings), and blocked Pause/Result dual-input overlap (`InGameMenu.IsPauseOpenStatic`).
  - Updated `RaceCircuitEngine.ComputeRaceCameraRig` so 2+ human multiplayer frames all human racers + nearby rivals within 45m (preventing a lagging CPU bot from zooming human friends out to 128m, while preserving F-047 1P framing).
  - Labeled AI bots `"CPU"` on `OverheadPlayerTagHUD` chevrons and Crown Rush scoreboard badges across all non-Road modes.
- **Verification Results**:
  - Full EditMode: **`111/111` passed (`0` failures)** (added `F268_CrownRushActiveSlotMask_AndMultiHumanRaceCamera_WorkCleanly`).
  - Full PlayMode: **`108/108` passed (`0` failures)** (added `F268_LocalMultiplayerAuditFixes_WorkEndToEnd`; `MemoryBudgetPlayModeTests` `275 -> 275` materials, **`delta=0`**, `549.3 -> 549.3 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.

---

## Fix F-269 (`feature/game-engagement`): Online Multiplayer Audit Follow-Up (8 Verified Faults)
- **Online AI Bots & Host Fallback Drift (`PlayersManager.cs`, `OnlineMatchSync.cs`)**:
  - Updated `PlayersManager.IsSlotActiveForCurrentSession(int slotIdx)` during Online sessions to check the actual enabled slot root (`activeSelf`, matching `PlayersHUDManager` and `OnlineMultiplayerManager.TransitionToOnlineArenaCoroutine`) so Online AI bots are properly initialized, spawned on arena/circuit grids, tracked in Race/Crown Rush standings, and bound in SCRAP.
  - Updated `OnlineMatchSync.FeedHostFallbackControlsIfNeeded()` to capture `out bool drift` and write `inputs.parsecP.drift = drift` (fixing SCRAP Turbo and drift self-righting when Host launches from the Online modal without joining Lobby Bay 1), lazily re-acquire `_playersManager` if null, and poll all connected gamepads in `ReadLocalControls()`.
- **Online SCRAP Client Shop, Vote, Results & Progression (`ScrapShopUI.cs`, `ScrapVoteUI.cs`, `ScrapNetSync.cs`, `MatchEngagementTracker.cs`, `ScrapResultUI.cs`)**:
  - Enabled pointer `Button`s on the local Online Client's own shop bay and voter slot (instead of hardcoded Bay 0 / Voter 0) and added direct local Keyboard + Gamepad navigation in `ScrapShopUI` and `ScrapVoteUI` for Online Clients (and unjoined Online Hosts).
  - Packed final `TotalKills` and `TotalScrapEarned` into `ScrapStatePacket.ObjectiveProgressA/B` during `Victory`/`Defeat` (preserving exact `80`-byte packet size), passed them into Client `ScrapResultUI.Show(...)`, added `MatchEngagementTracker.RecordClientScrapOutcome(...)` so Online Clients earn Career XP/Coins/Mastery & see the Post-Match Progression banner, and labeled Client Result buttons `"WAITING FOR HOST..."` / `"HOST CONTROLS LOBBY"` without hiding the Result modal on press.
- **Online Menu Gamepad Navigation, Online Tournament Disconnects & Online Creative Build Phase (`OnlineMenuUI.cs`, `TournamentEngine.cs`, `OnlineMultiplayerManager.cs`, `OnlineMatchSync.cs`, `TutorialWindow.cs`, `InGameMenu.cs`, `CreativeArenaController.cs`, `CreativeRaceController.cs`)**:
  - Bound Lobby gamepad `X` / Square (`buttonWest`) to open `OnlineMenuUI` when safe (no active modal/Mode Bar, no match launching, no player Ready) and added full D-pad/Left-Stick/`A` focus cursor navigation with visual highlight across `_browserPanel` and `_lobbyPanel` buttons (plus Client `Start` Ready toggle).
  - Added `TournamentEngine.SetSlotCpu(int slotIndex, bool isCpu)` and called it + `HostBroadcastTournamentState(...)` inside `OnlineMultiplayerManager.HandOverDisconnectedSlotToCpu()` so a Client who disconnects mid-Round 1 stays CPU-driven across Rounds 2..N.
  - Updated `OnlineMatchSync.Start()` to call `TutorialWindow.DeferForCreativeBuildPhase()` instead of `DismissNow()` on Creative Arena and Creative Circuit (with order-safety guard in `TutorialWindow.Start()`), blocked `InGameMenu` Pause during Creative Build Phase, and guarded Creative Arena/Race cursor & mouse input behind `!InGameMenu.IsPauseOpenStatic`.
- **Verification Results**:
  - Full EditMode: **`112/112` passed (`0` failures)** (added `F269_TournamentSetSlotCpu_AndScrapResultStatsZeroBloat_WorkCleanly`).
  - Full PlayMode: **`109/109` passed (`0` failures)** (added `F269_OnlineAuditFixes_BotsCreativePauseMenuDriftAndTournament_WorkEndToEnd`; `MemoryBudgetPlayModeTests` `277 -> 277` materials, **`delta=0`**, `549.5 -> 549.5 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.

---

## Fix F-270 (`feature/game-engagement`): Lobby Gamepad Deduplication & Top Mode Bar Navigation Fix
- **Eliminated Single-Controller Double-Player Activation (`MacOSGameControllerBridge.cs`, `InputSystem.cs`, `MenuFunctions.cs`)**:
  - Added deterministic `MacOSGameControllerBridge.ComputeBridgedIds(...)` enforcing the hard physical cap `nativeCount + bridgedCount <= gcCount`, waiting 2 frames after startup for Unity's native IOHIDManager to enumerate first, and immediately pruning any bridged device whose physical controller is already natively enumerated (eliminating macOS `1 physical controller -> 2 Unity Gamepads` duplicates while keeping stable pointer IDs for multi-Xbox unplug safety).
  - Hardened `InputSystem.GetActiveControllerData(...)` cross-platform (macOS + Windows): removed analog `rightTrigger` from `IsIntentionalGamepadJoinPressed` (join strictly via `Start` or `A`/`buttonSouth`), enforced at most 1 bay join per frame (`_lastSlotJoinFrame`), added simultaneous mirror-join suppression + 3-frame solo-hold independence verification (`_blockedUntilReleaseIds` / `_suspectedMirrorOf`) so duplicated XInput+HID / DS4Windows / Steam Input / macOS devices or mirrored Keyboard `Enter`/`Space` presses can never spawn a phantom Player 2, while genuinely separate 2nd–4th controllers join cleanly.
  - Cleared stale `PlayerInputData0..3` bindings in `MenuFunctions.LaunchSelectedModeToLobby()` so every fresh Main Menu -> Lobby visit starts completely clean.
- **Restored Intuitive Gamepad Control of the Lobby Top Mode Bar (`MainMenuModeSelectorUI.cs`, `HatPickerLobbyUI.cs`, `en.json`, `ca.json`)**:
  - Added `0.22s` focus-toggle debounce so duplicate or bouncy presses never open and immediately close the top Mode/Map/AI ribbon.
  - Made the top Mode/Map/AI bar effortlessly reachable from ANY controller via **`LB` / `RB`**, **`Select` / `View` / `Tab`**, **`Up` from Bay 1's top `COLOR` row**, or **`Up`** when no players have joined yet; once focused, **`Left`/`Right`** selects Mode/Map/AI/(Goal/Rounds), **`A`/`RB`/`LB`/`Up`** cycles the option, and **`Down`/`B`/`Select`/`Start`** returns smoothly to the car bays without auto-readying or stepping rows.
  - Added high-contrast border highlighting (white border on gold pills, gold border on colored pills) and a compact localized bottom hint pill (`LobbyModeGamepadHint`, `873/873` EN/CA parity) anchored beneath the top bar.
- **Verification Results**:
  - Full EditMode: **`112/112` passed (`0` failures)** (including `873/873` EN/CA localization parity).
  - Full PlayMode: **`110/110` passed (`0` failures)** (added `F270_LobbyGamepad_NoDuplicateTwoPlayerJoin_AndTopModeBarWorksCleanly`; `MemoryBudgetPlayModeTests` `276 -> 276` materials, **`delta=0`**, `532.6 -> 532.6 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.

---

## Fix F-271 (`feature/game-engagement`): Race Mode Arcade Thrill & Zero-Frustration Overhaul
- **Mario-Kart / Burnout Arcade Racing Mechanics (`RaceCircuitEngine.cs`, `PlayerVehicleScript.cs`, `RaceCircuitManager.cs`, `VehicleTriggerAndCollisionEvents.cs`)**:
  - Added a **3-tier Drift Mini-Turbo** (`Blue` -> `Gold` -> `Magenta` wheel sparks while drifting around corners, releasing into escalating forward speed bursts `31 / 36 / 41 m/s` with `1.65x` faster charge across ice/slippery zones so sliding feels thrilling and rewarding!).
  - Added **Slipstream Drafting** behind leading rivals (visual wind sparks + `SLIPSTREAM!` slingshot speed burst for clean overtakes), **Airtime Landing Boost** (`AIRTIME BOOST!` after super-jumps), **Final Lap Fever** (`1.08x` top speed & dramatic `FINAL LAP FEVER!!` banner on Lap 3), **Rolling-Start Respawn** (`19.5 m/s` instant forward launch with golden sparks instead of dead-stop `0` after falls), **faster Item Box respawn** (`5.5s -> 3.2s`), and Race outer-curb forgiving grip assist (normal driving only; rival Smash items still ring-out cleanly).
- **Zero-Frustration Risk-Reward Obstacle Courses (`RaceObstacleCourseBehaviour.cs`, `NewRaceCircuitsBuilder.cs`, `AbsurdRaceCircuitsBuilder.cs`, `en.json`, `ca.json`)**:
  - Removed all frustrating full-stop control-lock stuns (`0s` stun on obstacle contacts) and routed blocking hits through `RaceCircuitEngine.ComputeRiskRewardObstacleVelocity`, preserving `>= 76%` forward momentum and redirecting outer-curb knocks safely inward toward the track centerline.
  - Turned track props into fun risk-reward speed toys: **Bumpers / Big Red Balls / Snowmen** grant forward **`PINBALL BOOST!`**, **Trampolines & Geysers** launch sweeping forward super-jump arcs into **`AIRTIME BOOST!`**, **Pinball Flippers** fire **`FLIPPER SHOT!`** forward volleys, **ACME TNT Crates** reward the driver who triggers them with **`BOOM BOOST!`** while launching rivals within `13m` sky-high, **Turbo Strips** fire `38 m/s` **`TURBO PAD!`**, and slip zones are softened to controllable `0.58x` drift-boosting grip.
  - Added glowing Super-Boost Strips across `DesertCanyon`, `SnowCircuit`, `WipeoutCircuit`, and `PinballCircuit` (all keeping `<= 12` hazards per lap), plus `10` new localized EN/CA Race arcade callout keys (`883/883` parity).
- **Verification Results**:
  - Full EditMode: **`113/113` passed (`0` failures)** (added `F271_RaceArcadeThrill_DriftTurboSlipstreamAndInwardSafeObstacles_WorkCleanly`; `883/883` EN/CA parity).
  - Full PlayMode: **`110/110` passed (`0` failures)** (`MemoryBudgetPlayModeTests` `275 -> 275` materials, **`delta=0`**, `542.4 -> 542.4 MB`).
  - macOS Universal build (`BuildScript.BuildMacOS`): **Succeeded (`0` errors)**.
