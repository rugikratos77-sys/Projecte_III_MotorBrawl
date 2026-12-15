using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MotorBrawl.Core
{
    public sealed class DiscoveredServerInfo
    {
        public string ServerId;
        public string RoomName;
        public string HostAddress;
        public ushort GamePort;
        public MatchMode Mode;
        public int CurrentPlayers;
        public int MaxPlayers;
        public bool InProgress;
        public long LastSeenUtcTicks;

        public string EndpointKey => $"{HostAddress}:{GamePort}";
    }

    /// <summary>
    /// Compact UDP LAN discovery beacon encoder/decoder and live server-list registry.
    /// </summary>
    public static class LanDiscoveryProtocol
    {
        public const int DefaultDiscoveryPort = 47777;
        public const ushort DefaultGamePort = 7777;
        private const string MagicHeader = "MBRAWL1";

        public static byte[] EncodeBeacon(
            string serverId,
            string roomName,
            ushort gamePort,
            MatchMode mode,
            int currentPlayers,
            int maxPlayers,
            bool inProgress)
        {
            string safeId = Sanitize(serverId, "srv");
            string safeName = Sanitize(roomName, "MotorBrawl Room");
            string payload = $"{MagicHeader}|{safeId}|{safeName}|{gamePort}|{(int)mode}|{currentPlayers}|{maxPlayers}|{(inProgress ? 1 : 0)}";
            return Encoding.UTF8.GetBytes(payload);
        }

        public static bool TryDecodeBeacon(byte[] bytes, int length, string senderAddress, long nowUtcTicks, out DiscoveredServerInfo info)
        {
            info = null;
            if (bytes == null || length <= 0 || length > bytes.Length) return false;

            string text;
            try
            {
                text = Encoding.UTF8.GetString(bytes, 0, length);
            }
            catch
            {
                return false;
            }

            string[] parts = text.Split('|');
            if (parts.Length < 8 || parts[0] != MagicHeader)
                return false;

            if (!ushort.TryParse(parts[3], out ushort port) || port == 0) return false;
            if (!int.TryParse(parts[4], out int modeInt)) return false;
            if (!int.TryParse(parts[5], out int curPlayers)) return false;
            if (!int.TryParse(parts[6], out int maxPlayers)) return false;
            if (!int.TryParse(parts[7], out int inProgInt)) return false;

            info = new DiscoveredServerInfo
            {
                ServerId = parts[1],
                RoomName = parts[2],
                HostAddress = string.IsNullOrEmpty(senderAddress) ? "127.0.0.1" : senderAddress,
                GamePort = port,
                Mode = (MatchMode)Mathf.Clamp(modeInt, 0, 3),
                CurrentPlayers = Mathf.Clamp(curPlayers, 0, 4),
                MaxPlayers = Mathf.Clamp(maxPlayers, 1, 4),
                InProgress = inProgInt != 0,
                LastSeenUtcTicks = nowUtcTicks
            };
            return true;
        }

        private static string Sanitize(string value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            string cleaned = value.Replace("|", " ").Replace("\r", "").Replace("\n", "").Trim();
            if (cleaned.Length > 32) cleaned = cleaned.Substring(0, 32);
            return string.IsNullOrEmpty(cleaned) ? fallback : cleaned;
        }
    }

    public sealed class ServerListRegistry
    {
        private readonly Dictionary<string, DiscoveredServerInfo> _servers = new Dictionary<string, DiscoveredServerInfo>();

        public int Count => _servers.Count;

        public void Upsert(DiscoveredServerInfo info)
        {
            if (info == null || string.IsNullOrEmpty(info.HostAddress)) return;
            _servers[info.EndpointKey] = info;
        }

        public int PruneExpired(long nowUtcTicks, double timeoutSeconds = 4.5)
        {
            long maxAgeTicks = TimeSpan.FromSeconds(Math.Max(0.5, timeoutSeconds)).Ticks;
            var toRemove = new List<string>();
            foreach (var kv in _servers)
            {
                if (nowUtcTicks - kv.Value.LastSeenUtcTicks > maxAgeTicks)
                    toRemove.Add(kv.Key);
            }
            foreach (string key in toRemove)
                _servers.Remove(key);
            return toRemove.Count;
        }

        public List<DiscoveredServerInfo> GetSnapshot()
        {
            var list = new List<DiscoveredServerInfo>(_servers.Values);
            list.Sort((a, b) => string.CompareOrdinal(a.RoomName, b.RoomName));
            return list;
        }

        public void Clear()
        {
            _servers.Clear();
        }
    }

    public sealed class OnlineSlotInfo
    {
        public int SlotIndex;
        public ulong ClientId;
        public bool Occupied;
        public string PlayerName = "";
        public int ColorIndex;
        public HatId Hat = HatId.None;
        public bool Ready;
    }

    public sealed class OnlineLobbyState
    {
        public const int MaxSlots = 4;

        /// <summary>
        /// F-144: Curated high-contrast arcade paint order matching OnlineCarColorUtility's 12-color catalog
        /// (7=Red, 0=Blue, 11=Yellow, 4=Green, 8=Turquoise, 6=Pink, 5=Orange, 10=White, 9=Violet).
        /// Skips dark/drab 1=Cars_BlueDark (reads nearly black under PSX lighting), 2=Cars_Brown, and 3=Cars_Gray
        /// so Online CPU bots and newly joining players always spawn with vivid, unmistakable colors.
        /// </summary>
        public static readonly int[] VibrantColorPreferenceOrder = { 7, 0, 11, 4, 8, 6, 5, 10, 9 };

        public string RoomName = "MotorBrawl Room";
        public MatchMode Mode = MatchMode.Deathmatch;
        public ArenaMapType MapType = ArenaMapType.Road;
        public RaceMapType RaceMapType = RaceMapType.CoastalCircuit;
        public bool RandomMatchEnabled;
        public HotPotatoExplosionRule HotPotatoRule = HotPotatoExplosionRule.EliminateHolder;
        public float BombDuration = GameModeConfig.DefaultBombDuration;
        public ushort CrownRushTargetScore = GameModeConfig.DefaultCrownRushTarget;
        public byte AiPlayerCount = (byte)GameModeConfig.DefaultAiPlayers;
        public bool ChatTtsEnabled = true;
        public OnlineSlotInfo[] Slots = new OnlineSlotInfo[MaxSlots];

        public OnlineLobbyState()
        {
            for (int i = 0; i < MaxSlots; i++)
            {
                Slots[i] = new OnlineSlotInfo
                {
                    SlotIndex = i,
                    ColorIndex = VibrantColorPreferenceOrder[i % VibrantColorPreferenceOrder.Length]
                };
            }
        }

        private int PickUnusedVibrantColor(int fallbackSlotIndex)
        {
            var used = new HashSet<int>();
            for (int i = 0; i < MaxSlots; i++)
            {
                if (Slots[i] != null && Slots[i].Occupied)
                    used.Add(Slots[i].ColorIndex);
            }
            for (int k = 0; k < VibrantColorPreferenceOrder.Length; k++)
            {
                int pref = VibrantColorPreferenceOrder[k];
                if (!used.Contains(pref))
                    return pref;
            }
            return VibrantColorPreferenceOrder[fallbackSlotIndex % VibrantColorPreferenceOrder.Length];
        }

        public int OccupiedCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < MaxSlots; i++)
                    if (Slots[i].Occupied) c++;
                return c;
            }
        }

        public int AssignClient(ulong clientId, string playerName, HatId hat, int colorIndex = -1)
        {
            int existing = FindSlotByClientId(clientId);
            if (existing >= 0) return existing;

            for (int i = 0; i < MaxSlots; i++)
            {
                if (!Slots[i].Occupied)
                {
                    int resolvedColor = colorIndex >= 0 ? colorIndex : PickUnusedVibrantColor(i);
                    Slots[i].Occupied = true;
                    Slots[i].ClientId = clientId;
                    Slots[i].PlayerName = string.IsNullOrWhiteSpace(playerName) ? $"Player {i + 1}" : playerName;
                    Slots[i].Hat = hat;
                    Slots[i].ColorIndex = resolvedColor;
                    Slots[i].Ready = i == 0;
                    return i;
                }
            }
            return -1;
        }

        public void EnsureDistinctBotColors(int paletteCount)
        {
            if (paletteCount <= 0) return;

            var used = new HashSet<int>();
            for (int i = 0; i < MaxSlots; i++)
            {
                if (Slots[i].Occupied)
                {
                    int normalized = ((Slots[i].ColorIndex % paletteCount) + paletteCount) % paletteCount;
                    Slots[i].ColorIndex = normalized;
                    used.Add(normalized);
                }
            }

            for (int i = 0; i < MaxSlots; i++)
            {
                if (Slots[i].Occupied) continue;

                int chosen = -1;
                if (paletteCount >= 12)
                {
                    for (int k = 0; k < VibrantColorPreferenceOrder.Length; k++)
                    {
                        int pref = VibrantColorPreferenceOrder[k];
                        if (pref < paletteCount && !used.Contains(pref))
                        {
                            chosen = pref;
                            break;
                        }
                    }
                }

                if (chosen < 0)
                {
                    int candidate = ((Slots[i].ColorIndex % paletteCount) + paletteCount) % paletteCount;
                    for (int offset = 0; offset < paletteCount; offset++)
                    {
                        int probe = (candidate + offset) % paletteCount;
                        if (!used.Contains(probe))
                        {
                            chosen = probe;
                            break;
                        }
                    }
                    if (chosen < 0) chosen = candidate;
                }

                Slots[i].ColorIndex = chosen;
                used.Add(chosen);
            }
        }

        public bool RemoveClient(ulong clientId)
        {
            int idx = FindSlotByClientId(clientId);
            if (idx < 0) return false;
            Slots[idx].Occupied = false;
            Slots[idx].ClientId = 0;
            Slots[idx].PlayerName = "";
            Slots[idx].Hat = HatId.None;
            Slots[idx].Ready = false;
            return true;
        }

        /// <summary>
        /// F-141: Compacts occupied human slots to contiguous indices 0..OccupiedCount-1 while preserving
        /// each player's ClientId, ColorIndex, Hat, and Ready state (safe to call in Lobby before match launch
        /// so Race Mode, Derby/Toilet Arena, and HUD never see holes from a departed middle slot!).
        /// </summary>
        public void CompactOccupiedSlots()
        {
            int write = 0;
            for (int read = 0; read < MaxSlots; read++)
            {
                if (!Slots[read].Occupied) continue;
                if (write != read)
                {
                    var dst = Slots[write];
                    var src = Slots[read];
                    dst.Occupied = true;
                    dst.ClientId = src.ClientId;
                    dst.ColorIndex = src.ColorIndex;
                    dst.Hat = src.Hat;
                    dst.Ready = src.Ready;
                    bool wasDefaultName = string.IsNullOrWhiteSpace(src.PlayerName) || src.PlayerName == $"Player {read + 1}";
                    dst.PlayerName = wasDefaultName ? $"Player {write + 1}" : src.PlayerName;

                    src.Occupied = false;
                    src.ClientId = 0;
                    src.PlayerName = "";
                    src.Hat = HatId.None;
                    src.Ready = false;
                }
                write++;
            }
        }

        public int FindSlotByClientId(ulong clientId)
        {
            for (int i = 0; i < MaxSlots; i++)
            {
                if (Slots[i].Occupied && Slots[i].ClientId == clientId)
                    return i;
            }
            return -1;
        }

        public byte[] Serialize()
        {
            using (var ms = new MemoryStream(256))
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(RoomName ?? "MotorBrawl Room");
                w.Write((byte)Mode);
                w.Write((byte)HotPotatoRule);
                w.Write(BombDuration);
                w.Write((byte)MaxSlots);
                for (int i = 0; i < MaxSlots; i++)
                {
                    var s = Slots[i];
                    w.Write((byte)s.SlotIndex);
                    w.Write(s.ClientId);
                    w.Write(s.Occupied);
                    w.Write(s.PlayerName ?? "");
                    w.Write((byte)s.ColorIndex);
                    w.Write((byte)s.Hat);
                    w.Write(s.Ready);
                }
                w.Write(CrownRushTargetScore);
                w.Write((byte)MapType);
                w.Write(AiPlayerCount);
                w.Write(ChatTtsEnabled);
                w.Write((byte)RaceMapType);
                w.Write(RandomMatchEnabled);
                return ms.ToArray();
            }
        }

        public static OnlineLobbyState Deserialize(byte[] data)
        {
            var state = new OnlineLobbyState();
            if (data == null || data.Length == 0) return state;

            using (var ms = new MemoryStream(data))
            using (var r = new BinaryReader(ms, Encoding.UTF8))
            {
                state.RoomName = r.ReadString();
                state.Mode = (MatchMode)r.ReadByte();
                state.HotPotatoRule = (HotPotatoExplosionRule)r.ReadByte();
                state.BombDuration = r.ReadSingle();
                int count = Math.Min(MaxSlots, (int)r.ReadByte());
                for (int i = 0; i < count; i++)
                {
                    var s = state.Slots[i];
                    s.SlotIndex = r.ReadByte();
                    s.ClientId = r.ReadUInt64();
                    s.Occupied = r.ReadBoolean();
                    s.PlayerName = r.ReadString();
                    s.ColorIndex = r.ReadByte();
                    s.Hat = (HatId)r.ReadByte();
                    s.Ready = r.ReadBoolean();
                }
                if (ms.Position + 2 <= ms.Length)
                    state.CrownRushTargetScore = r.ReadUInt16();
                if (ms.Position + 1 <= ms.Length)
                    state.MapType = (ArenaMapType)Mathf.Clamp(r.ReadByte(), 0, 2);
                if (ms.Position + 1 <= ms.Length)
                    state.AiPlayerCount = (byte)Mathf.Clamp(r.ReadByte(), GameModeConfig.MinAiPlayers, GameModeConfig.MaxAiPlayers);
                if (ms.Position + 1 <= ms.Length)
                    state.ChatTtsEnabled = r.ReadBoolean();
                if (ms.Position + 1 <= ms.Length)
                    state.RaceMapType = (RaceMapType)Mathf.Clamp(r.ReadByte(), 0, 1);
                if (ms.Position + 1 <= ms.Length)
                    state.RandomMatchEnabled = r.ReadBoolean();
            }
            return state;
        }
    }

    public struct OnlineLobbyUpdatePacket
    {
        public HatId Hat;
        public bool Ready;
        public byte ColorIndex;
        public bool HasColor;

        public byte[] Serialize()
        {
            if (!HasColor)
            {
                return new byte[]
                {
                    (byte)Hat,
                    (byte)(Ready ? 1 : 0)
                };
            }
            return new byte[]
            {
                (byte)Hat,
                (byte)(Ready ? 1 : 0),
                ColorIndex
            };
        }

        public static OnlineLobbyUpdatePacket Deserialize(byte[] data)
        {
            var pkt = new OnlineLobbyUpdatePacket();
            if (data == null || data.Length < 2) return pkt;
            pkt.Hat = (HatId)data[0];
            pkt.Ready = data[1] != 0;
            if (data.Length >= 3)
            {
                pkt.ColorIndex = data[2];
                pkt.HasColor = true;
            }
            return pkt;
        }
    }

    public struct OnlineInputPacket
    {
        public byte SlotIndex;
        public byte ButtonsMask; // bit0=fwd, bit1=back, bit2=left, bit3=right, bit4=drift
        public byte ShootDir;    // 0=none, 1=fwd, 2=back, 3=left, 4=right
        public uint Sequence;

        public bool Forward => (ButtonsMask & 1) != 0;
        public bool Backward => (ButtonsMask & 2) != 0;
        public bool Left => (ButtonsMask & 4) != 0;
        public bool Right => (ButtonsMask & 8) != 0;
        public bool Drift => (ButtonsMask & 16) != 0;

        public static byte PackButtons(bool fwd, bool back, bool left, bool right, bool drift)
        {
            byte m = 0;
            if (fwd) m |= 1;
            if (back) m |= 2;
            if (left) m |= 4;
            if (right) m |= 8;
            if (drift) m |= 16;
            return m;
        }

        public byte[] Serialize()
        {
            using (var ms = new MemoryStream(8))
            using (var w = new BinaryWriter(ms))
            {
                w.Write(SlotIndex);
                w.Write(ButtonsMask);
                w.Write(ShootDir);
                w.Write(Sequence);
                return ms.ToArray();
            }
        }

        public static OnlineInputPacket Deserialize(byte[] data)
        {
            var p = new OnlineInputPacket();
            if (data == null || data.Length < 7) return p;
            using (var ms = new MemoryStream(data))
            using (var r = new BinaryReader(ms))
            {
                p.SlotIndex = r.ReadByte();
                p.ButtonsMask = r.ReadByte();
                p.ShootDir = r.ReadByte();
                p.Sequence = r.ReadUInt32();
            }
            return p;
        }
    }

    public struct OnlineCarState
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Velocity;
        public byte Lives;
        public bool Active;
        public byte ModifierType;
        public byte HatId;
        public bool Immune;
        public byte ColorIndex;
        // F-044: Compact Road Mode 3-2-1 start boost state (0=inactive, 1..101=idle heat 0..100%, 102..202=revving heat 0..100%)
        public byte StartBoostState;

        public static byte PackStartBoost(bool countdownActive, float heat01, bool isRevving)
        {
            if (!countdownActive) return 0;
            int pct = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(heat01) * 100f), 0, 100);
            return (byte)((isRevving ? 102 : 1) + pct);
        }

        public static void UnpackStartBoost(byte packed, out bool countdownActive, out float heat01, out bool isRevving)
        {
            if (packed == 0)
            {
                countdownActive = false;
                heat01 = 0f;
                isRevving = false;
                return;
            }
            countdownActive = true;
            if (packed >= 102)
            {
                isRevving = true;
                heat01 = Mathf.Clamp01((packed - 102) / 100f);
            }
            else
            {
                isRevving = false;
                heat01 = Mathf.Clamp01((packed - 1) / 100f);
            }
        }
    }

    public sealed class OnlineWorldSnapshot
    {
        public uint Tick;
        public OnlineCarState[] Cars = new OnlineCarState[OnlineLobbyState.MaxSlots];
        public Vector3 CameraTargetPos;
        public Quaternion CameraTargetRot = Quaternion.identity;

        public bool HotPotatoActive;
        public sbyte BombHolderId;
        public float BombTimeRemaining;
        public float PassCooldownRemaining;

        public bool CrownRushActive;
        public sbyte CrownHolderId = -1;
        public Vector3 LooseCrownPos;
        public float CrownTimeRemaining;
        public bool CrownIsOvertime;
        public ushort CrownTargetScore = GameModeConfig.DefaultCrownRushTarget;
        public ushort[] CrownScores = new ushort[OnlineLobbyState.MaxSlots];

        public bool RoundFinished;
        public sbyte WinnerId;

        public byte[] Serialize()
        {
            using (var ms = new MemoryStream(360))
            using (var w = new BinaryWriter(ms))
            {
                w.Write(Tick);
                w.Write((byte)Cars.Length);
                for (int i = 0; i < Cars.Length; i++)
                {
                    var c = Cars[i];
                    w.Write(c.Position.x); w.Write(c.Position.y); w.Write(c.Position.z);
                    w.Write(c.Rotation.x); w.Write(c.Rotation.y); w.Write(c.Rotation.z); w.Write(c.Rotation.w);
                    w.Write(c.Velocity.x); w.Write(c.Velocity.y); w.Write(c.Velocity.z);
                    w.Write(c.Lives);
                    w.Write(c.Active);
                    w.Write(c.ModifierType);
                    w.Write(c.HatId);
                    w.Write(c.Immune);
                    w.Write(c.ColorIndex);
                    w.Write(c.StartBoostState);
                }
                w.Write(CameraTargetPos.x); w.Write(CameraTargetPos.y); w.Write(CameraTargetPos.z);
                w.Write(CameraTargetRot.x); w.Write(CameraTargetRot.y); w.Write(CameraTargetRot.z); w.Write(CameraTargetRot.w);

                w.Write(HotPotatoActive);
                w.Write(BombHolderId);
                w.Write(BombTimeRemaining);
                w.Write(PassCooldownRemaining);

                w.Write(CrownRushActive);
                w.Write(CrownHolderId);
                w.Write(LooseCrownPos.x); w.Write(LooseCrownPos.y); w.Write(LooseCrownPos.z);
                w.Write(CrownTimeRemaining);
                w.Write(CrownIsOvertime);
                w.Write(CrownTargetScore);
                for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
                    w.Write(CrownScores != null && i < CrownScores.Length ? CrownScores[i] : (ushort)0);

                w.Write(RoundFinished);
                w.Write(WinnerId);
                return ms.ToArray();
            }
        }

        public static OnlineWorldSnapshot Deserialize(byte[] data)
        {
            var snap = new OnlineWorldSnapshot();
            if (data == null || data.Length < 10) return snap;

            using (var ms = new MemoryStream(data))
            using (var r = new BinaryReader(ms))
            {
                snap.Tick = r.ReadUInt32();
                int count = Math.Min(OnlineLobbyState.MaxSlots, (int)r.ReadByte());
                for (int i = 0; i < count; i++)
                {
                    var c = new OnlineCarState
                    {
                        Position = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                        Rotation = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                        Velocity = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                        Lives = r.ReadByte(),
                        Active = r.ReadBoolean(),
                        ModifierType = r.ReadByte(),
                        HatId = r.ReadByte(),
                        Immune = r.ReadBoolean(),
                        ColorIndex = r.ReadByte(),
                        StartBoostState = r.ReadByte()
                    };
                    snap.Cars[i] = c;
                }
                snap.CameraTargetPos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                snap.CameraTargetRot = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

                snap.HotPotatoActive = r.ReadBoolean();
                snap.BombHolderId = r.ReadSByte();
                snap.BombTimeRemaining = r.ReadSingle();
                snap.PassCooldownRemaining = r.ReadSingle();

                snap.CrownRushActive = r.ReadBoolean();
                snap.CrownHolderId = r.ReadSByte();
                snap.LooseCrownPos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                snap.CrownTimeRemaining = r.ReadSingle();
                snap.CrownIsOvertime = r.ReadBoolean();
                snap.CrownTargetScore = r.ReadUInt16();
                for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
                    snap.CrownScores[i] = r.ReadUInt16();

                snap.RoundFinished = r.ReadBoolean();
                snap.WinnerId = r.ReadSByte();
            }
            return snap;
        }
    }

    public struct OnlineTileSpawnPacket
    {
        public int SequenceIndex;
        public string PrefabName;
        public Vector3 Position;
        public Quaternion Rotation;
        public int ObstacleSeed;

        public byte[] Serialize()
        {
            using (var ms = new MemoryStream(96))
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(SequenceIndex);
                w.Write(PrefabName ?? "");
                w.Write(Position.x); w.Write(Position.y); w.Write(Position.z);
                w.Write(Rotation.x); w.Write(Rotation.y); w.Write(Rotation.z); w.Write(Rotation.w);
                w.Write(ObstacleSeed);
                return ms.ToArray();
            }
        }

        public static OnlineTileSpawnPacket Deserialize(byte[] data)
        {
            var pkt = new OnlineTileSpawnPacket { Rotation = Quaternion.identity };
            if (data == null || data.Length < 12) return pkt;
            using (var ms = new MemoryStream(data))
            using (var r = new BinaryReader(ms, Encoding.UTF8))
            {
                pkt.SequenceIndex = r.ReadInt32();
                pkt.PrefabName = r.ReadString();
                pkt.Position = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                pkt.Rotation = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                pkt.ObstacleSeed = r.ReadInt32();
            }
            return pkt;
        }
    }

    public enum OnlineItemEventType : byte
    {
        Shockwave = 1,
        GravityChaos = 2,
        Plunger = 3,
        Spatula = 4,
        OilGun = 5,
        PaintGun = 6,
        SaltoBombaBlast = 7,
        Boost = 8,
        HotPotatoBombDetonate = 9,
        PaintCoatCar = 10,
        StartBoostLaunch = 11,
        SaltoBombaLaunch = 12,
        ItemRouletteStart = 13,
        ToiletFlush = 14
    }

    public struct OnlineItemEventPacket
    {
        public OnlineItemEventType EventType;
        public byte CasterSlot;
        public Vector3 Origin;
        public int Seed;

        public byte[] Serialize()
        {
            using (var ms = new MemoryStream(20))
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)EventType);
                w.Write(CasterSlot);
                w.Write(Origin.x); w.Write(Origin.y); w.Write(Origin.z);
                w.Write(Seed);
                return ms.ToArray();
            }
        }

        public static OnlineItemEventPacket Deserialize(byte[] data)
        {
            var ev = new OnlineItemEventPacket();
            if (data == null || data.Length < 18) return ev;
            using (var ms = new MemoryStream(data))
            using (var r = new BinaryReader(ms))
            {
                ev.EventType = (OnlineItemEventType)r.ReadByte();
                ev.CasterSlot = r.ReadByte();
                ev.Origin = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                ev.Seed = r.ReadInt32();
            }
            return ev;
        }
    }

    /// <summary>
    /// F-042: Host-authoritative dynamic map object, item box, obstacle & Derby Chaos Event sync packet.
    /// </summary>
    public enum OnlineWorldObjectAction : byte
    {
        SpawnDerbyBox = 1,
        RemoveDerbyBox = 2,
        SpawnDerbyObstacle = 3,
        RemoveDerbyObstacle = 4,
        DerbyChaosEvent = 5,
        RemoveRoadBoxAtPos = 6
    }

    public struct OnlineWorldObjectPacket
    {
        public OnlineWorldObjectAction Action;
        public int NetId;
        public byte SubType;
        public Vector3 Position;
        public Quaternion Rotation;
        public float ExtraFloat;

        public byte[] Serialize()
        {
            using (var ms = new MemoryStream(40))
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)Action);
                w.Write(NetId);
                w.Write(SubType);
                w.Write(Position.x); w.Write(Position.y); w.Write(Position.z);
                w.Write(Rotation.x); w.Write(Rotation.y); w.Write(Rotation.z); w.Write(Rotation.w);
                w.Write(ExtraFloat);
                return ms.ToArray();
            }
        }

        public static OnlineWorldObjectPacket Deserialize(byte[] data)
        {
            var pkt = new OnlineWorldObjectPacket { Rotation = Quaternion.identity };
            if (data == null || data.Length < 38) return pkt;
            using (var ms = new MemoryStream(data))
            using (var r = new BinaryReader(ms))
            {
                pkt.Action = (OnlineWorldObjectAction)r.ReadByte();
                pkt.NetId = r.ReadInt32();
                pkt.SubType = r.ReadByte();
                pkt.Position = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                pkt.Rotation = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                pkt.ExtraFloat = r.ReadSingle();
            }
            return pkt;
        }
    }

    /// <summary>
    /// F-070: Online Mode text chat packet carrying sanitized player message and silly TTS voice persona.
    /// </summary>
    public struct OnlineChatPacket
    {
        public const int MaxMessageLength = 120;
        public const int MaxSenderNameLength = 24;

        public byte SenderSlot;
        public string SenderName;
        public string Message;
        public byte VoiceStyle;

        public static string SanitizeMessage(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            var sb = new StringBuilder(Math.Min(raw.Length, MaxMessageLength));
            for (int i = 0; i < raw.Length && sb.Length < MaxMessageLength; i++)
            {
                char ch = raw[i];
                if (ch == '\r' || ch == '\n' || ch == '\t')
                    sb.Append(' ');
                else if (!char.IsControl(ch))
                    sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        public static string SanitizeName(string raw, int fallbackSlot)
        {
            if (string.IsNullOrWhiteSpace(raw)) return $"Player {fallbackSlot + 1}";
            string clean = raw.Replace("\r", "").Replace("\n", "").Trim();
            if (clean.Length > MaxSenderNameLength)
                clean = clean.Substring(0, MaxSenderNameLength);
            return string.IsNullOrEmpty(clean) ? $"Player {fallbackSlot + 1}" : clean;
        }

        public byte[] Serialize()
        {
            using (var ms = new MemoryStream(160))
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(SenderSlot);
                w.Write(SanitizeName(SenderName, SenderSlot));
                w.Write(SanitizeMessage(Message));
                w.Write(VoiceStyle);
                return ms.ToArray();
            }
        }

        public static OnlineChatPacket Deserialize(byte[] data)
        {
            var pkt = new OnlineChatPacket();
            if (data == null || data.Length < 4) return pkt;
            using (var ms = new MemoryStream(data))
            using (var r = new BinaryReader(ms, Encoding.UTF8))
            {
                pkt.SenderSlot = r.ReadByte();
                pkt.SenderName = SanitizeName(r.ReadString(), pkt.SenderSlot);
                pkt.Message = SanitizeMessage(r.ReadString());
                if (ms.Position + 1 <= ms.Length)
                    pkt.VoiceStyle = r.ReadByte();
            }
            return pkt;
        }
    }
}
