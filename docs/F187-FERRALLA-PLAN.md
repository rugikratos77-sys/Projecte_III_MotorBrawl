# F-187: FERRALLA / SCRAP. Architecture and playable-milestone plan

Co-op PvE wave mode, 2–4 players. This document changes no game code. All line numbers refer to commit `0b65554e`; search for the quoted symbol if they have moved.

Paths are relative to `Projecte_III/Assets/`. "Core" means `Scripts/Core/` (assembly `MotorBrawl.Core`).

---

## 0. Read this first

### 0.1 Main decisions

| # | Decision | Why |
|---|---|---|
| D1 | `MatchMode.Scrap = 4`, a real enum value. Not a flag like `IsTournamentModeEnabled`. | Tournament and Random are flags because they sit *on top of* another mode. SCRAP is the mode being played. |
| D2 | Its menu card uses slot **6**, not 4. | `MainMenuModeSelectorUI` uses the enum number as the card slot, and slots 4 and 5 already belong to Random and Tournament. |
| D3 | Arena is always the Derby deck. The saved map choice is ignored, not overwritten. | Reuses arena, camera, boxes and respawns. `ArenaMapType` is not touched, so `3` stays free for F-186. |
| D4 | Rules live in Core as plain C#. Unity code goes in `Scripts/Scrap/`, namespace `MotorBrawl.Scrap`, **with no new asmdef**. | Vehicles, items and managers live in `Assembly-CSharp`, which an asmdef assembly cannot reference. |
| D5 | Enemies are light pooled rigidbodies. They are not `PlayersManager` slots and have no `PlayerVehicleScript`. | The 4-slot limit is hard-coded across the game, HUD and network. A player car also carries 4 WheelColliders and a very large prefab. |
| D6 | All enemies share **one material** and one small palette texture. | The toon shader has no vertex colour. A palette through UVs keeps `delta=0` simple. |
| D7 | New `MB_Scrap*` network messages. `OnlineWorldSnapshot` is not extended. | Its tail has a fixed length, so changing it would break every online mode. |
| D8 | SCRAP is local-only until M4, behind one constant. | M1–M3 can ship without a half-working online mode. |

### 0.2 Facts in the code that shape the work

1. **There is no health system.** Cars only have `lifes`. SCRAP adds its own HP and leaves `lifes` at 3.
2. **There is no turbo ability with a cooldown**, only the Boost item and the start boost. The "Turbo" upgrade and "infinite turbo" need a new ability (section 2.7).
3. **Every item finds its targets through `PlayersManager` slots.** Without changes, items would hit teammates and ignore all enemies.
4. **`RoundManager` ends the round when one car is left.** It must be disabled in SCRAP, as `OnlineMatchSync` already does on clients (line 151).
5. **The arena centre is not free.** The sweeper rig and overdrive ring are there, and `FindOpenDerbySpot` falls back to the exact centre, which would be inside the Reactor.
6. **`SpawnDerbySparkBurst` creates a GameObject on every call.** That is fine for 4 cars but not for 30 enemies.
7. **One existing test must change.** `F084_MultiplayerRandomMode_CyclesCleanly…` (`RaceModeEditModeTests.cs:400`) asserts that the fifth step returns to Deathmatch. A sixth mode makes that false.
8. **The project is on Unity 2022.3.62f3.** Use `rb.velocity` and `rb.drag`, not the Unity 6 names.

### 0.3 Where the brief needed an interpretation

Please confirm or change these. Each is one constant or one small rule.

| Brief | Proposal |
|---|---|
| Pinball needs 3 players | With a 2-player team it could never happen. Rule: 3 hits in sequence from `min(3, teamSize)` different players. |
| Falling off the arena | Costs 35% of max HP, then the normal respawn. It does not cost a life. |
| Hard "more specials", Expert "complex combos" | Read as enemy composition: Hard swaps in special enemies; Expert spawns them in linked groups (Guardian + Mechanic + Tank). |
| Nightmare "adverse mutators" | Three extra negative-only mutators, never offered in votes (section 3.8). |
| Percentages per level | Additive: Stability level 5 is −75%, not 0.85⁵. |
| Retry | Restores wallets, upgrades and Reactor to their state at the start of the wave. The Reactor gets at least 35%. |
| "Defense, Survival, Elimination" at M1 | M1 ships a complete 5-wave run using only those types. |

---

## 1. Architecture and assembly layout

### 1.1 Assemblies

| Assembly | Contents | Reachable from tests |
|---|---|---|
| `MotorBrawl.Core` | Rules, tables, formulas, packets | Directly |
| `Assembly-CSharp` | Managers, physics, visuals, UI | PlayMode tests only, by reflection (`GetGameType`, as in `TournamentPlayModeTests`) |
| `MotorBrawl.Tests.EditMode` | References Core | n/a |
| `MotorBrawl.Tests.PlayMode` | References Core | n/a |

**Consequence:** anything worth unit-testing has to be in Core. No asmdef changes are needed.

### 1.2 New files

**Core** (no scene access; `Vector3` and `Mathf` are fine, as in `CrownRushEngine`):

| File | Responsibility | Milestone |
|---|---|---|
| `ScrapDefinitions.cs` | Enums, structs, enemy/upgrade/difficulty tables | M1 |
| `ScrapWaveTable.cs` | Wave data, scaling, spawn schedule, Endless generator | M1, extended M3 |
| `ScrapMatchEngine.cs` | Phases, reactor, player HP, wallets, downed/revive, retries | M1 |
| `ScrapCombatMath.cs` | Ram damage, knockback, area falloff | M1 |
| `ScrapEnemyBrain.cs` | Target choice and steering as pure functions | M1, extended M2/M3 |
| `ScrapAllyPlanner.cs` | Goal choice for AI teammates | M1 |
| `ScrapUpgradeLedger.cs` | Buy, refund, effective stats | M2 |
| `ScrapComboTracker.cs` | The 6 combos | M2 |
| `ScrapRageMeter.cs` | Rage and Frenzy | M2 |
| `ScrapObjectives.cs` | Convoy, escort, zones, hunt and boss phase state | M3 |
| `ScrapMutators.cs` | Votes and effects | M3 |
| `ScrapOnlineProtocol.cs` | Packets | M4 |

**Runtime** (`Scripts/Scrap/`, namespace `MotorBrawl.Scrap`):

| File | Responsibility | Milestone |
|---|---|---|
| `ScrapBootstrap.cs` | Scene hook modelled on `TournamentBootstrap` | M1 |
| `ScrapGameManager.cs` | Owns the engine, the only per-frame loop, `Instance`, `NetworkClientMirror` | M1 |
| `ScrapReactor.cs` | Reactor body, collider, damage states | M1 |
| `ScrapEnemyPool.cs`, `ScrapEnemyUnit.cs` | Pool and thin per-enemy component | M1 |
| `ScrapEnemyMeshFactory.cs` | One merged mesh per archetype, the shared material | M1, extended M2/M3 |
| `ScrapPickupPool.cs` | Scrap pickups | M1 |
| `ScrapFxPool.cs` | Pooled particle systems | M1 |
| `ScrapPlayerBinding.cs` | Links a slot to its car: stats, control lock, turbo, downed state | M1 |
| `ScrapItemBridge.cs` | The 9 items against enemies | M1 |
| `ScrapHud.cs` | Reactor, wave, wallet, HP, revive ring | M1 |
| `ScrapResultUI.cs` | Victory and defeat | M1 |
| `ScrapShopUI.cs` | Shop, repair, next-wave preview | M2 |
| `ScrapObjectiveActors.cs` | Convoy, escort truck, zones, fugitive | M3 |
| `ScrapBossController.cs` | Titan and final boss | M3 |
| `ScrapVoteUI.cs` | 1-of-3 vote | M3 |
| `ScrapNetSync.cs` | Host broadcast and client mirror | M4 |

> Unity generates the `.meta` files. A builder without Unity cannot, so AGY must open the project once per milestone and commit them, including `Scripts/Scrap.meta`.

### 1.3 `GameModeConfig` changes

```csharp
public enum MatchMode { Deathmatch = 0, HotPotato = 1, CrownRush = 2, RaceMode = 3, Scrap = 4 }

public const bool ScrapOnlineEnabled = false;            // M4 sets this to true
private const string PrefScrapDifficulty = "MotorBrawl_ScrapDifficulty";

public static bool IsScrapMode => CurrentMode == MatchMode.Scrap;

public static bool IsAnyDerbyArenaMap => IsScrapMode
    || CurrentMapType == ArenaMapType.DerbyArena
    || CurrentMapType == ArenaMapType.ToiletArena;       // F-186 adds FallingPlatforms here

public static bool IsToiletArena =>
    CurrentMapType == ArenaMapType.ToiletArena && !IsRaceMode && !IsScrapMode;
```

- `IsDerbyArena` and `IsDerbyArenaMapOnly` then become true in SCRAP by themselves. `HotPotatoBootstrap` spawns `DerbyArenaManager` and the overhead tags with no edit.
- **F-186 must add `&& !IsScrapMode` to its own `IsFallingPlatforms` property**, or a saved Falling Platforms map would change the SCRAP arena.
- `EnsureLoaded` (line 676): raise the mode clamp from 3 to 4. Leave the map clamp to F-186.
- `ResetToDefaults`: also reset the difficulty.
- `GetModeDisplayName`: return `"SCRAP"`. `GetActiveConcreteMapDisplayName`: return `"SCRAPYARD"` in SCRAP.
- `ComputeTotalActivePlayers`: minimum 2 in SCRAP, otherwise unchanged.
- Leave alone: `RandomMatchCombos`, `RollRandomMatch`, and the clamps in `TournamentEngine.cs:612-613`. SCRAP is never part of Random or Tournament.

`CycleMultiplayerModeSelection(int direction = 1, bool includeScrap = true)` gains a sixth position **after Tournament**, so the first five keep their order. The online menu passes `includeScrap: GameModeConfig.ScrapOnlineEnabled`.

### 1.4 Menu carousel

In `MainMenuModeSelectorUI.cs`:

```csharp
private const int RandomCardSlotIndex = 4;       // unchanged
private const int TournamentCardSlotIndex = 5;   // unchanged
private const int ScrapCardSlotIndex = 6;        // new
private static readonly int[] CarouselOrder =
    { 0, 2, 3, RandomCardSlotIndex, TournamentCardSlotIndex, ScrapCardSlotIndex };
```

| Place | Change |
|---|---|
| `GetSelectedCarouselSlotIndex` (196) | Return `ScrapCardSlotIndex` for `Scrap` **before** the `(int)CurrentMode` cast |
| `_modeCard*` arrays (~924) | Size 6 → 7 |
| Local arrays `carouselSlots` and `carouselOrder` | Replace both with `CarouselOrder` |
| Dot position | `(d - 2.0f)` → `(d - (CarouselOrder.Length - 1) * 0.5f)` |
| Dot click (~997) and `CreateBaseModeCard` (~1146) | Explicit branch to `SelectMode(MatchMode.Scrap)`; never cast 6 to `MatchMode` |
| New `BuildScrapModeCard` | Copy the `BuildTournamentModeCard` shape: one button for difficulty, one for AI allies |
| `UpdateModeInfoContent` (661) | SCRAP rules text |
| `GetLobbyControlCount` (189) and its handlers | Fourth control: difficulty |
| `SelectMapType`, `OnToggleMapTypeClicked` | In SCRAP they change the difficulty, as Tournament does with its cup |
| Refresh code (~1745–2000) | Start button, map pills, lobby row and colour |

Other sites that read the map or mode directly:

| Site | Change |
|---|---|
| `RetroCrtOverlay.cs:68` | Treat SCRAP as non-Road |
| `DerbyArenaManager.cs:1025` `hasTopModeBanner` | Include SCRAP |
| `OnlineMenuUI.cs:250, 772-824, 910` | Name, colour, difficulty instead of map (M4) |

### 1.5 Lifecycle

```
Menu card -> lobby -> DoneButtonManager (or HostStartMatch in M4) -> ProceduralMapSceneTest
  sceneLoaded -> HotPotatoBootstrap : DerbyArenaManager + overhead tags   (existing)
             -> ScrapBootstrap      : ScrapGameManager                    (new)
  ScrapGameManager.Start            : disable RoundManager, set infiniteLifes, bind players,
                                      build Reactor, prewarm pools over several frames
  first raceStarted == true         : Intro -> Combat -> ... -> Victory / Defeat
  OnDestroy                         : destroy owned assets, restore OST pitch, control locks, multipliers
```

- `ScrapBootstrap` must do nothing when `CampaignSession.IsActive`, `TournamentSession.IsActive`, or the mode is not SCRAP.
- Set `infiniteLifes` in `Start`, not at scene load. `ResetForNewRound` and `Init` both clear it.
- For the end screen, call `ResetGame()` and `ExitButton()` on the existing inactive `FinishRoundMenu`. That already returns online hosts and clients to the lobby correctly.
- Do not raise `RoundManager.OnRoundFinished`: Campaign, Tournament and hat progress listen to it.

### 1.6 Player slots

| Case | Humans | Bots | Total |
|---|---|---|---|
| Solo, AI 0 | 1 | forced to 1 | 2 |
| Solo, AI 1–3 | 1 | 1–3 | 2–4 |
| Local, 2–4 humans | 2–4 | up to the free slots | 2–4 |
| Online, 1–4 occupied slots | 1–4 | up to the free slots, minimum total 2 | 2–4 |

- Humans fill the first slots and bots take the next free ones, exactly as `DoneButtonManager` does today.
- `ComputeTotalActivePlayers` covers the local path. `TransitionToOnlineArenaCoroutine` has its own bot calculation (`botsAllowed`) and needs the same minimum in M4.
- Online slots may have gaps. Always use `IsSlotActiveForCurrentSession(i)`, never `i < numOfPlayers`.
- **Enemies never use a slot.**

---

## 2. Co-op physics and combat contract

### 2.1 Friendly fire

Every other player car is an ally in SCRAP, so a single test is enough: `GameModeConfig.IsScrapMode`.

| Source | File | Change |
|---|---|---|
| Car against car | `VehicleTriggerAndCollisionEvents.OnCollisionEnter` (630) | Return early when `otherPlayer` is another car. This skips Smash, dash launch and bomb passing. Normal PhysX contact remains. |
| Shockwave | `ShockwaveModifier.Activate` (107) | Skip the slot loop, then call the bridge |
| Spatula | `SpatulaIgnition.ThrowPlayer` (97), `CanThrowPlayer` (178) | Same; `CanThrowPlayer` must ask the bridge or the spatula never fires |
| Bomb Jump | `SaltoBomba.SaltoUpdate` (246) | Same |
| Black hole | `GravityChaosModifier.CollectAllActiveRivalRigidbodies` | Return enemy rigidbodies instead |
| Plunger | `plungerInstance` (105, 328, 349) | Ignore player cars, latch onto enemies |
| Oil and paint | `OilBulletScript`, `PaintBulletScript`, `FloorDecalScript` | Ignore player cars |
| Hot Potato Bomb | `NotifyCarCollision` and the proximity pass in `TickActiveBombs` | Do not pass to allies |

Each edit is a short `if (GameModeConfig.IsScrapMode)` branch, so other modes execute exactly the code they do today.

### 2.2 Why not use the car prefab for enemies

| | `Vehicle Set 1` | Pooled enemy |
|---|---|---|
| Physics | 4 WheelColliders, several colliders, 1000 kg body | 1 Rigidbody, 1–2 primitive colliders |
| Scripts | About ten, each with its own update | 1 component without `Update` |
| Side effects | Counted as a player by HUD, items, camera and network | None |

### 2.3 Enemy contract

| Property | Value | Reason |
|---|---|---|
| Tag | `vehicleElement` | AI probes ignore it, bullets do not treat it as floor, and it cannot collect item boxes (those need a tag containing "Player") |
| Layer | 3 (`Player`) | Respawning cars use layer 9, which already ignores layer 3, so immune players pass through enemies |
| Parent | `ScrapWorld/Enemies` | Must not sit under anything with a `PlayerVehicleScript` |
| Collider material | One shared zero-friction `PhysicMaterial` | Enemies slide; their controller sets the speed |
| Driving | X/Z rotation frozen, velocity steered | Stable and cheap |
| Launched | Constraints released, steering off until stun ends and grounded | Readable tumbling |
| Off the edge (`y < -6.5`) | Dies, credited to the last attacker within 4 s | Makes Mass worth buying |
| Titan and boss | Clamped inside the arena radius | They cannot be ringed out |

Do **not** tag enemies or the Reactor `ground`: `OnCollisionStay` would mark a touching car as flipped.

**One loop:** `ScrapGameManager.FixedUpdate` walks the active list and calls `ScrapEnemyBrain`. `ScrapEnemyUnit` only forwards `OnCollisionEnter`.

**Budget:** 24 alive at once by default, 30 maximum, pool of 32. Waves with more enemies queue the rest. Reserve 2 pool places per living Splitter.

### 2.4 Ram resolution

```csharp
public struct ScrapImpact
{
    public float DamageToEnemy, DamageToPlayer, EnemyStun, PlayerStun;
    public Vector3 EnemyImpulse, PlayerImpulse;
}

public static float RamDamage(float closingSpeed, float destructionMult)
{
    if (closingSpeed < 4f) return 0f;                       // touching is not an attack
    return Mathf.Min(12f + 3.2f * (closingSpeed - 4f), 130f) * destructionMult;
}
```

| Situation | Closing speed | Damage at level 0 |
|---|---|---|
| Slow bump | 10 m/s | 31 |
| Normal top speed | 14.4 m/s | 45 |
| Peak speed | 17.4 m/s | 55 |
| Boost item | 29 m/s | 92 |

Rules:

1. Use `PlayerVehicleScript.PreCollisionVelocity` and the enemy's cached velocity, as Derby does, because contact has already damped the live values.
2. Enemy knockback = `DerbyArenaEngine.ComputeSmashKnockbackImpulse(player, enemy)` × Mass bonus × the archetype's `KnockbackTaken` × 2 in Frenzy. Horizontal limit 54 m/s.
3. The player's knockback uses the same function reversed × Stability. It is zero in Frenzy.
4. The player takes `ContactDamage` only when the enemy contributes more than 45% of the closing speed. **Hitting first is always safe.**
5. One hit per player and enemy pair every 0.35 s. Multi-collider contacts would otherwise count several times.
6. During the Boost item, light and medium enemies do not stop the dash. Heavy ones call `CancelDashOnImpact(6f)`.
7. A launched enemy (over 10 m/s) hitting another deals `20 + 2 × (speed − 10)`, up to 60, to both. Domino depends on this.

### 2.5 The 9 items against enemies

`ScrapItemBridge` runs only offline or on the host. Item hits count as hits by that player, so they can take part in combos.

| Item | Effect on enemies | Damage | Titan / boss |
|---|---|---|---|
| Plunger | Latch, pull towards the shooter, throw | 35 | Not moved; the shooter is reeled in |
| Spatula | Launch 38 m/s out, 21 m/s up | 45 | Damage only |
| Oil | No steering, 60% speed for 1.6 s | 0 | 0.5 s |
| Paint Gun | Loses its target, 68% speed for 5.5 s | 4 per hit | Speed effect only |
| Bomb Jump | Blast, radius 8 m | 70 centre to 35 edge | Damage only |
| Boost | Ram using the section 2.4 formula | up to 130 | Stops the dash |
| Shockwave | Push, radius 11.6 m | 40 | Damage only |
| Black Hole | Pull, radius 8.75 m, then launch | 60 on detonation | Damage only |
| Hot Potato Bomb | Attach to yourself, ram an enemy to hand it over; explodes 2 s later, radius 6 m | 120 | 120 |

- If the bomb goes off on the player: normal launch plus 40 HP. The existing `infiniteLifes` branch already avoids the life loss.
- The bomb code stores a player number. Add one static method, `TryTakeBombFrom(int playerId)`. SCRAP then runs the 2-second enemy fuse itself.
- Radii use the existing constants multiplied by their Derby multipliers. Do not copy the numbers into new constants.

### 2.6 Downed, revive and respawn

```
Alive --HP 0--> Downed --teammate within 3.5 m for 2 s--> Alive (50% HP, +15 scrap to both)
                  |-----15 s---------------------------> Alive (35% HP, normal respawn point)
                  '--every player down-----------------> wave lost
```

- 0 HP sets a new `PlayerVehicleScript.ExternalControlLock` (early return in `ApplyMovement`). Once grounded, or after 1.5 s, the body becomes kinematic so enemies cannot push it away.
- A downed car does not collect boxes or scrap, use items, or attract enemies.
- Progress adds up per helper (maximum 2×) and drains at double speed when nobody is near.
- 2 s of protection after getting up, using the existing `inmunity` ghost.
- Always restore `isKinematic = false` when a player gets up, when the wave resets and in `OnDestroy`.

### 2.7 Turbo

- **Button:** `PlayerInputs.Drift`. It is bound on every device (Space, Shift, shoulder buttons), is already sent online as bit 4, and has no gameplay use today.
- **Effect:** 1.45× top speed and 1.6× acceleration for 1.2 s, 8 s cooldown. Steering stays active, unlike the Boost item, which locks it.
- **Frenzy:** always on.
- **Implementation:** add `PlayerVehicleScript.SetExternalDriveMultipliers(float speed, float accel)`. It recomputes `baseMaxSpeed`, `savedMaxSpeed`, `vehicleMaxSpeed` and acceleration from the *configured* values, so calling it repeatedly never stacks. `Init()` resets both to 1. Engine and Acceleration upgrades use the same method.
- **M4:** remote players would have no turbo as things stand. The bit reaches the host, but `HandleRemoteInput` drops it because `PlayerInputs.ParsecPlayer` has no `drift` field. Add the field, copy it there, and read `inputs.Drift || inputs.parsecP.drift`.

### 2.8 AI teammates

Add a SCRAP branch in `IA.cs` before the Derby branch (321). `ScrapAllyPlanner` picks the goal:

1. A downed ally with nobody closer to help
2. An enemy attacking the Reactor, or a Kamikaze on its way
3. The wave objective (convoy, truck, empty zone, fugitive)
4. The nearest enemy, using `ComputeDerbyInterceptPoint`
5. Scrap pickups, or an item box when it holds no item

Required details:

- Replace the *rival* values passed to `EvaluateItemUse` with the nearest **enemies**. Otherwise bots aim at teammates.
- Two bots never choose the same downed ally.
- `_overlapBuf` holds 24 colliders. With 30 enemies nearby, item boxes would be missed. Raise it to 96.
- Bots spend scrap in a fixed order (Destruction, Armor, Engine, Mass, then the rest), are always ready, and vote only to break a tie.

### 2.9 Arena changes, all in `DerbyArenaManager`

| Method | SCRAP behaviour |
|---|---|
| `BuildCircularDerbyArena` (432) | Skip `BuildSweeperHazardRig`. The Toilet Arena already runs without it. |
| `Update` (1182, 1201) | Skip `UpdateChaosEvents` and obstacle spawning |
| `FindOpenDerbySpot` (2296) | Reject points within 5.5 m of the centre; the fallback becomes `(0, y, -12)` |
| Box spawning | Unchanged |
| Camera | Keep following the players. The existing 24–46 m zoom covers the arena. |

Enemy gates: 8 at radius 32.5 m and bearings 22.5° + k·45°. That avoids the four bumpers (0/90/180/270°) and the car spawns (45/135/225/315°). Each gate shows a 1.2 s warning.

---

## 3. Data model and formulas

### 3.1 Types

```csharp
public enum ScrapPhase : byte { Boot, Intro, Combat, WaveCleared, Vote, Shop, WaveLost, Victory, Defeat }
public enum ScrapObjective : byte
{ Elimination, Defense, Survival, Interception, Escort, Territory, Hunt, Boss }
public enum ScrapEnemyKind : byte
{ Rookie, Sprinter, Hunter, Kamikaze, Tank, Mechanic, Rammer, Guardian, Splitter, Titan,
  Mini, Convoy, Fugitive, Boss, EscortTruck }             // at most 16: 4 bits on the network
public enum ScrapUpgrade : byte
{ Engine, Acceleration, Armor, Mass, Resistance, Stability, Turbo, Regeneration, Repair, Destruction }
public enum ScrapCombo : byte { None, Sandwich, Pass, Pinball, Save, Domino, Revenge }
public enum ScrapDifficulty : byte { Normal, Hard, Expert, Nightmare, Endless }
public enum ScrapTargetPolicy : byte { NearestAny, Reactor, Player, Support, Path }

public readonly struct ScrapEnemyDef
{
    public readonly ScrapEnemyKind Kind;
    public readonly float Hp, Speed, MassKg, KnockbackTaken, ContactDamage;
    public readonly float ReactorDamage, AttackInterval, Radius;
    public readonly int Scrap;
    public readonly ScrapTargetPolicy Policy;

    public ScrapEnemyDef(ScrapEnemyKind kind, float hp, float speed, float massKg, float knockbackTaken,
        float contactDamage, float reactorDamage, float attackInterval, float radius, int scrap,
        ScrapTargetPolicy policy)
    {
        Kind = kind; Hp = hp; Speed = speed; MassKg = massKg; KnockbackTaken = knockbackTaken;
        ContactDamage = contactDamage; ReactorDamage = reactorDamage; AttackInterval = attackInterval;
        Radius = radius; Scrap = scrap; Policy = policy;
    }
}
```

### 3.2 Enemies

`1×` HP = 60. Player HP = 100. Reactor HP = 2000. Players drive at about 14–17 m/s.

| Kind | HP | Speed | Mass | Knockback | Contact | Reactor hit | Every | Radius | Scrap | Target |
|---|---|---|---|---|---|---|---|---|---|---|
| Rookie | 60 (1×) | 8 | 600 | 1.00 | 8 | 6 | 1.2 s | 0.9 | 4 | Nearest |
| Sprinter | 36 (0.6×) | 13.5 | 400 | 1.20 | 6 | 5 | 1.0 s | 0.8 | 5 | Reactor |
| Hunter | 90 (1.5×) | 11 | 700 | 0.90 | 12 | 6 | 1.2 s | 1.0 | 7 | Player |
| Kamikaze | 30 (0.5×) | 10 | 400 | 1.20 | 20 | 120 | once | 0.8 | 5 | Reactor |
| Tank | 300 (5×) | 4.5 | 3000 | 0.35 | 18 | 25 | 1.6 s | 1.6 | 18 | Reactor |
| Mechanic | 120 (2×) | 8.5 | 700 | 0.90 | 5 | 0 | n/a | 1.0 | 12 | Support |
| Rammer | 180 (3×) | 7, charge 22 | 1400 | 0.60 | 28 | 45 | per charge | 1.2 | 14 | Player / Reactor |
| Guardian | 240 (4×) | 6 | 1800 | 0.50 | 10 | 8 | 1.5 s | 1.3 | 16 | Support |
| Splitter | 120 (2×) | 8.5 | 900 | 0.80 | 10 | 8 | 1.2 s | 1.2 | 8 | Nearest |
| Titan | 900 (15×) | 5.5 | 6000 | 0.10 | 30 | 60 | 2.0 s | 2.4 | 80 | Reactor |
| *Mini* | 24 | 11 | 300 | 1.30 | 4 | 3 | 1.0 s | 0.6 | 2 | Nearest |
| *Convoy* | 360 | 4 | 3500 | 0.15 | 15 | 400 | on arrival | 1.8 | 20 | Path |
| *Fugitive* | 420 | 14 | 900 | 0.50 | 8 | 0 | n/a | 1.0 | 60 | Path |

Special behaviour:

| Kind | Rule |
|---|---|
| Kamikaze | Starts blinking at 8 m. Explodes on touching the Reactor or at 0 HP: radius 4 m, 25 to players, 60 to other enemies. |
| Mechanic | Heals 12 HP/s to the most damaged enemy within 7 m; stops for 2 s when hit. Keeps 9 m from players. |
| Rammer | 0.9 s telegraph with a ground stripe, then 1.4 s straight charge, then 1.5 s stunned. Takes 1.5× damage while stunned. |
| Guardian | Enemies within 6 m take 50% less damage. Not itself, and shields do not stack. |
| Splitter | Two Minis on death, thrown sideways. None when it falls off the arena. |
| Titan | Alternates a stomp (radius 9 m, 25 damage, 1.1 s warning) and a call for 3 Rookies, every 7 s. |

**Scaling**

| Team size | Enemy count | Enemy HP |
|---|---|---|
| 2 | 1.00 | 1.00 |
| 3 | 1.25 | 1.15 |
| 4 | 1.50 | 1.30 |

Per wave `w`: HP × `1 + 0.06(w − 1)` and damage × `1 + 0.04(w − 1)`. The count scale does not apply to Titan, Boss, Convoy or Fugitive.

### 3.3 The 10 waves (2 players, Normal)

| # | Objective | Target time | Enemies | Scrap + bonus |
|---|---|---|---|---|
| 1 | Elimination | 75 s | 10 Rookie | 40 + 30 |
| 2 | Defense | 80 s | 8 Rookie, 6 Sprinter, 2 Kamikaze | 72 + 35 |
| 3 | Survival | 90 s | 10 Rookie, 4 Hunter, 6 Sprinter | 98 + 40 |
| 4 | Interception | 100 s | 3 Convoy, 4 Hunter, 2 Mechanic, 6 Rookie | 136 + 45 |
| 5 | Elimination + **Titan** | 130 s | 1 Titan, 8 Rookie, 1 Mechanic, 3 Kamikaze | 139 + 50 |
| 6 | Escort | 120 s | 4 Rammer, 6 Hunter, 5 Kamikaze, 6 Sprinter | 153 + 55 |
| 7 | Territory | 130 s | 2 Guardian, 5 Splitter, 5 Hunter, 6 Sprinter | 157 + 60 |
| 8 | Hunt | 120 s | 1 Fugitive, 2 Tank, 3 Rammer, 8 Sprinter, 2 Mechanic | 202 + 65 |
| 9 | Defense | 150 s | 3 Tank, 2 Guardian, 5 Splitter, 8 Kamikaze, 3 Rammer, 2 Mechanic | 252 + 70 |
| 10 | **Boss** | 240 s | Boss, 10 Rookie, 5 Hunter, 6 Kamikaze, 2 Splitter | n/a |

- Combat 20.6 min + 9 breaks of 35 s + 10 intros of 4 s + 4 votes of 12 s = **about 27 min**, inside the 20–30 min target.
- Everything collected before the boss is about **1,700 scrap per player**. All upgrades together cost about 3,100, so nobody can buy everything.
- These are calculated values, not playtested ones. Expect to tune them.

**Runs shipped before M3**

| Run | Waves |
|---|---|
| M1, 5 waves | 1, 2 and 3 as above; 4 = Elimination (2 Tank, 6 Rookie, 4 Hunter); 5 = Defense (3 Tank, 6 Sprinter, 5 Kamikaze, 6 Rookie) |
| M2, 8 waves | M1's five; 6 = Survival with Rammer and Splitter; 7 = Elimination with Guardian and Mechanic; 8 = Defense, using wave 9's list |

**Endless** (after wave 10): objectives rotate through the first seven types with a boss every tenth wave. The enemy budget is `Σ HP = 4800 × 1.12^(w − 9)`, filled from a seeded `System.Random(matchSeed + w)`.

### 3.4 Objectives

| Objective | Win | Lose, besides all down or Reactor at 0 |
|---|---|---|
| Elimination | All enemies dead | n/a |
| Defense | Whole schedule spawned and killed. +50% enemies target the Reactor | n/a |
| Survival | 90 s pass. Remaining enemies then break apart for no scrap | n/a |
| Interception | All 3 Convoys destroyed or arrived, with at least 1 destroyed | All 3 arrive. Each arrival deals 400 |
| Escort | The truck completes 2 laps at radius 20 m (2.2 m/s, about 115 s) | Truck destroyed (600 HP) |
| Territory | 100 points. 3 zones, radius 5 m, at 14 m from the centre; a held zone gives 0.4 points/s | 180 s pass |
| Hunt | Fugitive destroyed. It takes 3 routes and stops 2 s between them | It leaves after its third route (about 100 s) |
| Boss | Boss destroyed | n/a |

- A zone is held when a player is inside and enemies do not outnumber players.
- Convoys spiral in from the rim (about 280 m, 70 s), so players have time to act.
- The escort truck is an ally that lives in the enemy pool (`EscortTruck`), so it needs no packet of its own. Player damage, combos and kill counts must skip it.
- Zones have fixed positions. Progress A carries the points and progress B carries who holds each zone (2 bits per zone).

### 3.5 Final boss: THE SHREDDER / LA TRITURADORA

3600 HP for 2 players, scaled like other enemies. Size about 7 × 5 × 5 m.

| Phase | HP | Behaviour |
|---|---|---|
| 1. Armored | 100–66% | Front takes 80% less damage. Slow charges at the Reactor. 6 Rookies. |
| 2. Exposed | 66–33% | Armour falls off. Vacuum pulls players for 3 s (**turbo escapes it**), then a stomp. Hunters and Splitters. |
| 3. Meltdown | 33–0% | 1.4× speed and three charges in a row. Kamikazes every 12 s. Stunned for 4 s if it hits a bumper. |

Each phase change: 2 s without damage, all current reinforcements destroyed, and a scrap shower.

### 3.6 Upgrades

Level price = base × `1, 1.5, 2.2, 3, 4`, rounded.

| Upgrade | Per level | Max | Base | Applied in |
|---|---|---|---|---|
| Engine | +8% top speed | 5 | 30 | `SetExternalDriveMultipliers` |
| Acceleration | +12% | 5 | 25 | `SetExternalDriveMultipliers` |
| Armor | +20% max HP | 5 | 35 | Engine player state; keeps the HP percentage |
| Mass | +15% impact force | 5 | 30 | Enemy knockback |
| Resistance | −10% damage taken | 4 | 40 | Damage to the player |
| Stability | −15% knockback taken | 5 | 25 | Player knockback |
| Turbo | −10% cooldown | 5 | 25 | Turbo cooldown |
| Regeneration | +1% HP/s | 3 | 45 | After 5 s without taking or dealing damage |
| Repair | +25% rescue speed | 3 | 25 | Revive progress |
| Destruction | +15% collision damage | 5 | 40 | `RamDamage` |

```csharp
public static int LevelCost(int baseCost, int level) =>          // level = 1..5
    Mathf.RoundToInt(baseCost * LevelPriceMult[level - 1]);      // { 1f, 1.5f, 2.2f, 3f, 4f }
```

- Refund returns exactly what was paid, for one level or all, only in the `Shop` phase. Store the amounts paid; do not recalculate them.
- Reactor repair: 10 scrap = 40 HP, from the player's own wallet, not refundable. `WaveCleared` also restores 5% for free.
- The shop closes when everyone is ready or after 35 s. Cars are locked while their panel is open. **Time is never paused**, because the online game could not follow.
- Next-wave preview: objective name plus the icons and counts for this team size and difficulty.

### 3.7 Combos

Each enemy keeps its last 4 player hits: `{ slot, time, direction }`. Damage multipliers do not stack; the highest applies.

| Combo | Detection | Effect | Rage |
|---|---|---|---|
| Sandwich | 2 different players within **0.60 s**, hit directions at least **120°** apart (`dot ≤ −0.5`) | Second hit × 3 | 8 |
| Pass | Hit by another player within **1.5 s** of an ally's launch, while still airborne or stunned | × 2 | 6 |
| Pinball | 3 hits within **4.0 s** from `min(3, teamSize)` different players, never twice in a row by the same one | Explosion, radius 6 m, 80 damage | 12 |
| Save | An enemy within 12 m, attacking or charging the Reactor, is killed or turned more than 60° away | +10 scrap to everyone, once per enemy | 8 |
| Domino | Chain of kills, each less than **2.0 s** apart, from the second caused by an explosion or another enemy | Scrap × `1 + 0.25(n − 1)`, max 2.5 | 3 per link, max 12 |
| Revenge | Kill the enemy that downed an ally who is still down | Ally's respawn timer −6 s (minimum 1 s left) | 10 |

### 3.8 Rage, Frenzy and mutators

**Rage** runs 0–100. A kill gives 1, a revive 12, combos as above. No passive loss; a retry halves it. At 100 it activates by itself.

**Frenzy, 12 s:** permanent turbo, 2× impact force, no knockback, 1.5× scrap. Rage does not fill during it.

**Mutators:** vote after waves 2, 4, 6 and 8, for up to 12 s just before the shop opens. 3 options, never repeated. A tie is broken by the seeded random generator. Every mutator has a downside, so the vote is a real choice.

| Bit | Mutator | Gain | Cost |
|---|---|---|---|
| 0 | Heavyweight | Players +40% impact force | Enemies take 20% less knockback |
| 1 | War Economy | +50% scrap | +20% enemies |
| 2 | Last Chance | Once per wave the Reactor survives at 15% | Reactor max HP −25% |
| 3 | Vampirism | A kill heals 6 HP | Revives give 30% HP instead of 50% |
| 4 | Duplication | Item boxes give the item twice | 15% of enemies arrive with a twin |
| 5 | No Brakes | Players +25% speed | Braking and reverse at 35%, enemies +15% speed |
| 6 | Pro Mechanics | Revives twice as fast, repair +50% | Automatic respawn takes 25 s |
| 7 | All or Nothing | Combo effects +50% | Hits outside a combo −20% |
| 8 | *Rusty Core* (Nightmare) | n/a | Reactor max HP −30% |
| 9 | *Hot Engines* (Nightmare) | n/a | Enemies +20% speed |
| 10 | *Scrap Tax* (Nightmare) | n/a | −25% scrap |

### 3.9 Difficulty

| | Retries | Enemy HP | Enemy damage | Count | Composition |
|---|---|---|---|---|---|
| Normal | Unlimited | 1.00 | 1.00 | 1.00 | Table |
| Hard | 3 | 1.15 | 1.15 | 1.10 | 25% of Rookies become specials |
| Expert | 1 | 1.30 | 1.30 | 1.15 | 40%, in linked groups |
| Nightmare | 0 | 1.45 | 1.50 | 1.20 | 50%, 1 adverse mutator at the start and another after wave 5 |
| Endless | 0 | 1.00, growing | 1.00, growing | 1.00 | Generated after wave 10 |

Retries are per match, not per wave.

### 3.10 Engine API

```csharp
public sealed class ScrapMatchEngine
{
    public const int MaxPlayers = 4;

    public ScrapPhase Phase { get; }
    public int Wave { get; }                    // 1-based
    public float ReactorHp { get; }
    public float ReactorMaxHp { get; }

    public event Action<ScrapPhase> OnPhaseChanged;
    public event Action<int> OnPlayerDowned;
    public event Action<int, int> OnPlayerRevived;        // revived slot, helper slot (-1 = automatic)
    public event Action<ScrapEnemyKind, int> OnSpawnRequested;   // kind, gate index

    public void Begin(ScrapDifficulty difficulty, bool[] activeSlots, int seed);
    public void Tick(float dt, Vector3[] carPositions);   // host or offline only
    public bool DamagePlayer(int slot, float amount, int enemyId);
    public void DamageReactor(float amount);
    public void NotifyEnemyKilled(ScrapEnemyKind kind, int killerSlot);
    public void CollectScrap(int amount);                 // the same amount for every active player
    public bool SetReady(int slot, bool ready);
}
```

The engine never touches a Transform. The same seed and the same inputs must give the same result, which makes it testable and keeps the host reliable.

---

## 4. Online design (M4)

### 4.1 Principles

- The host runs the engine, enemies, pickups and items. Clients only draw and send input, like the other modes.
- `OnlineWorldSnapshot`, `OnlineCarState` and `OnlineInputPacket` stay **byte-for-byte the same**. Cars, boxes and items already travel through them.
- Every packet follows the existing style: `Serialize()`, `TryDeserialize()` with length checks and `try/catch`, and `Sanitize*` helpers.

### 4.2 Messages

| Message | Direction | Delivery | Rate |
|---|---|---|---|
| `MB_ScrapState` | Host → clients | `Unreliable` at 10 Hz, plus `ReliableSequenced` on each phase change | 80 B |
| `MB_ScrapEnemies` | Host → clients | `Unreliable` | 20 Hz, up to 430 B |
| `MB_ScrapEvent` | Host → clients | `ReliableSequenced` | On event, 13 B |
| `MB_ScrapCommand` | Client → host | `ReliableSequenced` | On action, 6 B |

Enemies cost about 8.6 KB/s per client. **Keep unreliable packets under 1,200 bytes**, because that delivery type is not split.

### 4.3 Layouts

**`ScrapStatePacket`, 80 bytes**

| Field | Type | Bytes |
|---|---|---|
| Sequence | `uint` | 4 |
| Phase, wave, objective, difficulty | 4 × `byte` | 4 |
| Objective progress A and B | 2 × `ushort` | 4 |
| Phase time, tenths of a second | `ushort` | 2 |
| Reactor HP and max HP | 2 × `ushort` | 4 |
| Rage, Frenzy time (tenths), retries left (255 = unlimited), vote options left | 4 × `byte` | 4 |
| Mutator bits | `ushort` | 2 |
| 4 players × 14 bytes | see below | 56 |

Each player: HP `ushort`, max HP `ushort`, scrap `ushort`, state bits `byte`, revive progress `byte`, respawn time in tenths `byte`, ready/vote bits `byte`, upgrades `uint` (10 × 3 bits).

The three vote options are sent once in a `VoteOpened` event.

**`ScrapEnemySnapshot`, 10 + 13 × count bytes**

| Header | Type | | Per enemy | Type |
|---|---|---|---|---|
| Sequence | `uint` | | Pool index | `byte` |
| Host time, ms | `uint` | | Kind (4 bits) + generation (4 bits) | `byte` |
| Wave | `byte` | | State bits | `byte` |
| Count, max 32 | `byte` | | X, Y, Z in cm | 3 × `short` |
| | | | Yaw, 256 steps | `byte` |
| | | | HP fraction | `byte` |
| | | | Velocity X and Z, 0.25 m/s steps | 2 × `sbyte` |

- **Generation** prevents a reused pool place from sliding across the arena: when it changes, the client teleports the enemy.
- State bits: stunned, airborne, telegraphing, shielded, slipping, painted, healing, attacking the Reactor.
- An enemy missing from two snapshots in a row is hidden. The death effect comes from the event.

**`ScrapEventPacket`, 13 bytes:** type `byte`, A `byte`, B `byte`, value `ushort`, sequence `ushort`, position 3 × `short` in cm.
Types: enemy died, pickup spawned, pickup taken, player downed, player revived, combo, explosion, Frenzy started, vote opened, boss phase, bomb handed to enemy.

**`ScrapCommandPacket`, 6 bytes:** type `byte`, argument `byte`, amount `ushort`, sequence `ushort`.
Types: buy, refund, refund all, repair, ready, vote.

### 4.4 Host rules

1. The slot comes from the **sender's client id**, never from the packet.
2. Check the phase, the price and the limits again on the host. Ignore repeated sequence numbers.
3. The client shows the change only when the next state packet confirms it.
4. In `OnReceiveClientArenaReady`, also send the current state, the open vote and the active pickups.
5. After a disconnect, `HandOverDisconnectedSlotToCpu` already gives the car to the AI. The wallet stays with the slot and the slot counts as ready.

### 4.5 Edits to existing online code

| File | Change |
|---|---|
| `OnlineProtocol.cs:79`, `:482` | Mode clamp 3 → 4 |
| `OnlineLobbyState` | Append `ScrapDifficulty` as the **last** byte, read with the existing `if (ms.Position + 1 <= ms.Length)` pattern |
| `OnlineMultiplayerManager.cs` | 4 message names, handlers, events, public send methods, pending buffer for clients still loading |
| Same file, lobby copies | Copy the difficulty wherever `CrownRushTargetScore` is copied: `StartHost`, `UpdateHostMatchSettings`, `HostStartMatch`, and the lobby, start and return handlers |
| Same file, `TransitionToOnlineArenaCoroutine` (`botsAllowed`, 1270) | Minimum total of 2 |
| `OnlineMatchSync.cs`, `PlayerInputs.cs` | Create `ScrapNetSync`, set `NetworkClientMirror`, carry the drift bit (section 2.7) |

**Old versions:** an old build reads mode 4 as Race Mode. `NetworkConfig.ProtocolVersion` is not set today. Setting it in M4 should make old and new builds refuse each other cleanly; confirm that in NGO 1.12 before relying on it. It affects all online modes between versions, so it is AGY's decision.

**M1–M3:** with `ScrapOnlineEnabled = false`, `StartHost`, `UpdateHostMatchSettings` and `HostStartMatch` turn SCRAP into Deathmatch.

---

## 5. Milestones

Every milestone ends as a complete game: menu → lobby → play → victory or defeat → lobby.

**Who does what.** This assumes Opus takes logic and physics, Astra takes visuals, UI and audio, and AGY takes shared files and everything that needs Unity. Adjust it if Astra has a different role.

**Rule for parallel work:** only AGY edits files shared by several modes (`GameModeConfig`, `MainMenuModeSelectorUI`, `DerbyArenaManager`, both JSON files). New files can be delegated freely.

### Before starting

- Merge F-186 first if it is ready. Both features touch the same lines in `GameModeConfig`, the menu map buttons and `DerbyArenaManager`.
- Record the current test results as the baseline. The last entry in `GEMINI-PROGRESS.md` says 69 EditMode and 90 PlayMode.

---

### M1. Playable core

**The player gets:** a 5-wave run against 5 enemy types, Reactor, shared scrap, rescue, AI teammates, in English and Catalan. Normal difficulty.

**Temporary in M1:** scrap is counted but cannot be spent; the break lasts 10 s and repairs 15% of the Reactor.

**Create:** all files marked M1 in section 1.2.

**Edit**

| File | Change | By |
|---|---|---|
| `GameModeConfig.cs` | Section 1.3 | AGY |
| `MainMenuModeSelectorUI.cs` | Section 1.4 | AGY |
| `DerbyArenaManager.cs` | Section 2.9, top banner | AGY |
| `RetroCrtOverlay.cs` | SCRAP is non-Road | AGY |
| `en.json`, `ca.json` | Section 6 | AGY |
| `OnlineMultiplayerManager.cs`, `OnlineMenuUI.cs` | Only the M1–M3 block | AGY |
| `PlayerVehicleScript.cs` | `ExternalControlLock`, `SetExternalDriveMultipliers` | Opus |
| `VehicleTriggerAndCollisionEvents.cs` | Ally gate | Opus |
| The item files in section 2.1 | Ally gate and bridge call | Opus |
| `RandomModifierGet.cs` | No items while downed | Opus |
| `IA.cs` | SCRAP branch, larger buffer | Opus |

**Delegation**

| Package | By |
|---|---|
| Core engine, combat maths, wave table, EditMode tests | Opus |
| Enemy pool, player binding, item bridge, AI teammates | Opus |
| Reactor, 5 enemy meshes, pickups, effects, HUD, result screen | Astra |
| Shared files, `.meta` files, build, screenshots | AGY |

**Order:** Core with tests → `GameModeConfig` and menu → arena and Reactor → enemies → combat → items → teammates → HUD → memory test.

**EditMode, new `ScrapEditModeTests.cs`**

| Test | Checks |
|---|---|
| `F187_ScrapMode_IsExplicitMode_ForcesDerbyArena_AndKeepsSavedMap` | Each saved map; map preference unchanged |
| `F187_ScrapMode_NeverRollsInRandomOrTournament` | 500 rolls and all cups |
| `F187_EnemyTable_MatchesBriefHpMultipliers` | 1, 0.6, 1.5, 0.5, 5, 2, 3, 4, 2, 15 |
| `F187_TotalPlayers_AlwaysTwoToFour` | Every human and AI count |
| `F187_ScrapPickup_PaysEveryActivePlayerEqually` | 2, 3 and 4 players |
| `F187_Revive_TakesTwoSeconds_DrainsWhenAlone_AutoRespawnsAt15` | Timing |
| `F187_AllDowned_LosesWave_AndRetryRestoresSnapshot` | Wallet, Reactor minimum |
| `F187_ReactorHp_PersistsBetweenWaves` | No hidden reset |
| `F187_RamDamage_MatchesTable_AndIsZeroBelowFour` | Section 2.4 |
| `F187_SpawnSchedule_IsDeterministic_AndRespectsAliveCap` | Same seed twice; never over 30 |

**Existing test to update:** `F084_MultiplayerRandomMode_CyclesCleanly…`: the fifth step is now SCRAP, the sixth Deathmatch. Change only those assertions and the comment.

**PlayMode, new `ScrapPlayModeTests.cs`**

| Test | Checks |
|---|---|
| `F187_Menu_ScrapCard_IsSixthPage_AndRandomAndTournamentStillWork` | EN and CA, all six dots |
| `F187_Arena_SpawnsReactor_AndDisablesRoundManagerSweeperAndChaos` | Clean start |
| `F187_BoxesAndRespawns_NeverInsideReactor` | 200 points |
| `F187_AllyRam_DoesNotLaunch_WhileEnemyRamDoes` | Friendly fire |
| `F187_AllNineItems_AffectEnemies_AndNeverAllies` | One case per item |
| `F187_DownedCar_LocksControls_AndIsFullyRestored` | `isKinematic`, lock, items |
| `F187_FiveWaveRun_ReachesVictory_AndReturnsToLobby` | With accelerated kills |
| `F187_LeavingScrap_LeavesOtherModesUntouched` | Derby match straight after |
| `F187_Pools_ThreeFullCycles_ZeroMaterialMeshTextureDelta` | Delta **exactly 0** |

> `MemoryBudgetPlayModeTests` allows up to 12 extra materials. The SCRAP test must demand 0, and also count meshes and textures. Measure after the HUD and pools exist.

**By hand:** solo with 1 bot; 2 local players; fall off the edge while downed; pause during combat; can you tell the 5 silhouettes apart at maximum zoom?

**Done when:** all old and new tests pass, the memory delta is 0, 60 fps with 24 enemies, and the macOS build works.

---

### M2. Shop, combos and Frenzy

**The player gets:** 8 waves, 9 enemy types, a shop with 10 upgrades, 6 combos, turbo and Frenzy.

**Create:** `ScrapUpgradeLedger.cs`, `ScrapComboTracker.cs`, `ScrapRageMeter.cs`, `ScrapShopUI.cs`.

**Edit**

| File | Change | By |
|---|---|---|
| `ScrapMatchEngine.cs`, `ScrapWaveTable.cs`, `ScrapEnemyBrain.cs` | Shop phase, 8-wave run, 4 behaviours | Opus |
| `ScrapPlayerBinding.cs`, `ScrapGameManager.cs` | Stats, turbo, hit log | Opus |
| `ScrapEnemyMeshFactory.cs`, `ScrapFxPool.cs`, `ScrapHud.cs` | 4 meshes, combo text, Rage bar | Astra |
| `en.json`, `ca.json` | Shop, upgrades, combos | AGY |

**Delegation:** Opus for ledger, combos, Rage and enemy behaviour. Astra for shop, meshes, combo text and Frenzy visuals. AGY for texts, balance, build and screenshots.

**Shop input:** each local player uses their own quarter of the screen with `MenuUp/Down/Left/Right/Accept` from their own `PlayerInputs`. Player 1 can also use the mouse.

**EditMode**

| Test | Checks |
|---|---|
| `F187_Upgrades_PricesLevelsAndCaps_MatchTable` | All 10 |
| `F187_Refund_ReturnsExactAmount_AndOnlyInShop` | Random buy and refund sequences |
| `F187_ReactorRepair_SpendsOwnWallet_AndClampsAtMax` | No scrap lost |
| `F187_Combos_DetectInsideAndRejectOutsideWindow` | Both sides of every limit |
| `F187_Pinball_WorksWithTwoPlayers` | Section 0.3 |
| `F187_ComboMultipliers_TakeHighest_NeverStack` | Sandwich and Pass together |
| `F187_Rage_ActivatesAt100_For12Seconds` | No filling during Frenzy |
| `F187_GuardianShield_DoesNotStack_NorProtectItself` | Two Guardians |
| `F187_NextWavePreview_EqualsRealSpawns` | All waves and team sizes |

**PlayMode:** `F187_Shop_BuyRefundReady_AppliesStatsToCar`, `F187_EngineUpgrade_DoesNotStackAcrossRespawns`, `F187_Turbo_UsesDrift_AndRespectsCooldown`, `F187_Rammer_TelegraphsBeforeCharging`, `F187_Splitter_SpawnsTwoMinis_WithinPool`, `F187_Frenzy_StartsAndRestoresMusicAndPhysics`, plus the memory test with shop and Frenzy.

**By hand:** can two people use the shop at once? Is every combo clear when it happens? Does Frenzy feel strong but not automatic? Is there always something worth buying?

**Done when:** as M1, and a normal 8-wave run gives 2 to 4 Frenzies.

---

### M3. Full run: objectives, bosses, votes, difficulties

**The player gets:** the final 10 waves, Titan, three-phase boss, votes and 5 difficulties.

**Create:** `ScrapObjectives.cs`, `ScrapMutators.cs`, `ScrapObjectiveActors.cs`, `ScrapBossController.cs`, `ScrapVoteUI.cs`.

**Edit**

| File | Change | By |
|---|---|---|
| `ScrapWaveTable.cs`, `ScrapMatchEngine.cs` | Final waves, Endless, Vote phase, retries | Opus |
| `ScrapAllyPlanner.cs`, `ScrapEnemyBrain.cs` | Objectives, Titan, boss | Opus |
| `ScrapHud.cs`, `ScrapEnemyMeshFactory.cs` | Objective panel, boss bar, Titan, boss, truck | Astra |
| `MainMenuModeSelectorUI.cs` | Five difficulties | AGY |
| `en.json`, `ca.json` | Objectives, mutators, difficulties | AGY |

**Delegation:** Opus for objectives, bosses, mutators and Endless. Astra for boss, Titan, vehicles, zones and vote screen. AGY for menu, texts and balance on all five difficulties.

**Work order:** objectives one by one, Titan, mutators, difficulties, boss last. If time runs short, the first four are still a good milestone.

**EditMode**

| Test | Checks |
|---|---|
| `F187_FinalWaveTable_UsesAllObjectivesAndAllEnemies` | 8 and 10, Titan at 5, Boss at 10 |
| `F187_Pacing_IsBetween20And30Minutes` | Sum of target times |
| `F187_EachObjective_HasReachableWinAndLoss` | 8 × 2 cases |
| `F187_Votes_OfferThreeUnique_EveryTwoWaves` | Never repeated or adverse |
| `F187_EachMutator_ChangesOnlyItsDocumentedStats` | All 11 |
| `F187_Difficulty_RetriesAndScaling_MatchTable` | Unlimited, 3, 1, 0, 0 |
| `F187_Endless_100Waves_StayWithinBudgetAndPool` | No overflow |
| `F187_Boss_ChangesPhaseOnce_EvenWithHugeHit` | One hit cannot skip a phase |

**PlayMode:** `F187_Convoy_ReachesReactor_AndDealsDamage`, `F187_Escort_CompletesRoute_WithoutHittingReactor`, `F187_Territory_ContestedZoneDoesNotScore`, `F187_Fugitive_EscapeLosesWave`, `F187_TitanAndBoss_CannotBeRingedOutOrMoved`, `F187_BossFight_AllPhases_ToVictory`, `F187_Retry_CleansEnemiesPickupsAndEffects`, `F187_TenWaveRun_ZeroAssetDelta`.

**By hand:** one full Normal run with a timer; the first minutes of each difficulty; boss with 2 and with 4 players; do bots understand every objective?

**Done when:** as M1, and a real Normal run takes 20 to 30 minutes.

---

### M4. Online and polish

**The player gets:** 2–4 people online, Frenzy music, final visuals.

**Create:** `ScrapOnlineProtocol.cs`, `ScrapNetSync.cs`, `Resources/Audio/OST/Psx98/Psx98_ScrapFrenzy_OST.wav`.

**Edit**

| File | Change | By |
|---|---|---|
| `OnlineProtocol.cs`, `OnlineMultiplayerManager.cs`, `OnlineMatchSync.cs`, `PlayerInputs.cs` | Section 4.5 | Opus |
| `OnlineMenuUI.cs` | Mode, difficulty, colour | AGY |
| `GameModeConfig.cs` | `ScrapOnlineEnabled = true`, **last of all** | AGY |
| `PsxRetroAudioSynthesizer.cs`, `AudioManager.cs` | Frenzy track, smooth change | Astra |
| All SCRAP visuals | Final pass | Astra |

> In `TryGetRetroTrack`, an unknown name falls back to the lobby music. Add the `ScrapFrenzy` branch **before** the others, as was done for the podium.

**Delegation:** Opus for packets, sync and tests. Astra for music, sounds and silhouettes. AGY for the two-instance test, screenshots, build and release.

**EditMode**

| Test | Checks |
|---|---|
| `F187_ScrapPackets_RoundTrip` | All four |
| `F187_ScrapPackets_RejectTruncatedOversizedAndNaN` | Every possible cut |
| `F187_EnemySnapshot_32Enemies_StaysUnder1200Bytes` | 426 bytes expected |
| `F187_LobbyState_ScrapDifficulty_IsBackwardCompatible` | Old packet without the byte |
| `F187_ExistingOnlinePackets_KeepExactSize` | Snapshot, car and input |
| `F187_Commands_CannotSpendForOthers_OrTwice` | Slot by sender, repeats |

**PlayMode:** `F187_Client_MirrorsReactorEnemiesScrapAndPhase`, `F187_Client_PoolReuse_DoesNotSlide`, `F187_Client_ShopAndVote_WaitForHost`, `F187_RemotePlayer_CanUseTurbo`, `F187_LateLoader_ReceivesFullState`, `F187_Disconnect_HandsCarToCpu_AndShopStillCloses`, `F187_ReturnToLobby_AndPlaySecondMatch`, `F187_Client_ZeroAssetDelta`, `F187_CapturesAllScrapScreens_EnAndCa`.

**Screenshots** (Metal, using the existing capture helper): menu card, lobby, 10 enemies side by side, combat at maximum zoom, revive, shop, vote, Frenzy, Titan, each boss phase, victory and defeat. All in EN and CA.

**By hand:** two copies of the game on one machine, then two machines; 30 minutes without interruption; disconnect a client in combat, in the shop and in a vote; a match of each other online mode.

**Done when:** all tests pass, memory delta is 0 on host and client, and the full online run finishes with no visible difference in Reactor, scrap or phase.

---

## 6. Localization

- Use **explicit keys** (`scrap.enemy.tank`), not English sentences. They cannot clash with the existing texts.
- For numbers: `string.Format(LocalizationManager.Get("scrap.hud.wave", "WAVE {0} / {1}"), wave, total)`.
- Avoid the shape `TEXT (3/10)`. An existing rule for hat progress would try to translate it again.
- Refresh on `OnLanguageChanged`.
- Add the same keys to both files in the same commit. `F056_Localization_StrictKeyParity…` compares the number of keys and translates each one twice.

| Key | EN | CA |
|---|---|---|
| `SCRAP` (mode name) | SCRAP | FERRALLA |
| `SCRAPYARD` | SCRAPYARD | DEIXALLERIA |
| `scrap.reactor` | REACTOR | REACTOR |
| `scrap.hud.wave` | WAVE {0} / {1} | ONADA {0} / {1} |
| `scrap.frenzy` | FRENZY! | FRENESÍ! |
| `scrap.downed` | DOWN! HELP! | A TERRA! AJUDA! |
| `scrap.objective.elimination` | ELIMINATION | ELIMINACIÓ |
| `scrap.objective.defense` | DEFENSE | DEFENSA |
| `scrap.objective.survival` | SURVIVAL | SUPERVIVÈNCIA |
| `scrap.objective.interception` | INTERCEPTION | INTERCEPCIÓ |
| `scrap.objective.escort` | ESCORT | ESCORTA |
| `scrap.objective.territory` | TERRITORY | TERRITORI |
| `scrap.objective.hunt` | HUNT | CACERA |
| `scrap.objective.boss` | FINAL BOSS | CAP FINAL |
| `scrap.enemy.rookie` | ROOKIE | NOVELL |
| `scrap.enemy.sprinter` | SPRINTER | ESPRINTADOR |
| `scrap.enemy.hunter` | HUNTER | CAÇADOR |
| `scrap.enemy.kamikaze` | KAMIKAZE | KAMIKAZE |
| `scrap.enemy.tank` | TANK | TANC |
| `scrap.enemy.mechanic` | MECHANIC | MECÀNIC |
| `scrap.enemy.rammer` | RAMMER | ARIET |
| `scrap.enemy.guardian` | GUARDIAN | GUARDIÀ |
| `scrap.enemy.splitter` | SPLITTER | DIVISOR |
| `scrap.enemy.titan` | TITAN | TITÀ |
| `scrap.combo.sandwich` | SANDWICH! | ENTREPÀ! |
| `scrap.combo.pass` | ALLEY-OOP! | PASSADA! |
| `scrap.combo.pinball` | PINBALL! | PINBALL! |
| `scrap.combo.save` | SAVE! | PARADA! |
| `scrap.combo.domino` | DOMINO! | DÒMINO! |
| `scrap.combo.revenge` | REVENGE! | VENJANÇA! |
| `scrap.difficulty.normal` | NORMAL | NORMAL |
| `scrap.difficulty.hard` | HARD | DIFÍCIL |
| `scrap.difficulty.expert` | EXPERT | EXPERT |
| `scrap.difficulty.nightmare` | NIGHTMARE | MALSON |
| `scrap.difficulty.endless` | ENDLESS | SENSE FI |

A native speaker should check the Catalan. Upgrades, mutators and buttons follow the same pattern.

---

## 7. Visuals and memory

### 7.1 Silhouettes

The camera is 24–46 m high, so shape matters more than detail. The PSX shader snaps vertices to about 0.12 m, so **no important detail should be under 0.25 m**.

| Enemy | Shape | Colour |
|---|---|---|
| Rookie | Small square hatchback, one crooked headlight | Rust orange |
| Sprinter | Long flat wedge, huge rear wing | Electric yellow |
| Hunter | Pickup with forward horns | Purple |
| Kamikaze | Tiny car carrying a giant round bomb | Red and black |
| Tank | Wide block on tracks, plough blade | Olive |
| Mechanic | Van with a crane arm and a raised cross | White and green |
| Rammer | Arrow shape, one massive front spike | Crimson |
| Guardian | Low disc with a large dish on top | Cyan |
| Splitter | Two cars visibly welded together | Half pink, half green |
| Titan | Dumper three times the size, chimneys | Dark steel and hazard stripes |

### 7.2 Zero-leak rules

1. One palette texture (8 × 8, point filter), one normal material and one white "hit" material, owned by `ScrapEnemyMeshFactory`.
2. One mesh per type, built once. Pool members only change `sharedMesh`.
3. Never `.material` or `.mesh`; they make copies. To flash, swap `sharedMaterial` for 0.08 s.
4. Every `new Material`, `Mesh`, `Texture2D` or `PhysicMaterial` goes into `_ownedAssets` and is destroyed in `OnDestroy`.
5. Pools never grow during combat. If one is empty, delay the spawn.
6. SCRAP uses `ScrapFxPool`, not `SpawnDerbySparkBurst`.
7. HUD texts update only when the value changes, as `CrownRushManager` does.

---

## 8. Risks

| Risk | Effect | Mitigation |
|---|---|---|
| F-186 changes the same lines | Merge conflicts | Merge F-186 first; keep SCRAP edits in separate lines |
| Enemy physics feels weak against 1000 kg cars | Dull hits | Knockback is set by formula, not by mass; tune in M1 before adding enemy types |
| 30 enemies cost too much | Below 60 fps | Measure in M1; the limit of 24 is one constant |
| Players block the camera view of enemies | Unfair damage | Gate warnings, and arrows at the screen edge |
| A kinematic downed car is never released | Player stuck | Restore in one method, called from every exit; its own test |
| Items affect allies through a path not listed | Friendly fire | The M1 test covers all nine |
| Numbers are not fun | Long tuning | Everything is in tables; no logic changes needed |

---

## 9. What this plan has not verified

- Nothing was compiled or run. The code blocks are designs, not tested code.
- Balance and duration are arithmetic from the tables, not playtests.
- The 60 fps goal is an estimate until M1 measures it.
- Behaviour of `ProtocolVersion` in NGO 1.12 comes from general knowledge, not from a test.
- The roles of Opus and Astra are assumed from the brief.
