using System;
using System.IO;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum ScrapNetEventType : byte
    {
        EnemyDied = 0,
        PickupSpawned = 1,
        PickupTaken = 2,
        PlayerDowned = 3,
        PlayerRevived = 4,
        Combo = 5,
        Explosion = 6,
        FrenzyStarted = 7,
        VoteOpened = 8,
        BossPhase = 9,
        BombHandedToEnemy = 10
    }

    public enum ScrapCommandType : byte
    {
        Buy = 0,
        Refund = 1,
        RefundAll = 2,
        RepairReactor = 3,
        Ready = 4,
        Vote = 5,
        HealCar = 6
    }

    [Flags]
    public enum ScrapEnemyNetFlags : byte
    {
        None = 0,
        Stunned = 1 << 0,
        Airborne = 1 << 1,
        Telegraphing = 1 << 2,
        Shielded = 1 << 3,
        Slipping = 1 << 4,
        Painted = 1 << 5,
        Healing = 1 << 6,
        AttackingReactor = 1 << 7
    }

    public struct ScrapPlayerNetState
    {
        public const int ByteSize = 14;

        public ushort Hp;
        public ushort MaxHp;
        public ushort Scrap;
        public byte StateBits;          // bit 0: Active, bit 1: Downed, bit 2: IsCpu, bit 3: TurboActive
        public byte ReviveProgressByte; // 0..255
        public byte AutoRespawnTenths;  // 0..255 (0.0..25.5s)
        public byte ReadyVoteBits;      // bit 0: Ready, bits 1..3: (ChosenVote + 1)
        public uint PackedUpgrades;     // 10 x 3 bits
    }

    /// <summary>
    /// F-187 (M4): Fixed 80-byte Host -> Client match state packet (10 Hz Unreliable + ReliableSequenced on phase change).
    /// </summary>
    public sealed class ScrapStatePacket
    {
        public const int ExactByteSize = 80;
        public const int MaxPlayers = 4;

        public uint Sequence;
        public ScrapPhase Phase;
        public byte Wave;
        public ScrapObjective Objective;
        public ScrapDifficulty Difficulty;
        public ushort ObjectiveProgressA;
        public ushort ObjectiveProgressB;
        public ushort PhaseTimeTenths;
        public ushort ReactorHp;
        public ushort ReactorMaxHp;
        public byte Rage;
        public byte FrenzyTimeTenths;
        public byte RetriesRemaining; // 255 = unlimited
        public byte VoteOptionsLeft;
        public ushort MutatorBits;
        public ScrapPlayerNetState[] Players = new ScrapPlayerNetState[MaxPlayers];

        public byte[] Serialize()
        {
            using (var ms = new MemoryStream(ExactByteSize))
            using (var w = new BinaryWriter(ms))
            {
                w.Write(Sequence);
                w.Write((byte)Phase);
                w.Write(Wave);
                w.Write((byte)Objective);
                w.Write((byte)Difficulty);
                w.Write(ObjectiveProgressA);
                w.Write(ObjectiveProgressB);
                w.Write(PhaseTimeTenths);
                w.Write(ReactorHp);
                w.Write(ReactorMaxHp);
                w.Write(Rage);
                w.Write(FrenzyTimeTenths);
                w.Write(RetriesRemaining);
                w.Write(VoteOptionsLeft);
                w.Write(MutatorBits);

                for (int i = 0; i < MaxPlayers; i++)
                {
                    ScrapPlayerNetState p = (Players != null && i < Players.Length) ? Players[i] : default;
                    w.Write(p.Hp);
                    w.Write(p.MaxHp);
                    w.Write(p.Scrap);
                    w.Write(p.StateBits);
                    w.Write(p.ReviveProgressByte);
                    w.Write(p.AutoRespawnTenths);
                    w.Write(p.ReadyVoteBits);
                    w.Write(p.PackedUpgrades);
                }

                return ms.ToArray();
            }
        }

        public static bool TryDeserialize(byte[] data, out ScrapStatePacket pkt)
        {
            pkt = new ScrapStatePacket();
            if (data == null || data.Length != ExactByteSize) return false;
            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms))
                {
                    pkt.Sequence = r.ReadUInt32();
                    pkt.Phase = (ScrapPhase)Mathf.Clamp(r.ReadByte(), 0, (int)ScrapPhase.Defeat);
                    pkt.Wave = (byte)Mathf.Max(1, r.ReadByte());
                    pkt.Objective = (ScrapObjective)Mathf.Clamp(r.ReadByte(), 0, (int)ScrapObjective.Boss);
                    pkt.Difficulty = (ScrapDifficulty)Mathf.Clamp(r.ReadByte(), 0, (int)ScrapDifficulty.Endless);
                    pkt.ObjectiveProgressA = r.ReadUInt16();
                    pkt.ObjectiveProgressB = r.ReadUInt16();
                    pkt.PhaseTimeTenths = r.ReadUInt16();
                    pkt.ReactorHp = r.ReadUInt16();
                    pkt.ReactorMaxHp = (ushort)Mathf.Max(1, r.ReadUInt16());
                    pkt.Rage = (byte)Mathf.Clamp(r.ReadByte(), 0, 100);
                    pkt.FrenzyTimeTenths = r.ReadByte();
                    pkt.RetriesRemaining = r.ReadByte();
                    pkt.VoteOptionsLeft = r.ReadByte();
                    pkt.MutatorBits = (ushort)(r.ReadUInt16() & ((1 << ScrapMutatorState.TotalMutatorCount) - 1));

                    for (int i = 0; i < MaxPlayers; i++)
                    {
                        pkt.Players[i] = new ScrapPlayerNetState
                        {
                            Hp = r.ReadUInt16(),
                            MaxHp = (ushort)Mathf.Max(1, r.ReadUInt16()),
                            Scrap = r.ReadUInt16(),
                            StateBits = r.ReadByte(),
                            ReviveProgressByte = r.ReadByte(),
                            AutoRespawnTenths = r.ReadByte(),
                            ReadyVoteBits = r.ReadByte(),
                            PackedUpgrades = r.ReadUInt32()
                        };
                    }
                    return true;
                }
            }
            catch
            {
                pkt = new ScrapStatePacket();
                return false;
            }
        }
    }

    public struct ScrapEnemyNetEntry
    {
        public const int ByteSize = 13;

        public byte PoolIndex;
        public ScrapEnemyKind Kind;     // 4 bits (0..15)
        public byte Generation;         // 4 bits (0..15) — teleports client on pool reuse!
        public ScrapEnemyNetFlags Flags;
        public short Xcm;
        public short Ycm;
        public short Zcm;
        public byte YawByte;            // 0..255 -> 0..360 deg
        public byte HpFractionByte;     // 0..255 -> 0..1
        public sbyte VelXQuarter;       // 0.25 m/s steps
        public sbyte VelZQuarter;       // 0.25 m/s steps

        public Vector3 GetPosition() => new Vector3(Xcm * 0.01f, Ycm * 0.01f, Zcm * 0.01f);
        public Quaternion GetRotation() => Quaternion.Euler(0f, (YawByte / 256f) * 360f, 0f);
        public Vector3 GetVelocity() => new Vector3(VelXQuarter * 0.25f, 0f, VelZQuarter * 0.25f);

        public static short QuantizeCm(float meters)
        {
            if (float.IsNaN(meters) || float.IsInfinity(meters)) return 0;
            return (short)Mathf.Clamp(Mathf.RoundToInt(meters * 100f), -32000, 32000);
        }

        public static sbyte QuantizeQuarterSpeed(float mps)
        {
            if (float.IsNaN(mps) || float.IsInfinity(mps)) return 0;
            return (sbyte)Mathf.Clamp(Mathf.RoundToInt(mps * 4f), -127, 127);
        }

        public static byte QuantizeYaw(float eulerY)
        {
            if (float.IsNaN(eulerY) || float.IsInfinity(eulerY)) return 0;
            float norm = ((eulerY % 360f) + 360f) % 360f;
            return (byte)(Mathf.RoundToInt((norm / 360f) * 256f) & 0xFF);
        }
    }

    /// <summary>
    /// F-187 (M4): Host -> Client enemy pool snapshot (10 + 13 * count bytes; max 32 enemies = 426 bytes < 1200 B MTU!).
    /// </summary>
    public sealed class ScrapEnemySnapshotPacket
    {
        public const int HeaderBytes = 10;
        public const int MaxEnemies = ScrapCatalog.EnemyPoolCapacity; // 32
        public const int MaxByteSize = HeaderBytes + MaxEnemies * ScrapEnemyNetEntry.ByteSize; // 426 bytes!

        public uint Sequence;
        public uint HostTimeMs;
        public byte Wave;
        public byte Count;
        public ScrapEnemyNetEntry[] Enemies = new ScrapEnemyNetEntry[MaxEnemies];

        public byte[] Serialize()
        {
            byte c = (byte)Mathf.Clamp(Count, 0, MaxEnemies);
            using (var ms = new MemoryStream(HeaderBytes + c * ScrapEnemyNetEntry.ByteSize))
            using (var w = new BinaryWriter(ms))
            {
                w.Write(Sequence);
                w.Write(HostTimeMs);
                w.Write(Wave);
                w.Write(c);

                for (int i = 0; i < c; i++)
                {
                    ScrapEnemyNetEntry e = (Enemies != null && i < Enemies.Length) ? Enemies[i] : default;
                    w.Write(e.PoolIndex);
                    byte kindGen = (byte)(((int)e.Kind & 0x0F) | ((e.Generation & 0x0F) << 4));
                    w.Write(kindGen);
                    w.Write((byte)e.Flags);
                    w.Write(e.Xcm);
                    w.Write(e.Ycm);
                    w.Write(e.Zcm);
                    w.Write(e.YawByte);
                    w.Write(e.HpFractionByte);
                    w.Write(e.VelXQuarter);
                    w.Write(e.VelZQuarter);
                }
                return ms.ToArray();
            }
        }

        public static bool TryDeserialize(byte[] data, out ScrapEnemySnapshotPacket pkt)
        {
            pkt = new ScrapEnemySnapshotPacket();
            if (data == null || data.Length < HeaderBytes || data.Length > MaxByteSize) return false;
            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms))
                {
                    pkt.Sequence = r.ReadUInt32();
                    pkt.HostTimeMs = r.ReadUInt32();
                    pkt.Wave = r.ReadByte();
                    byte count = r.ReadByte();
                    if (count > MaxEnemies) return false;
                    int expectedLen = HeaderBytes + count * ScrapEnemyNetEntry.ByteSize;
                    if (data.Length != expectedLen) return false;

                    pkt.Count = count;
                    for (int i = 0; i < count; i++)
                    {
                        byte poolIdx = (byte)Mathf.Clamp(r.ReadByte(), 0, MaxEnemies - 1);
                        byte kindGen = r.ReadByte();
                        var kind = (ScrapEnemyKind)Mathf.Clamp(kindGen & 0x0F, 0, (int)ScrapEnemyKind.EscortTruck);
                        byte gen = (byte)((kindGen >> 4) & 0x0F);
                        var flags = (ScrapEnemyNetFlags)r.ReadByte();
                        short x = r.ReadInt16();
                        short y = r.ReadInt16();
                        short z = r.ReadInt16();
                        byte yaw = r.ReadByte();
                        byte hpFrac = r.ReadByte();
                        sbyte vx = r.ReadSByte();
                        sbyte vz = r.ReadSByte();

                        pkt.Enemies[i] = new ScrapEnemyNetEntry
                        {
                            PoolIndex = poolIdx,
                            Kind = kind,
                            Generation = gen,
                            Flags = flags,
                            Xcm = x,
                            Ycm = y,
                            Zcm = z,
                            YawByte = yaw,
                            HpFractionByte = hpFrac,
                            VelXQuarter = vx,
                            VelZQuarter = vz
                        };
                    }
                    return true;
                }
            }
            catch
            {
                pkt = new ScrapEnemySnapshotPacket();
                return false;
            }
        }
    }

    /// <summary>
    /// F-187 (M4): Fixed 13-byte ReliableSequenced Host -> Client gameplay event packet.
    /// </summary>
    public struct ScrapEventPacket
    {
        public const int ExactByteSize = 13;

        public ScrapNetEventType EventType;
        public byte ArgA;
        public byte ArgB;
        public ushort Value;
        public ushort Sequence;
        public short PosXcm;
        public short PosYcm;
        public short PosZcm;

        public Vector3 GetPosition() => new Vector3(PosXcm * 0.01f, PosYcm * 0.01f, PosZcm * 0.01f);

        public void SetPosition(Vector3 worldPos)
        {
            PosXcm = ScrapEnemyNetEntry.QuantizeCm(worldPos.x);
            PosYcm = ScrapEnemyNetEntry.QuantizeCm(worldPos.y);
            PosZcm = ScrapEnemyNetEntry.QuantizeCm(worldPos.z);
        }

        public byte[] Serialize()
        {
            using (var ms = new MemoryStream(ExactByteSize))
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)EventType);
                w.Write(ArgA);
                w.Write(ArgB);
                w.Write(Value);
                w.Write(Sequence);
                w.Write(PosXcm);
                w.Write(PosYcm);
                w.Write(PosZcm);
                return ms.ToArray();
            }
        }

        public static bool TryDeserialize(byte[] data, out ScrapEventPacket pkt)
        {
            pkt = default;
            if (data == null || data.Length != ExactByteSize) return false;
            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms))
                {
                    byte rawType = r.ReadByte();
                    if (rawType > (byte)ScrapNetEventType.BombHandedToEnemy) return false;
                    pkt.EventType = (ScrapNetEventType)rawType;
                    pkt.ArgA = r.ReadByte();
                    pkt.ArgB = r.ReadByte();
                    pkt.Value = r.ReadUInt16();
                    pkt.Sequence = r.ReadUInt16();
                    pkt.PosXcm = r.ReadInt16();
                    pkt.PosYcm = r.ReadInt16();
                    pkt.PosZcm = r.ReadInt16();
                    return true;
                }
            }
            catch
            {
                pkt = default;
                return false;
            }
        }
    }

    /// <summary>
    /// F-187 (M4): Fixed 6-byte ReliableSequenced Client -> Host command packet (Buy/Refund/Repair/Ready/Vote).
    /// Note: Player slot is NEVER trusted from the wire — Host ALWAYS resolves slot from senderClientId!
    /// </summary>
    public struct ScrapCommandPacket
    {
        public const int ExactByteSize = 6;

        public ScrapCommandType CommandType;
        public byte Argument;
        public ushort Amount;
        public ushort Sequence;

        public byte[] Serialize()
        {
            using (var ms = new MemoryStream(ExactByteSize))
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)CommandType);
                w.Write(Argument);
                w.Write(Amount);
                w.Write(Sequence);
                return ms.ToArray();
            }
        }

        public static bool TryDeserialize(byte[] data, out ScrapCommandPacket pkt)
        {
            pkt = default;
            if (data == null || data.Length != ExactByteSize) return false;
            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms))
                {
                    byte rawType = r.ReadByte();
                    if (rawType > (byte)ScrapCommandType.HealCar) return false;
                    pkt.CommandType = (ScrapCommandType)rawType;
                    pkt.Argument = r.ReadByte();
                    pkt.Amount = r.ReadUInt16();
                    pkt.Sequence = r.ReadUInt16();
                    return true;
                }
            }
            catch
            {
                pkt = default;
                return false;
            }
        }
    }

    /// <summary>
    /// F-187 (M4): Host-side command replay/dedup & sender-authority validator.
    /// Ensures a client can NEVER spend another player's wallet and repeated sequence numbers are ignored cleanly.
    /// </summary>
    public sealed class ScrapCommandValidator
    {
        private readonly ushort[] _lastSequence = new ushort[ScrapMatchEngine.MaxPlayers];
        private readonly bool[] _hasSequence = new bool[ScrapMatchEngine.MaxPlayers];

        public void Reset()
        {
            Array.Clear(_lastSequence, 0, _lastSequence.Length);
            Array.Clear(_hasSequence, 0, _hasSequence.Length);
        }

        public bool TryAcceptCommand(int verifiedSenderSlot, ScrapCommandPacket cmd)
        {
            if (verifiedSenderSlot < 0 || verifiedSenderSlot >= ScrapMatchEngine.MaxPlayers)
                return false;
            if (cmd.Sequence == 0)
                return false;

            if (_hasSequence[verifiedSenderSlot])
            {
                // Reject duplicate or older sequence (wrapping safely across ushort boundary)
                ushort diff = (ushort)(cmd.Sequence - _lastSequence[verifiedSenderSlot]);
                if (diff == 0 || diff >= 32768)
                    return false;
            }

            _hasSequence[verifiedSenderSlot] = true;
            _lastSequence[verifiedSenderSlot] = cmd.Sequence;
            return true;
        }
    }
}
