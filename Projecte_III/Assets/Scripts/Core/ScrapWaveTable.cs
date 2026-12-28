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
        public readonly float DurationSec;      // Used by Survival / time limits
        public readonly float SpawnDurationSec; // Window over which spawns are paced
        public readonly int CompletionBonusScrap;
        public readonly ScrapWaveGroup[] Groups;

        public ScrapWaveSpec(
            int waveNumber,
            ScrapObjective objective,
            float durationSec,
            float spawnDurationSec,
            int completionBonusScrap,
            ScrapWaveGroup[] groups)
        {
            WaveNumber = waveNumber;
            Objective = objective;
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
    /// F-187: Deterministic wave table & spawn schedule builder for FERRALLA / SCRAP.
    /// Milestone 1 ships a complete, balanced 5-wave co-op run covering Elimination, Defense, and Survival
    /// with Rookie, Sprinter, Hunter, Kamikaze, and Tank (extended cleanly in M2 and M3).
    /// </summary>
    public static class ScrapWaveTable
    {
        public const int CurrentTotalWaves = 5; // M1: 5 waves (M2 -> 8, M3 -> 10)

        private static readonly ScrapWaveSpec[] M1Waves =
        {
            // Wave 1: Elimination — Rookie warm-up
            new ScrapWaveSpec(
                1, ScrapObjective.Elimination, 0f, 26f, 30,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 10)
                }),
            // Wave 2: Defense — Protect the Reactor against fast Sprinters & Kamikazes
            new ScrapWaveSpec(
                2, ScrapObjective.Defense, 0f, 34f, 35,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 8),
                    new ScrapWaveGroup(ScrapEnemyKind.Sprinter, 6),
                    new ScrapWaveGroup(ScrapEnemyKind.Kamikaze, 2)
                }),
            // Wave 3: Survival (90s) — Continuous pressure from Rookies, Hunters & Sprinters
            new ScrapWaveSpec(
                3, ScrapObjective.Survival, 90f, 82f, 40,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 12),
                    new ScrapWaveGroup(ScrapEnemyKind.Hunter, 5),
                    new ScrapWaveGroup(ScrapEnemyKind.Sprinter, 7)
                }),
            // Wave 4: Elimination — Heavy Tanks join the fray
            new ScrapWaveSpec(
                4, ScrapObjective.Elimination, 0f, 38f, 45,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Tank, 2),
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 6),
                    new ScrapWaveGroup(ScrapEnemyKind.Hunter, 4)
                }),
            // Wave 5: Finale Defense — Full M1 combined assault
            new ScrapWaveSpec(
                5, ScrapObjective.Defense, 0f, 46f, 60,
                new[]
                {
                    new ScrapWaveGroup(ScrapEnemyKind.Tank, 3),
                    new ScrapWaveGroup(ScrapEnemyKind.Sprinter, 6),
                    new ScrapWaveGroup(ScrapEnemyKind.Kamikaze, 5),
                    new ScrapWaveGroup(ScrapEnemyKind.Rookie, 6)
                })
        };

        public static ScrapWaveSpec GetWaveSpec(int wave1Based)
        {
            int idx = Mathf.Clamp(wave1Based - 1, 0, M1Waves.Length - 1);
            return M1Waves[idx];
        }

        /// <summary>
        /// Builds a deterministic, seeded spawn schedule scaled by team size (2..4) and difficulty.
        /// </summary>
        public static List<ScrapScheduledSpawn> BuildSpawnSchedule(
            int wave1Based,
            int teamSize,
            ScrapDifficulty difficulty,
            int matchSeed)
        {
            ScrapWaveSpec spec = GetWaveSpec(wave1Based);
            ScrapDifficultyDef diff = ScrapCatalog.GetDifficulty(difficulty);
            float countMult = ScrapCatalog.GetTeamCountScale(teamSize) * diff.EnemyCountMult;

            var flatKinds = new List<ScrapEnemyKind>(48);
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
                    // On Hard+ swap a fraction of Rookies into faster/tougher specials
                    if (kind == ScrapEnemyKind.Rookie && diff.SpecialSwapFraction > 0f && rng.NextDouble() < diff.SpecialSwapFraction)
                    {
                        int roll = rng.Next(0, 3);
                        kind = roll == 0 ? ScrapEnemyKind.Sprinter : (roll == 1 ? ScrapEnemyKind.Hunter : ScrapEnemyKind.Kamikaze);
                    }
                    flatKinds.Add(kind);
                }
            }

            // Deterministic Fisher-Yates shuffle so waves mix archetypes smoothly while Tanks enter slightly later
            for (int i = flatKinds.Count - 1; i > 0; i--)
            {
                int j = rng.Next(0, i + 1);
                ScrapEnemyKind tmp = flatKinds[i];
                flatKinds[i] = flatKinds[j];
                flatKinds[j] = tmp;
            }

            // Push Tanks into the middle/back half of the spawn wave so wave 4/5 opens briskly before heavy arrivals
            var ordered = new List<ScrapEnemyKind>(flatKinds.Count);
            var heavies = new List<ScrapEnemyKind>(8);
            for (int i = 0; i < flatKinds.Count; i++)
            {
                if (flatKinds[i] == ScrapEnemyKind.Tank || flatKinds[i] == ScrapEnemyKind.Titan)
                    heavies.Add(flatKinds[i]);
                else
                    ordered.Add(flatKinds[i]);
            }
            for (int h = 0; h < heavies.Count; h++)
            {
                int insertIdx = Mathf.Clamp(ordered.Count / 2 + h * 2, 0, ordered.Count);
                ordered.Insert(insertIdx, heavies[h]);
            }

            var schedule = new List<ScrapScheduledSpawn>(ordered.Count);
            float span = Mathf.Max(4f, spec.SpawnDurationSec);
            int total = ordered.Count;
            int prevGate = -1;
            for (int i = 0; i < total; i++)
            {
                // Spawn first 2-3 enemies right away (0.3s..1.4s), then pace the rest smoothly across span
                float t;
                if (i < 3)
                    t = 0.25f + i * 0.45f;
                else
                    t = 1.6f + ((i - 2) / (float)Mathf.Max(1, total - 2)) * (span - 1.6f);

                int gate = rng.Next(0, ScrapCatalog.SpawnGateCount);
                if (gate == prevGate) gate = (gate + 1 + rng.Next(0, 3)) % ScrapCatalog.SpawnGateCount;
                prevGate = gate;

                schedule.Add(new ScrapScheduledSpawn(t, ordered[i], gate));
            }

            return schedule;
        }
    }
}
