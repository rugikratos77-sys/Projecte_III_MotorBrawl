using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum ScrapMutator : byte
    {
        Heavyweight = 0,
        WarEconomy = 1,
        LastChance = 2,
        Vampirism = 3,
        Duplication = 4,
        NoBrakes = 5,
        ProMechanics = 6,
        AllOrNothing = 7,
        // Nightmare-only adverse mutators (never offered in player votes!)
        RustyCore = 8,
        HotEngines = 9,
        ScrapTax = 10
    }

    public readonly struct ScrapMutatorDef
    {
        public readonly ScrapMutator Mutator;
        public readonly bool IsAdverse;
        public readonly string NameKey;
        public readonly string GainKey;
        public readonly string CostKey;
        public readonly string NameFallback;
        public readonly string GainFallback;
        public readonly string CostFallback;

        public ScrapMutatorDef(
            ScrapMutator mutator,
            bool isAdverse,
            string nameKey,
            string gainKey,
            string costKey,
            string nameFallback,
            string gainFallback,
            string costFallback)
        {
            Mutator = mutator;
            IsAdverse = isAdverse;
            NameKey = nameKey;
            GainKey = gainKey;
            CostKey = costKey;
            NameFallback = nameFallback;
            GainFallback = gainFallback;
            CostFallback = costFallback;
        }
    }

    public struct ScrapMutatorModifiers
    {
        public float PlayerImpactForceMult;
        public float EnemyKnockbackTakenMult;
        public float ScrapMult;
        public float EnemyCountMult;
        public float ReactorMaxHpMult;
        public bool HasLastChance;
        public float KillHealHp;
        public float HitLifestealPct;
        public float ReviveHpFraction;
        public bool DoubleItemBoxUses;
        public float EnemyTwinSpawnChance;
        public float PlayerSpeedMult;
        public float PlayerBrakeReverseMult;
        public float EnemySpeedMult;
        public float ReviveSpeedMult;
        public float ReactorRepairMult;
        public float AutoRespawnDurationSec;
        public float ComboEffectMult;
        public float NonComboDamageMult;

        public static ScrapMutatorModifiers Default => new ScrapMutatorModifiers
        {
            PlayerImpactForceMult = 1.0f,
            EnemyKnockbackTakenMult = 1.0f,
            ScrapMult = 1.0f,
            EnemyCountMult = 1.0f,
            ReactorMaxHpMult = 1.0f,
            HasLastChance = false,
            KillHealHp = 0f,
            HitLifestealPct = 0f,
            ReviveHpFraction = ScrapCatalog.ReviveHpFraction,
            DoubleItemBoxUses = false,
            EnemyTwinSpawnChance = 0f,
            PlayerSpeedMult = 1.0f,
            PlayerBrakeReverseMult = 1.0f,
            EnemySpeedMult = 1.0f,
            ReviveSpeedMult = 1.0f,
            ReactorRepairMult = 1.0f,
            AutoRespawnDurationSec = ScrapCatalog.AutoRespawnDurationSec,
            ComboEffectMult = 1.0f,
            NonComboDamageMult = 1.0f
        };
    }

    /// <summary>
    /// F-187 (M3): Pure deterministic Roguelite Mutator state (8 risk/reward player-voted mutators
    /// + 3 Nightmare adverse mutators), 1-of-3 non-repeating vote selection, tie-breaking, and stat modifiers.
    /// </summary>
    public sealed class ScrapMutatorState
    {
        public const int PlayerMutatorCount = 8;
        public const int TotalMutatorCount = 11;
        public const int VoteOptionCount = 3;

        private static readonly ScrapMutatorDef[] Defs =
        {
            new ScrapMutatorDef(ScrapMutator.Heavyweight, false,
                "scrap.mutator.heavyweight.name", "scrap.mutator.heavyweight.gain", "scrap.mutator.heavyweight.cost",
                "HEAVYWEIGHT", "+40% IMPACT FORCE", "ENEMIES -20% KNOCKBACK"),
            new ScrapMutatorDef(ScrapMutator.WarEconomy, false,
                "scrap.mutator.war_economy.name", "scrap.mutator.war_economy.gain", "scrap.mutator.war_economy.cost",
                "WAR ECONOMY", "+50% SCRAP", "+20% ENEMIES"),
            new ScrapMutatorDef(ScrapMutator.LastChance, false,
                "scrap.mutator.last_chance.name", "scrap.mutator.last_chance.gain", "scrap.mutator.last_chance.cost",
                "LAST CHANCE", "REACTOR SURVIVES AT 15% ONCE/WAVE", "REACTOR MAX HP -25%"),
            new ScrapMutatorDef(ScrapMutator.Vampirism, false,
                "scrap.mutator.vampirism.name", "scrap.mutator.vampirism.gain", "scrap.mutator.vampirism.cost",
                "VAMPIRISM", "KILLS HEAL +6 HP", "REVIVES GIVE 30% HP"),
            new ScrapMutatorDef(ScrapMutator.Duplication, false,
                "scrap.mutator.duplication.name", "scrap.mutator.duplication.gain", "scrap.mutator.duplication.cost",
                "DUPLICATION", "ITEM BOXES GIVE 2X USES", "15% ENEMIES SPAWN A TWIN"),
            new ScrapMutatorDef(ScrapMutator.NoBrakes, false,
                "scrap.mutator.no_brakes.name", "scrap.mutator.no_brakes.gain", "scrap.mutator.no_brakes.cost",
                "NO BRAKES", "PLAYERS +25% SPEED", "BRAKES 35%, ENEMIES +15% SPEED"),
            new ScrapMutatorDef(ScrapMutator.ProMechanics, false,
                "scrap.mutator.pro_mechanics.name", "scrap.mutator.pro_mechanics.gain", "scrap.mutator.pro_mechanics.cost",
                "PRO MECHANICS", "2X REVIVE SPEED, +50% REPAIR", "AUTO-RESPAWN TAKES 25s"),
            new ScrapMutatorDef(ScrapMutator.AllOrNothing, false,
                "scrap.mutator.all_or_nothing.name", "scrap.mutator.all_or_nothing.gain", "scrap.mutator.all_or_nothing.cost",
                "ALL OR NOTHING", "COMBO EFFECTS +50%", "NON-COMBO HITS -20%"),
            new ScrapMutatorDef(ScrapMutator.RustyCore, true,
                "scrap.mutator.rusty_core.name", "scrap.mutator.rusty_core.gain", "scrap.mutator.rusty_core.cost",
                "RUSTY CORE", "NIGHTMARE CURSE", "REACTOR MAX HP -30%"),
            new ScrapMutatorDef(ScrapMutator.HotEngines, true,
                "scrap.mutator.hot_engines.name", "scrap.mutator.hot_engines.gain", "scrap.mutator.hot_engines.cost",
                "HOT ENGINES", "NIGHTMARE CURSE", "ENEMIES +20% SPEED"),
            new ScrapMutatorDef(ScrapMutator.ScrapTax, true,
                "scrap.mutator.scrap_tax.name", "scrap.mutator.scrap_tax.gain", "scrap.mutator.scrap_tax.cost",
                "SCRAP TAX", "NIGHTMARE CURSE", "-25% SCRAP")
        };

        public ushort ActiveBits { get; private set; }
        public bool LastChanceUsedThisWave { get; set; }
        public bool IsVoteOpen { get; private set; }

        private readonly int[] _voteOptions = { -1, -1, -1 };
        private readonly int[] _playerVotes = { -1, -1, -1, -1 };

        public static ScrapMutatorDef GetDef(ScrapMutator mutator)
        {
            int idx = Mathf.Clamp((int)mutator, 0, Defs.Length - 1);
            return Defs[idx];
        }

        public static ScrapMutatorDef GetDef(int bitIndex)
        {
            return GetDef((ScrapMutator)Mathf.Clamp(bitIndex, 0, Defs.Length - 1));
        }

        public void Reset()
        {
            ActiveBits = 0;
            LastChanceUsedThisWave = false;
            IsVoteOpen = false;
            ClearVoteBuffers();
        }

        public void ClearVoteBuffers()
        {
            for (int i = 0; i < _voteOptions.Length; i++) _voteOptions[i] = -1;
            for (int i = 0; i < _playerVotes.Length; i++) _playerVotes[i] = -1;
        }

        public bool Has(ScrapMutator mutator) => (ActiveBits & (1 << (int)mutator)) != 0;

        public void Enable(ScrapMutator mutator)
        {
            ActiveBits |= (ushort)(1 << (int)mutator);
        }

        public void SetActiveBitsFromNetwork(ushort bits)
        {
            ActiveBits = (ushort)(bits & ((1 << TotalMutatorCount) - 1));
        }

        public int GetVoteOption(int index)
        {
            if (index < 0 || index >= _voteOptions.Length) return -1;
            return _voteOptions[index];
        }

        public int GetPlayerVote(int slot)
        {
            if (slot < 0 || slot >= _playerVotes.Length) return -1;
            return _playerVotes[slot];
        }

        public int RemainingUnchosenPlayerMutators()
        {
            int count = 0;
            for (int i = 0; i < PlayerMutatorCount; i++)
                if (!Has((ScrapMutator)i)) count++;
            return count;
        }

        /// <summary>
        /// Opens a 1-of-3 vote choosing strictly unchosen, non-adverse player mutators (0..7).
        /// Returns false if fewer than 1 player mutators remain unchosen.
        /// </summary>
        public bool OpenVote(int matchSeed, int completedWave)
        {
            ClearVoteBuffers();
            int[] pool = new int[PlayerMutatorCount];
            int poolCount = 0;
            for (int i = 0; i < PlayerMutatorCount; i++)
            {
                if (!Has((ScrapMutator)i))
                    pool[poolCount++] = i;
            }
            if (poolCount == 0)
            {
                IsVoteOpen = false;
                return false;
            }

            var rng = new System.Random(unchecked(matchSeed * 31337 + completedWave * 65521));
            for (int i = poolCount - 1; i > 0; i--)
            {
                int j = rng.Next(0, i + 1);
                int tmp = pool[i];
                pool[i] = pool[j];
                pool[j] = tmp;
            }

            int pick = Mathf.Min(VoteOptionCount, poolCount);
            for (int i = 0; i < pick; i++)
                _voteOptions[i] = pool[i];

            IsVoteOpen = true;
            return true;
        }

        public void OpenVoteFromNetwork(int opt0, int opt1, int opt2)
        {
            ClearVoteBuffers();
            _voteOptions[0] = opt0;
            _voteOptions[1] = opt1;
            _voteOptions[2] = opt2;
            IsVoteOpen = true;
        }

        public bool CastVote(int slot, int optionIndex)
        {
            if (!IsVoteOpen) return false;
            if (slot < 0 || slot >= _playerVotes.Length) return false;
            if (optionIndex < 0 || optionIndex >= VoteOptionCount) return false;
            if (_voteOptions[optionIndex] < 0) return false;

            _playerVotes[slot] = optionIndex;
            return true;
        }

        public int ResolveVote(int matchSeed, int completedWave)
        {
            if (!IsVoteOpen) return -1;

            int[] tallies = new int[VoteOptionCount];
            int validOptions = 0;
            for (int o = 0; o < VoteOptionCount; o++)
                if (_voteOptions[o] >= 0) validOptions++;

            if (validOptions == 0)
            {
                IsVoteOpen = false;
                return -1;
            }

            for (int p = 0; p < _playerVotes.Length; p++)
            {
                int v = _playerVotes[p];
                if (v >= 0 && v < VoteOptionCount && _voteOptions[v] >= 0)
                    tallies[v]++;
            }

            int maxVotes = -1;
            for (int o = 0; o < VoteOptionCount; o++)
            {
                if (_voteOptions[o] >= 0 && tallies[o] > maxVotes)
                    maxVotes = tallies[o];
            }

            int[] tied = new int[VoteOptionCount];
            int tiedCount = 0;
            for (int o = 0; o < VoteOptionCount; o++)
            {
                if (_voteOptions[o] >= 0 && tallies[o] == maxVotes)
                    tied[tiedCount++] = o;
            }

            var rng = new System.Random(unchecked(matchSeed * 49157 + completedWave * 12289));
            int winningOption = tied[rng.Next(0, tiedCount)];
            int winningBit = _voteOptions[winningOption];
            if (winningBit >= 0 && winningBit < PlayerMutatorCount)
                Enable((ScrapMutator)winningBit);

            IsVoteOpen = false;
            return winningBit;
        }

        /// <summary>
        /// Deterministically activates one unchosen Nightmare adverse mutator (bits 8..10).
        /// </summary>
        public int EnableRandomNightmareAdverse(int matchSeed, int stageIndex)
        {
            int[] pool = new int[3];
            int count = 0;
            for (int b = PlayerMutatorCount; b < TotalMutatorCount; b++)
            {
                if (!Has((ScrapMutator)b))
                    pool[count++] = b;
            }
            if (count == 0) return -1;

            var rng = new System.Random(unchecked(matchSeed * 9199 + stageIndex * 7907));
            int chosen = pool[rng.Next(0, count)];
            Enable((ScrapMutator)chosen);
            return chosen;
        }

        public ScrapMutatorModifiers ComputeModifiers()
        {
            return ComputeModifiersFromBits(ActiveBits);
        }

        public static ScrapMutatorModifiers ComputeModifiersFromBits(ushort bits)
        {
            ScrapMutatorModifiers m = ScrapMutatorModifiers.Default;

            if ((bits & (1 << (int)ScrapMutator.Heavyweight)) != 0)
            {
                m.PlayerImpactForceMult *= 1.40f;
                m.EnemyKnockbackTakenMult *= 0.80f;
            }
            if ((bits & (1 << (int)ScrapMutator.WarEconomy)) != 0)
            {
                m.ScrapMult *= 1.50f;
                m.EnemyCountMult *= 1.20f;
            }
            if ((bits & (1 << (int)ScrapMutator.LastChance)) != 0)
            {
                m.HasLastChance = true;
                m.ReactorMaxHpMult *= 0.75f;
            }
            if ((bits & (1 << (int)ScrapMutator.Vampirism)) != 0)
            {
                m.KillHealHp += 6.0f;
                m.HitLifestealPct += 0.08f;
                m.ReviveHpFraction = 0.30f;
            }
            if ((bits & (1 << (int)ScrapMutator.Duplication)) != 0)
            {
                m.DoubleItemBoxUses = true;
                m.EnemyTwinSpawnChance = 0.15f;
            }
            if ((bits & (1 << (int)ScrapMutator.NoBrakes)) != 0)
            {
                m.PlayerSpeedMult *= 1.25f;
                m.PlayerBrakeReverseMult *= 0.35f;
                m.EnemySpeedMult *= 1.15f;
            }
            if ((bits & (1 << (int)ScrapMutator.ProMechanics)) != 0)
            {
                m.ReviveSpeedMult *= 2.0f;
                m.ReactorRepairMult *= 1.50f;
                m.AutoRespawnDurationSec = 25.0f;
            }
            if ((bits & (1 << (int)ScrapMutator.AllOrNothing)) != 0)
            {
                m.ComboEffectMult *= 1.50f;
                m.NonComboDamageMult *= 0.80f;
            }
            if ((bits & (1 << (int)ScrapMutator.RustyCore)) != 0)
            {
                m.ReactorMaxHpMult *= 0.70f;
            }
            if ((bits & (1 << (int)ScrapMutator.HotEngines)) != 0)
            {
                m.EnemySpeedMult *= 1.20f;
            }
            if ((bits & (1 << (int)ScrapMutator.ScrapTax)) != 0)
            {
                m.ScrapMult *= 0.75f;
            }

            return m;
        }
    }
}
