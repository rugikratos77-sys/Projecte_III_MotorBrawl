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
