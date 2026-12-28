using System;
using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Core
{
    public readonly struct ScrapWaveGroup
    {
        public readonly ScrapEnemyKind Kind;
        public readonly int Count;

        public ScrapWaveGroup(ScrapEnemyKind kind, int count)
        {
            Kind = kind;
            Count = count;
        }
    }

    public readonly struct ScrapWaveSpec
    {
        public readonly int WaveNumber;
        public readonly ScrapObjective Objective;
        public readonly float TargetTimeSec;    // Plan 3.3 target pacing duration
        public readonly float DurationSec;      // Used by Survival / time limits
        public readonly float SpawnDurationSec; // Window over which spawns are paced
        public readonly int CompletionBonusScrap;
        public readonly ScrapWaveGroup[] Groups;

        public ScrapWaveSpec(
            int waveNumber,
            ScrapObjective objective,
            float targetTimeSec,
            float durationSec,
            float spawnDurationSec,
            int completionBonusScrap,
            ScrapWaveGroup[] groups)
        {
            WaveNumber = waveNumber;
            Objective = objective;
            TargetTimeSec = targetTimeSec;
            DurationSec = durationSec;
            SpawnDurationSec = spawnDurationSec;
            CompletionBonusScrap = completionBonusScrap;
            Groups = groups;
        }
    }

    public readonly struct ScrapScheduledSpawn
    {
        public readonly float TimeSec;
        public readonly ScrapEnemyKind Kind;
        public readonly int GateIndex;

        public ScrapScheduledSpawn(float timeSec, ScrapEnemyKind kind, int gateIndex)
        {
            TimeSec = timeSec;
            Kind = kind;
            GateIndex = gateIndex;
        }
    }

    /// <summary>
    /// F-187 (M3): Complete deterministic 10-wave run (Plan Section 3.3) covering all 8 objectives,
    /// Wave 5 Titan, Wave 10 Final Boss (THE SHREDDER), plus seeded Endless generator (wave 11+)
    /// and 1:1 exact Next-Wave Preview counts.
    /// </summary>
    public static class ScrapWaveTable
    {
        public const int CurrentTotalWaves = 10; // Full 10-wave run (M3)
        public const int CampaignFinaleTotalWaves = 3; // F-211: Curated 3-wave Campaign Stage 9 Boss Siege

        private static readonly ScrapWaveSpec[] CampaignFinaleWaves =
        {
            // Campaign Wave 1/3: Fast-paced Elimination warm-up (+60 bonus scrap for early Shop upgrades!)
            new ScrapWaveSpec(
                1, ScrapObjective.Elimination, 60f, 0f, 18f, 60,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 10),
                    new ScrapWaveGroup(ScrapEnemyKind.Sprinter, 4),
                    new ScrapWaveGroup(ScrapEnemyKind.Hunter, 2),
                    new ScrapWaveGroup(ScrapEnemyKind.Kamikaze, 2)
                }),
            // Campaign Wave 2/3: TITAN Mini-Boss Assault (+90 bonus scrap -> opens Mutator Vote + Boss Shop!)
            new ScrapWaveSpec(
                2, ScrapObjective.Elimination, 95f, 0f, 30f, 90,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Titan, 1),
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 8),
                    new ScrapWaveGroup(ScrapEnemyKind.Mechanic, 2),
                    new ScrapWaveGroup(ScrapEnemyKind.Kamikaze, 3),
                    new ScrapWaveGroup(ScrapEnemyKind.Rammer, 2)
                }),
            // Campaign Wave 3/3: FINAL BOSS — THE SHREDDER!
            new ScrapWaveSpec(
                3, ScrapObjective.Boss, 150f, 0f, 65f, 150,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Boss, 1),
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 8),
                    new ScrapWaveGroup(ScrapEnemyKind.Hunter, 4),
                    new ScrapWaveGroup(ScrapEnemyKind.Kamikaze, 4),
                    new ScrapWaveGroup(ScrapEnemyKind.Splitter, 2)
                })
        };

        private static readonly ScrapWaveSpec[] Waves =
        {
            // Wave 1: Elimination (75s) — 11 Rookie, 3 Sprinter, 2 Hunter paced over 26s (fair zero-upgrade opener!)
            new ScrapWaveSpec(
                1, ScrapObjective.Elimination, 75f, 0f, 26f, 35,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 11),
                    new ScrapWaveGroup(ScrapEnemyKind.Sprinter, 3),
                    new ScrapWaveGroup(ScrapEnemyKind.Hunter, 2)
                }),
            // Wave 2: Defense (80s) — 10 Rookie, 8 Sprinter, 4 Kamikaze, 2 Hunter
            new ScrapWaveSpec(
                2, ScrapObjective.Defense, 80f, 0f, 27f, 35,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 10),
                    new ScrapWaveGroup(ScrapEnemyKind.Sprinter, 8),
                    new ScrapWaveGroup(ScrapEnemyKind.Kamikaze, 4),
                    new ScrapWaveGroup(ScrapEnemyKind.Hunter, 2)
                }),
            // Wave 3: Survival (90s) — 12 Rookie, 6 Hunter, 8 Sprinter, 2 Rammer
            new ScrapWaveSpec(
                3, ScrapObjective.Survival, 90f, 90f, 70f, 40,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 12),
                    new ScrapWaveGroup(ScrapEnemyKind.Hunter, 6),
                    new ScrapWaveGroup(ScrapEnemyKind.Sprinter, 8),
                    new ScrapWaveGroup(ScrapEnemyKind.Rammer, 2)
                }),
            // Wave 4: Interception (100s) — 3 Convoy, 5 Hunter, 2 Mechanic, 7 Rookie
            new ScrapWaveSpec(
                4, ScrapObjective.Interception, 100f, 0f, 44f, 45,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Convoy, 3),
                    new ScrapWaveGroup(ScrapEnemyKind.Hunter, 5),
                    new ScrapWaveGroup(ScrapEnemyKind.Mechanic, 2),
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 7)
                }),
            // Wave 5: Elimination + TITAN (130s) — 1 Titan, 9 Rookie, 2 Mechanic, 4 Kamikaze
            new ScrapWaveSpec(
                5, ScrapObjective.Elimination, 130f, 0f, 36f, 50,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Titan, 1),
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 9),
                    new ScrapWaveGroup(ScrapEnemyKind.Mechanic, 2),
                    new ScrapWaveGroup(ScrapEnemyKind.Kamikaze, 4)
                }),
            // Wave 6: Escort (120s) — 5 Rammer, 6 Hunter, 6 Kamikaze, 7 Sprinter
            new ScrapWaveSpec(
                6, ScrapObjective.Escort, 120f, 0f, 74f, 55,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Rammer, 5),
                    new ScrapWaveGroup(ScrapEnemyKind.Hunter, 6),
                    new ScrapWaveGroup(ScrapEnemyKind.Kamikaze, 6),
                    new ScrapWaveGroup(ScrapEnemyKind.Sprinter, 7)
                }),
            // Wave 7: Territory (130s) — 2 Guardian, 6 Splitter, 6 Hunter, 7 Sprinter
            new ScrapWaveSpec(
                7, ScrapObjective.Territory, 130f, 180f, 62f, 60,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Guardian, 2),
                    new ScrapWaveGroup(ScrapEnemyKind.Splitter, 6),
                    new ScrapWaveGroup(ScrapEnemyKind.Hunter, 6),
                    new ScrapWaveGroup(ScrapEnemyKind.Sprinter, 7)
                }),
            // Wave 8: Hunt (120s) — 1 Fugitive, 3 Tank, 4 Rammer, 8 Sprinter, 2 Mechanic
            new ScrapWaveSpec(
                8, ScrapObjective.Hunt, 120f, 100f, 48f, 65,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Fugitive, 1),
                    new ScrapWaveGroup(ScrapEnemyKind.Tank, 3),
                    new ScrapWaveGroup(ScrapEnemyKind.Rammer, 4),
                    new ScrapWaveGroup(ScrapEnemyKind.Sprinter, 8),
                    new ScrapWaveGroup(ScrapEnemyKind.Mechanic, 2)
                }),
            // Wave 9: Defense (150s) — 3 Tank, 2 Guardian, 6 Splitter, 9 Kamikaze, 4 Rammer, 2 Mechanic
            new ScrapWaveSpec(
                9, ScrapObjective.Defense, 150f, 0f, 52f, 70,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Tank, 3),
                    new ScrapWaveGroup(ScrapEnemyKind.Guardian, 2),
                    new ScrapWaveGroup(ScrapEnemyKind.Splitter, 6),
                    new ScrapWaveGroup(ScrapEnemyKind.Kamikaze, 9),
                    new ScrapWaveGroup(ScrapEnemyKind.Rammer, 4),
                    new ScrapWaveGroup(ScrapEnemyKind.Mechanic, 2)
                }),
            // Wave 10: FINAL BOSS — THE SHREDDER (240s) — Boss, 10 Rookie, 6 Hunter, 7 Kamikaze, 3 Splitter
            new ScrapWaveSpec(
                10, ScrapObjective.Boss, 240f, 0f, 80f, 150,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Boss, 1),
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 10),
                    new ScrapWaveGroup(ScrapEnemyKind.Hunter, 6),
                    new ScrapWaveGroup(ScrapEnemyKind.Kamikaze, 7),
                    new ScrapWaveGroup(ScrapEnemyKind.Splitter, 3)
                })
        };

        /// <summary>
        /// Computes total estimated 10-wave Normal run time (combat + breaks + intros + 4 votes)
        /// for pacing validation (Plan 3.3 target: 20 to 30 minutes).
        /// </summary>
        public static float ComputeEstimatedTenWaveRunSeconds()
        {
            float combat = 0f;
            for (int i = 0; i < Waves.Length; i++)
                combat += Waves[i].TargetTimeSec;
            float breaks = 9f * ScrapMatchEngine.ShopDurationSec;
            float intros = 10f * ScrapMatchEngine.IntroDurationSec;
            float votes = 4f * ScrapMatchEngine.VoteDurationSec;
            return combat + breaks + intros + votes;
        }

        public static ScrapWaveSpec GetWaveSpec(int wave1Based, int matchSeed = 20261228, bool campaignFinale = false)
        {
            if (campaignFinale)
                return CampaignFinaleWaves[Mathf.Clamp(wave1Based - 1, 0, CampaignFinaleWaves.Length - 1)];

            if (wave1Based <= Waves.Length)
                return Waves[Mathf.Clamp(wave1Based - 1, 0, Waves.Length - 1)];

            return BuildEndlessWaveSpec(wave1Based, matchSeed);
        }

        /// <summary>
        /// Plan 3.3 Seeded Endless generator (wave 11+): rotates first 7 objectives with Boss every 10th wave,
        /// filling HP budget Σ HP = 4800 * 1.12^(w - 9) deterministically without overflowing pool caps!
        /// </summary>
        public static ScrapWaveSpec BuildEndlessWaveSpec(int wave1Based, int matchSeed)
        {
            int w = Mathf.Max(11, wave1Based);
            bool bossWave = (w % 10) == 0;
            ScrapObjective obj = bossWave
                ? ScrapObjective.Boss
                : (ScrapObjective)((w - 11) % 7);

            // Cap effective raw HP budget safely so wave 100 never spawns 10,000 units (per-wave HP multiplier already scales HP up!)
            double rawBudget = 5400.0 * Math.Pow(1.13, Math.Min(w - 9, 45));
            double perWaveHpScale = 1.0 + 0.10 * (w - 1);
            double baseHpPool = Math.Min(rawBudget / perWaveHpScale, 12000.0);

            var rng = new System.Random(unchecked(matchSeed + w * 9973));
            var counts = new int[(int)ScrapEnemyKind.EscortTruck + 1];

            if (bossWave)
            {
                counts[(int)ScrapEnemyKind.Boss] = 1;
                baseHpPool = Math.Max(600.0, baseHpPool - 3600.0);
            }
            else if (obj == ScrapObjective.Interception)
            {
                counts[(int)ScrapEnemyKind.Convoy] = ScrapObjectiveTracker.InterceptionTotalConvoys;
                baseHpPool = Math.Max(400.0, baseHpPool - 1080.0);
            }
            else if (obj == ScrapObjective.Hunt)
            {
                counts[(int)ScrapEnemyKind.Fugitive] = 1;
                baseHpPool = Math.Max(400.0, baseHpPool - 420.0);
            }
            else if ((w % 5) == 0)
            {
                counts[(int)ScrapEnemyKind.Titan] = 1;
                baseHpPool = Math.Max(400.0, baseHpPool - 900.0);
            }

            ScrapEnemyKind[] pool =
            {
                ScrapEnemyKind.Rookie, ScrapEnemyKind.Sprinter, ScrapEnemyKind.Hunter,
                ScrapEnemyKind.Kamikaze, ScrapEnemyKind.Tank, ScrapEnemyKind.Mechanic,
                ScrapEnemyKind.Rammer, ScrapEnemyKind.Guardian, ScrapEnemyKind.Splitter
            };

            int totalUnits = 0;
            const int maxUnitsPerEndlessWave = 48;
            int guard = 200;
            while (baseHpPool >= 60.0 && totalUnits < maxUnitsPerEndlessWave && guard-- > 0)
            {
                ScrapEnemyKind pick = pool[rng.Next(0, pool.Length)];
                // Cap support enemies to keep fights fun & balanced
                if ((pick == ScrapEnemyKind.Mechanic || pick == ScrapEnemyKind.Guardian) && counts[(int)pick] >= 3)
                    continue;
                if (pick == ScrapEnemyKind.Tank && counts[(int)pick] >= 5)
                    continue;

                float unitHp = ScrapCatalog.GetEnemy(pick).Hp;
                if (unitHp > baseHpPool && totalUnits >= 12) break;
                counts[(int)pick]++;
                baseHpPool -= unitHp;
                totalUnits++;
            }

            var groups = new List<ScrapWaveGroup>(10);
            for (int k = 0; k < counts.Length; k++)
            {
                if (counts[k] > 0) groups.Add(new ScrapWaveGroup((ScrapEnemyKind)k, counts[k]));
            }

            float duration = obj == ScrapObjective.Survival ? 90f : (obj == ScrapObjective.Territory ? 180f : 0f);
            float span = bossWave ? 95f : (obj == ScrapObjective.Survival ? 82f : 65f);
            int bonus = Mathf.Min(250, 75 + (w - 10) * 5);
            return new ScrapWaveSpec(w, obj, 140f, duration, span, bonus, groups.ToArray());
        }

        /// <summary>
        /// Builds a deterministic, seeded spawn schedule scaled by team size (1..4), difficulty,
        /// and active mutators (War Economy +20% count, Duplication 15% twin spawns).
        /// </summary>
        public static List<ScrapScheduledSpawn> BuildSpawnSchedule(
            int wave1Based,
            int teamSize,
            ScrapDifficulty difficulty,
            int matchSeed,
            ushort activeMutatorBits = 0,
            bool campaignFinale = false)
        {
            ScrapWaveSpec spec = GetWaveSpec(wave1Based, matchSeed, campaignFinale);
            ScrapDifficultyDef diff = ScrapCatalog.GetDifficulty(difficulty);
            ScrapMutatorModifiers mut = ScrapMutatorState.ComputeModifiersFromBits(activeMutatorBits);
            float earlyCountRamp = wave1Based <= 1 ? 0.84f : 1.00f;
            float countMult = ScrapCatalog.GetTeamCountScale(teamSize) * diff.EnemyCountMult * mut.EnemyCountMult * earlyCountRamp;
            // F-218: Never swap Wave 1 Rookies into lethal Rammers/Kamikazes before players have a single Shop visit!
            float effectiveSpecialSwap = wave1Based <= 1 ? 0f : (wave1Based == 2 ? diff.SpecialSwapFraction * 0.5f : diff.SpecialSwapFraction);

            var flatKinds = new List<ScrapEnemyKind>(72);
            var rng = new System.Random(unchecked(matchSeed * 7919 + wave1Based * 104729));

            for (int g = 0; g < spec.Groups.Length; g++)
            {
                ScrapWaveGroup grp = spec.Groups[g];
                bool fixedCount = ScrapCatalog.IsBossOrHeavyUnringoutable(grp.Kind)
                    || grp.Kind == ScrapEnemyKind.Convoy
                    || grp.Kind == ScrapEnemyKind.Fugitive;
                int scaled = fixedCount ? grp.Count : Mathf.Max(1, Mathf.RoundToInt(grp.Count * countMult));
                for (int k = 0; k < scaled; k++)
                {
                    ScrapEnemyKind kind = grp.Kind;
                    if (kind == ScrapEnemyKind.Rookie && effectiveSpecialSwap > 0f && rng.NextDouble() < effectiveSpecialSwap)
                    {
                        int roll = wave1Based == 2 ? rng.Next(0, 2) : rng.Next(0, 5);
                        switch (roll)
                        {
                            case 0: kind = ScrapEnemyKind.Sprinter; break;
                            case 1: kind = ScrapEnemyKind.Hunter; break;
                            case 2: kind = ScrapEnemyKind.Kamikaze; break;
                            case 3: kind = ScrapEnemyKind.Rammer; break;
                            default: kind = ScrapEnemyKind.Splitter; break;
                        }
                    }
                    flatKinds.Add(kind);

                    // Duplication mutator: 15% of regular enemies arrive with a twin!
                    if (!fixedCount && mut.EnemyTwinSpawnChance > 0f && rng.NextDouble() < mut.EnemyTwinSpawnChance)
                        flatKinds.Add(kind);
                }
            }

            // Deterministic Fisher-Yates shuffle on non-boss/non-special objective actors
            var specialEarly = new List<ScrapEnemyKind>(6);
            var regulars = new List<ScrapEnemyKind>(flatKinds.Count);
            var heavies = new List<ScrapEnemyKind>(12);
            for (int i = 0; i < flatKinds.Count; i++)
            {
                ScrapEnemyKind k = flatKinds[i];
                if (k == ScrapEnemyKind.Boss || k == ScrapEnemyKind.Titan || k == ScrapEnemyKind.Convoy || k == ScrapEnemyKind.Fugitive)
                    specialEarly.Add(k);
                else if (k == ScrapEnemyKind.Tank || k == ScrapEnemyKind.Guardian)
                    heavies.Add(k);
                else
                    regulars.Add(k);
            }

            for (int i = regulars.Count - 1; i > 0; i--)
            {
                int j = rng.Next(0, i + 1);
                ScrapEnemyKind tmp = regulars[i];
                regulars[i] = regulars[j];
                regulars[j] = tmp;
            }

            var ordered = new List<ScrapEnemyKind>(flatKinds.Count);
            ordered.AddRange(regulars);
            for (int h = 0; h < heavies.Count; h++)
            {
                int insertIdx = Mathf.Clamp(ordered.Count / 3 + h * 2, 0, ordered.Count);
                ordered.Insert(insertIdx, heavies[h]);
            }

            var schedule = new List<ScrapScheduledSpawn>(ordered.Count + specialEarly.Count);

            // Spawn Boss / Titan / Fugitive right at wave start; pace 3 Convoys at 1s, 14s, 27s so players can intercept!
            int convoyIndex = 0;
            for (int s = 0; s < specialEarly.Count; s++)
            {
                ScrapEnemyKind k = specialEarly[s];
                float t = k == ScrapEnemyKind.Convoy ? (1.0f + convoyIndex++ * 13.0f) : 0.4f;
                int gate = k == ScrapEnemyKind.Convoy ? ((convoyIndex * 3) % ScrapCatalog.SpawnGateCount) : 0;
                schedule.Add(new ScrapScheduledSpawn(t, k, gate));
            }

            float span = Mathf.Max(4f, spec.SpawnDurationSec);
            int total = ordered.Count;
            int prevGate = -1;
            for (int i = 0; i < total; i++)
            {
                float t;
                if (i < 3)
                    t = 0.35f + i * 0.45f;
                else
                    t = 1.8f + ((i - 2) / (float)Mathf.Max(1, total - 2)) * (span - 1.8f);

                int gate = rng.Next(0, ScrapCatalog.SpawnGateCount);
                if (gate == prevGate) gate = (gate + 1 + rng.Next(0, 3)) % ScrapCatalog.SpawnGateCount;
                prevGate = gate;

                schedule.Add(new ScrapScheduledSpawn(t, ordered[i], gate));
            }

            schedule.Sort((a, b) => a.TimeSec.CompareTo(b.TimeSec));
            return schedule;
        }

        /// <summary>
        /// Returns exact per-archetype spawn counts for the Shop Next-Wave Preview by summarizing
        /// the exact deterministic schedule that will spawn (guaranteed 1:1 parity!).
        /// </summary>
        public static List<ScrapWaveGroup> GetWavePreviewCounts(
            int wave1Based,
            int teamSize,
            ScrapDifficulty difficulty,
            int matchSeed,
            ushort activeMutatorBits = 0,
            bool campaignFinale = false)
        {
            List<ScrapScheduledSpawn> schedule = BuildSpawnSchedule(wave1Based, teamSize, difficulty, matchSeed, activeMutatorBits, campaignFinale);
            var counts = new int[(int)ScrapEnemyKind.EscortTruck + 1];
            for (int i = 0; i < schedule.Count; i++)
                counts[(int)schedule[i].Kind]++;

            ScrapEnemyKind[] displayOrder =
            {
                ScrapEnemyKind.Boss,
                ScrapEnemyKind.Titan,
                ScrapEnemyKind.Convoy,
                ScrapEnemyKind.Fugitive,
                ScrapEnemyKind.Tank,
                ScrapEnemyKind.Guardian,
                ScrapEnemyKind.Rammer,
                ScrapEnemyKind.Mechanic,
                ScrapEnemyKind.Splitter,
                ScrapEnemyKind.Kamikaze,
                ScrapEnemyKind.Hunter,
                ScrapEnemyKind.Sprinter,
                ScrapEnemyKind.Rookie,
                ScrapEnemyKind.Mini
            };

            var result = new List<ScrapWaveGroup>(10);
            for (int i = 0; i < displayOrder.Length; i++)
            {
                int c = counts[(int)displayOrder[i]];
                if (c > 0) result.Add(new ScrapWaveGroup(displayOrder[i], c));
            }
            return result;
        }
    }
}
