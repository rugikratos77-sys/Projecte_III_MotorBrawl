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
                ServerId = Sanitize(parts[1], "unknown"),
                RoomName = Sanitize(parts[2], "MotorBrawl Room"),
                HostAddress = string.IsNullOrEmpty(senderAddress) ? "127.0.0.1" : senderAddress,
                GamePort = port,
                Mode = (MatchMode)Mathf.Clamp(modeInt, 0, 4),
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
            string cleaned = value.Replace("|", " ").Replace("<", "").Replace(">", "").Replace("\r", "").Replace("\n", "").Trim();
            if (cleaned.Length > 32) cleaned = cleaned.Substring(0, 32);
            return string.IsNullOrEmpty(cleaned) ? fallback : cleaned;
        }
    }

    public sealed class ServerListRegistry
    {
        public const int MaxEntries = 64;
        private readonly Dictionary<string, DiscoveredServerInfo> _servers = new Dictionary<string, DiscoveredServerInfo>();

        public int Count => _servers.Count;

        public void Upsert(DiscoveredServerInfo info)
        {
            UpsertDetectChange(info);
        }

        public bool UpsertDetectChange(DiscoveredServerInfo info)
        {
            if (info == null || string.IsNullOrEmpty(info.HostAddress)) return false;
            string key = info.EndpointKey;
            if (_servers.TryGetValue(key, out DiscoveredServerInfo prev))
            {
                bool changed = prev.ServerId != info.ServerId
                    || prev.RoomName != info.RoomName
                    || prev.HostAddress != info.HostAddress
                    || prev.GamePort != info.GamePort
                    || prev.Mode != info.Mode
                    || prev.CurrentPlayers != info.CurrentPlayers
                    || prev.MaxPlayers != info.MaxPlayers
                    || prev.InProgress != info.InProgress;
                _servers[key] = info;
                return changed;
            }
            if (_servers.Count >= MaxEntries)
            {
                string oldestKey = null;
                long oldestTicks = long.MaxValue;
                foreach (var kv in _servers)
                {
                    if (kv.Value.LastSeenUtcTicks < oldestTicks)
                    {
                        oldestTicks = kv.Value.LastSeenUtcTicks;
                        oldestKey = kv.Key;
                    }
                }
                if (oldestKey != null) _servers.Remove(oldestKey);
            }
            _servers[key] = info;
            return true;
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
        public ushort PlayerLevel = 1;
        public byte Prestige;
        public TitleId Title = TitleId.RookieDriver;
        public TrailId Trail = TrailId.None;
        public UnderglowId Underglow = UnderglowId.None;
        public PaintFinishId PaintFinish = PaintFinishId.Standard;
        public WheelStyleId WheelStyle = WheelStyleId.Standard;
        public SpoilerStyleId SpoilerStyle = SpoilerStyleId.None;
        public KoExplosionId KoExplosion = KoExplosionId.Standard;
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
        public bool RandomMapEnabled;
        public bool TournamentModeEnabled;
        public byte TournamentRoundCount = (byte)TournamentEngine.DefaultRounds;
        public TournamentCupPreset TournamentCup = TournamentCupPreset.AllModesGrandPrix;
        public ScrapDifficulty ScrapDifficulty = ScrapDifficulty.Normal;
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
                    Slots[i].PlayerLevel = 1;
                    Slots[i].Prestige = 0;
                    Slots[i].Title = TitleId.RookieDriver;
                    Slots[i].Trail = TrailId.None;
                    Slots[i].Underglow = UnderglowId.None;
                    Slots[i].PaintFinish = PaintFinishId.Standard;
                    Slots[i].WheelStyle = WheelStyleId.Standard;
                    Slots[i].SpoilerStyle = SpoilerStyleId.None;
                    Slots[i].KoExplosion = KoExplosionId.Standard;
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
            Slots[idx].PlayerLevel = 1;
            Slots[idx].Prestige = 0;
            Slots[idx].Title = TitleId.RookieDriver;
            Slots[idx].Trail = TrailId.None;
            Slots[idx].Underglow = UnderglowId.None;
            Slots[idx].PaintFinish = PaintFinishId.Standard;
            Slots[idx].WheelStyle = WheelStyleId.Standard;
            Slots[idx].SpoilerStyle = SpoilerStyleId.None;
            Slots[idx].KoExplosion = KoExplosionId.Standard;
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
                    dst.PlayerLevel = src.PlayerLevel < 1 ? (ushort)1 : src.PlayerLevel;
                    dst.Prestige = src.Prestige;
                    dst.Title = src.Title;
                    dst.Trail = src.Trail;
                    dst.Underglow = src.Underglow;
                    dst.PaintFinish = src.PaintFinish;
                    dst.WheelStyle = src.WheelStyle;
                    dst.SpoilerStyle = src.SpoilerStyle;
                    dst.KoExplosion = src.KoExplosion;
                    bool wasDefaultName = string.IsNullOrWhiteSpace(src.PlayerName) || src.PlayerName == $"Player {read + 1}";
                    dst.PlayerName = wasDefaultName ? $"Player {write + 1}" : src.PlayerName;

                    src.Occupied = false;
                    src.ClientId = 0;
                    src.PlayerName = "";
                    src.Hat = HatId.None;
                    src.Ready = false;
                    src.PlayerLevel = 1;
                    src.Prestige = 0;
                    src.Title = TitleId.RookieDriver;
                    src.Trail = TrailId.None;
                    src.Underglow = UnderglowId.None;
                    src.PaintFinish = PaintFinishId.Standard;
                    src.WheelStyle = WheelStyleId.Standard;
                    src.SpoilerStyle = SpoilerStyleId.None;
                    src.KoExplosion = KoExplosionId.Standard;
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
                // F-241: Pack RandomMapEnabled into bit 1 of the existing 1-byte Random flags slot (0 extra wire bytes, 100% legacy compatible!)
                byte randomFlags = (byte)((RandomMatchEnabled ? 1 : 0) | (RandomMapEnabled ? 2 : 0));
                w.Write(randomFlags);
                w.Write(TournamentModeEnabled);
                w.Write(TournamentRoundCount);
                w.Write((byte)TournamentCup);
                w.Write((byte)ScrapDifficulty);
                // F-233 / F-238: Compactly append progression & garage tails only when any slot has non-default cosmetics
                // (keeps default lobby packets byte-identical to pre-F233 wire layout!)
                if (HasAnyNonDefaultProgression())
                {
                    for (int i = 0; i < MaxSlots; i++)
                    {
                        var s = Slots[i];
                        w.Write(s.PlayerLevel < 1 ? (ushort)1 : s.PlayerLevel);
                        w.Write(s.Prestige);
                        w.Write((byte)s.Title);
                        w.Write((byte)s.Trail);
                        w.Write((byte)s.Underglow);
                    }
                    if (HasAnyNonDefaultGarageCosmetics())
                    {
                        for (int i = 0; i < MaxSlots; i++)
                        {
                            var s = Slots[i];
                            w.Write((byte)s.PaintFinish);
                            w.Write((byte)s.WheelStyle);
                            w.Write((byte)s.SpoilerStyle);
                            w.Write((byte)s.KoExplosion);
                        }
                    }
                }
                return ms.ToArray();
            }
        }

        private bool HasAnyNonDefaultProgression()
        {
            for (int i = 0; i < MaxSlots; i++)
            {
                var s = Slots[i];
                if (s == null) continue;
                if (s.PlayerLevel > 1 || s.Prestige > 0 || s.Title != TitleId.RookieDriver
                    || s.Trail != TrailId.None || s.Underglow != UnderglowId.None
                    || s.PaintFinish != PaintFinishId.Standard || s.WheelStyle != WheelStyleId.Standard
                    || s.SpoilerStyle != SpoilerStyleId.None || s.KoExplosion != KoExplosionId.Standard)
                    return true;
            }
            return false;
        }

        private bool HasAnyNonDefaultGarageCosmetics()
        {
            for (int i = 0; i < MaxSlots; i++)
            {
                var s = Slots[i];
                if (s == null) continue;
                if (s.PaintFinish != PaintFinishId.Standard || s.WheelStyle != WheelStyleId.Standard
                    || s.SpoilerStyle != SpoilerStyleId.None || s.KoExplosion != KoExplosionId.Standard)
                    return true;
            }
            return false;
        }

        internal static bool TryReadBoundedString(BinaryReader r, MemoryStream ms, int maxByteLen, out string value)
        {
            value = string.Empty;
            int byteLen = 0;
            int shift = 0;
            while (true)
            {
                if (ms.Position >= ms.Length || shift >= 35) return false;
                byte b = r.ReadByte();
                byteLen |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0) break;
                shift += 7;
            }
            if (byteLen < 0 || byteLen > maxByteLen || byteLen > (ms.Length - ms.Position))
                return false;
            if (byteLen == 0)
            {
                value = string.Empty;
                return true;
            }
            byte[] buf = r.ReadBytes(byteLen);
            if (buf.Length != byteLen) return false;
            value = Encoding.UTF8.GetString(buf);
            return true;
        }

        public static float SanitizeFinite(float v, float fallback = 0f)
        {
            return (float.IsNaN(v) || float.IsInfinity(v)) ? fallback : v;
        }

        public static Vector3 SanitizeVector3(float x, float y, float z)
        {
            return new Vector3(SanitizeFinite(x), SanitizeFinite(y), SanitizeFinite(z));
        }

        public static Quaternion SanitizeQuaternion(float x, float y, float z, float w)
        {
            x = SanitizeFinite(x);
            y = SanitizeFinite(y);
            z = SanitizeFinite(z);
            w = SanitizeFinite(w, 1f);
            float sqr = x * x + y * y + z * z + w * w;
            if (sqr < 1e-6f || float.IsNaN(sqr) || float.IsInfinity(sqr))
                return Quaternion.identity;
            float inv = 1f / Mathf.Sqrt(sqr);
            return new Quaternion(x * inv, y * inv, z * inv, w * inv);
        }

        public static OnlineLobbyState Deserialize(byte[] data)
        {
            TryDeserialize(data, out OnlineLobbyState state);
            return state;
        }

        public static bool TryDeserialize(byte[] data, out OnlineLobbyState state)
        {
            state = new OnlineLobbyState();
            if (data == null || data.Length < 8) return false;

            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms, Encoding.UTF8))
                {
                    if (!TryReadBoundedString(r, ms, 256, out string roomName)) return false;
                    if (ms.Length - ms.Position < 7) return false;

                    state.RoomName = string.IsNullOrWhiteSpace(roomName) ? "MotorBrawl Room" : roomName;
                    state.Mode = (MatchMode)Mathf.Clamp(r.ReadByte(), 0, 4);
                    state.HotPotatoRule = (HotPotatoExplosionRule)Mathf.Clamp(r.ReadByte(), 0, 1);
                    float rawBombDur = SanitizeFinite(r.ReadSingle(), GameModeConfig.DefaultBombDuration);
                    state.BombDuration = Mathf.Clamp(rawBombDur, 5f, 45f);

                    int rawCount = r.ReadByte();
                    int count = Math.Min(MaxSlots, rawCount);
                    for (int i = 0; i < count; i++)
                    {
                        if (ms.Length - ms.Position < 11) return false;
                        var s = state.Slots[i];
                        r.ReadByte(); // wire slot index (always pin to array index i)
                        s.SlotIndex = i;
                        s.ClientId = r.ReadUInt64();
                        s.Occupied = r.ReadBoolean();
                        if (!TryReadBoundedString(r, ms, 128, out string pName)) return false;
                        if (ms.Length - ms.Position < 3) return false;
                        s.PlayerName = pName ?? "";
                        s.ColorIndex = r.ReadByte();
                        s.Hat = (HatId)r.ReadByte();
                        s.Ready = r.ReadBoolean();
                    }
                    // Skip any extra slots beyond MaxSlots cleanly if present from a newer version
                    for (int i = count; i < rawCount; i++)
                    {
                        if (ms.Length - ms.Position < 11) return false;
                        r.ReadByte();
                        r.ReadUInt64();
                        r.ReadBoolean();
                        if (!TryReadBoundedString(r, ms, 128, out _)) return false;
                        if (ms.Length - ms.Position < 3) return false;
                        r.ReadByte();
                        r.ReadByte();
                        r.ReadBoolean();
                    }
                    if (ms.Position + 2 <= ms.Length)
                        state.CrownRushTargetScore = (ushort)Mathf.Clamp(r.ReadUInt16(), 25, 1000);
                    if (ms.Position + 1 <= ms.Length)
                        state.MapType = (ArenaMapType)Mathf.Clamp(r.ReadByte(), 0, 10);
                    if (ms.Position + 1 <= ms.Length)
                        state.AiPlayerCount = (byte)Mathf.Clamp(r.ReadByte(), GameModeConfig.MinAiPlayers, GameModeConfig.MaxAiPlayers);
                    if (ms.Position + 1 <= ms.Length)
                        state.ChatTtsEnabled = r.ReadBoolean();
                    if (ms.Position + 1 <= ms.Length)
                        state.RaceMapType = (RaceMapType)Mathf.Clamp(r.ReadByte(), 0, 5);
                    if (ms.Position + 1 <= ms.Length)
                    {
                        byte randomFlags = r.ReadByte();
                        state.RandomMatchEnabled = (randomFlags & 1) != 0;
                        state.RandomMapEnabled = (randomFlags & 2) != 0;
                    }
                    if (ms.Position + 1 <= ms.Length)
                        state.TournamentModeEnabled = r.ReadBoolean();
                    if (ms.Position + 1 <= ms.Length)
                        state.TournamentRoundCount = (byte)Mathf.Clamp(r.ReadByte(), TournamentEngine.MinRounds, TournamentEngine.MaxRounds);
                    if (ms.Position + 1 <= ms.Length)
                        state.TournamentCup = (TournamentCupPreset)Mathf.Clamp(r.ReadByte(), 0, 5);
                    if (ms.Position + 1 <= ms.Length)
                        state.ScrapDifficulty = (ScrapDifficulty)Mathf.Clamp(r.ReadByte(), 0, 4);
                    // F-233: Optional progression showcase tail (backward-compatible with legacy snapshots)
                    if (ms.Position + MaxSlots * 6 <= ms.Length)
                    {
                        for (int i = 0; i < MaxSlots; i++)
                        {
                            var s = state.Slots[i];
                            ushort lv = r.ReadUInt16();
                            s.PlayerLevel = lv < 1 ? (ushort)1 : (ushort)Mathf.Min(lv, PlayerProgressionStore.MaxLevelBeforePrestige);
                            s.Prestige = r.ReadByte();
                            s.Title = (TitleId)Mathf.Clamp(r.ReadByte(), 0, PlayerProgressionStore.Titles.Length - 1);
                            s.Trail = (TrailId)Mathf.Clamp(r.ReadByte(), 0, PlayerProgressionStore.Trails.Length - 1);
                            s.Underglow = (UnderglowId)Mathf.Clamp(r.ReadByte(), 0, PlayerProgressionStore.Underglows.Length - 1);
                        }
                        // F-238: Optional 16-byte Rocket League Garage cosmetic tail
                        if (ms.Position + MaxSlots * 4 <= ms.Length)
                        {
                            for (int i = 0; i < MaxSlots; i++)
                            {
                                var s = state.Slots[i];
                                s.PaintFinish = (PaintFinishId)Mathf.Clamp(r.ReadByte(), 0, PlayerProgressionStore.PaintFinishes.Length - 1);
                                s.WheelStyle = (WheelStyleId)Mathf.Clamp(r.ReadByte(), 0, PlayerProgressionStore.WheelStyles.Length - 1);
                                s.SpoilerStyle = (SpoilerStyleId)Mathf.Clamp(r.ReadByte(), 0, PlayerProgressionStore.SpoilerStyles.Length - 1);
                                s.KoExplosion = (KoExplosionId)Mathf.Clamp(r.ReadByte(), 0, PlayerProgressionStore.KoExplosions.Length - 1);
                            }
                        }
                    }
                    return true;
                }
            }
            catch
            {
                state = new OnlineLobbyState();
                return false;
            }
        }
    }

    public struct OnlineLobbyUpdatePacket
    {
        public HatId Hat;
        public bool Ready;
        public byte ColorIndex;
        public bool HasColor;
        public bool HasProgression;
        public ushort PlayerLevel;
        public byte Prestige;
        public TitleId Title;
        public TrailId Trail;
        public UnderglowId Underglow;
        public PaintFinishId PaintFinish;
        public WheelStyleId WheelStyle;
        public SpoilerStyleId SpoilerStyle;
        public KoExplosionId KoExplosion;

        public byte[] Serialize()
        {
            if (HasProgression)
            {
                ushort lv = PlayerLevel < 1 ? (ushort)1 : PlayerLevel;
                return new byte[]
                {
                    (byte)Hat,
                    (byte)(Ready ? 1 : 0),
                    ColorIndex,
                    (byte)(HasColor ? 1 : 0),
                    (byte)(lv & 0xFF),
                    (byte)((lv >> 8) & 0xFF),
                    Prestige,
                    (byte)Title,
                    (byte)Trail,
                    (byte)Underglow,
                    (byte)PaintFinish,
                    (byte)WheelStyle,
                    (byte)SpoilerStyle,
                    (byte)KoExplosion
                };
            }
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
            if (data.Length >= 10)
            {
                pkt.ColorIndex = data[2];
                pkt.HasColor = data[3] != 0;
                pkt.HasProgression = true;
                ushort rawLv = (ushort)(data[4] | (data[5] << 8));
                pkt.PlayerLevel = rawLv < 1 ? (ushort)1 : (ushort)Mathf.Min(rawLv, PlayerProgressionStore.MaxLevelBeforePrestige);
                pkt.Prestige = data[6];
                pkt.Title = (TitleId)Mathf.Clamp(data[7], 0, PlayerProgressionStore.Titles.Length - 1);
                pkt.Trail = (TrailId)Mathf.Clamp(data[8], 0, PlayerProgressionStore.Trails.Length - 1);
                pkt.Underglow = (UnderglowId)Mathf.Clamp(data[9], 0, PlayerProgressionStore.Underglows.Length - 1);
                if (data.Length >= 14)
                {
                    pkt.PaintFinish = (PaintFinishId)Mathf.Clamp(data[10], 0, PlayerProgressionStore.PaintFinishes.Length - 1);
                    pkt.WheelStyle = (WheelStyleId)Mathf.Clamp(data[11], 0, PlayerProgressionStore.WheelStyles.Length - 1);
                    pkt.SpoilerStyle = (SpoilerStyleId)Mathf.Clamp(data[12], 0, PlayerProgressionStore.SpoilerStyles.Length - 1);
                    pkt.KoExplosion = (KoExplosionId)Mathf.Clamp(data[13], 0, PlayerProgressionStore.KoExplosions.Length - 1);
                }
            }
            else if (data.Length >= 3)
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
            TryDeserialize(data, out OnlineInputPacket p);
            return p;
        }

        public static bool TryDeserialize(byte[] data, out OnlineInputPacket p)
        {
            p = new OnlineInputPacket();
            if (data == null || data.Length < 7) return false;
            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms))
                {
                    p.SlotIndex = r.ReadByte();
                    p.ButtonsMask = r.ReadByte();
                    p.ShootDir = r.ReadByte();
                    p.Sequence = r.ReadUInt32();
                    return true;
                }
            }
            catch
            {
                p = new OnlineInputPacket();
                return false;
            }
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
            TryDeserialize(data, out OnlineWorldSnapshot snap);
            return snap;
        }

        public static bool TryDeserialize(byte[] data, out OnlineWorldSnapshot snap)
        {
            snap = new OnlineWorldSnapshot();
            const int headerAndTailMinBytes = 5 + 28 + 10 + 29 + 2; // 74 bytes for 0 cars
            const int perCarBytes = 47; // 10 floats (40) + 7 bytes
            if (data == null || data.Length < headerAndTailMinBytes) return false;

            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms))
                {
                    snap.Tick = r.ReadUInt32();
                    int rawCount = r.ReadByte();
                    if (rawCount > 16 || ms.Length - ms.Position < rawCount * perCarBytes + (headerAndTailMinBytes - 5))
                        return false;

                    int count = Math.Min(OnlineLobbyState.MaxSlots, rawCount);
                    for (int i = 0; i < rawCount; i++)
                    {
                        var c = new OnlineCarState
                        {
                            Position = OnlineLobbyState.SanitizeVector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                            Rotation = OnlineLobbyState.SanitizeQuaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                            Velocity = OnlineLobbyState.SanitizeVector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                            Lives = r.ReadByte(),
                            Active = r.ReadBoolean(),
                            ModifierType = r.ReadByte(),
                            HatId = r.ReadByte(),
                            Immune = r.ReadBoolean(),
                            ColorIndex = r.ReadByte(),
                            StartBoostState = r.ReadByte()
                        };
                        if (i < count)
                            snap.Cars[i] = c;
                    }
                    snap.CameraTargetPos = OnlineLobbyState.SanitizeVector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    snap.CameraTargetRot = OnlineLobbyState.SanitizeQuaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

                    snap.HotPotatoActive = r.ReadBoolean();
                    snap.BombHolderId = r.ReadSByte();
                    snap.BombTimeRemaining = OnlineLobbyState.SanitizeFinite(r.ReadSingle());
                    snap.PassCooldownRemaining = OnlineLobbyState.SanitizeFinite(r.ReadSingle());

                    snap.CrownRushActive = r.ReadBoolean();
                    snap.CrownHolderId = r.ReadSByte();
                    snap.LooseCrownPos = OnlineLobbyState.SanitizeVector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    snap.CrownTimeRemaining = OnlineLobbyState.SanitizeFinite(r.ReadSingle());
                    snap.CrownIsOvertime = r.ReadBoolean();
                    snap.CrownTargetScore = r.ReadUInt16();
                    for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
                        snap.CrownScores[i] = r.ReadUInt16();

                    snap.RoundFinished = r.ReadBoolean();
                    snap.WinnerId = r.ReadSByte();
                    return true;
                }
            }
            catch
            {
                snap = new OnlineWorldSnapshot();
                return false;
            }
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
            TryDeserialize(data, out OnlineTileSpawnPacket pkt);
            return pkt;
        }

        public static bool TryDeserialize(byte[] data, out OnlineTileSpawnPacket pkt)
        {
            pkt = new OnlineTileSpawnPacket { Rotation = Quaternion.identity };
            if (data == null || data.Length < 37) return false;
            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms, Encoding.UTF8))
                {
                    pkt.SequenceIndex = r.ReadInt32();
                    if (!OnlineLobbyState.TryReadBoundedString(r, ms, 128, out string prefabName)) return false;
                    if (ms.Length - ms.Position < 32) return false;
                    pkt.PrefabName = prefabName;
                    pkt.Position = OnlineLobbyState.SanitizeVector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    pkt.Rotation = OnlineLobbyState.SanitizeQuaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    pkt.ObstacleSeed = r.ReadInt32();
                    return true;
                }
            }
            catch
            {
                pkt = new OnlineTileSpawnPacket { Rotation = Quaternion.identity };
                return false;
            }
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
            TryDeserialize(data, out OnlineItemEventPacket ev);
            return ev;
        }

        public static bool TryDeserialize(byte[] data, out OnlineItemEventPacket ev)
        {
            ev = new OnlineItemEventPacket();
            if (data == null || data.Length < 18) return false;
            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms))
                {
                    ev.EventType = (OnlineItemEventType)r.ReadByte();
                    ev.CasterSlot = r.ReadByte();
                    ev.Origin = OnlineLobbyState.SanitizeVector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    ev.Seed = r.ReadInt32();
                    return true;
                }
            }
            catch
            {
                ev = new OnlineItemEventPacket();
                return false;
            }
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
        RemoveRoadBoxAtPos = 6,
        FallingPlatformsState = 7,
        CreativeCellUpdate = 8,
        CreativePhaseState = 9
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
            TryDeserialize(data, out OnlineWorldObjectPacket pkt);
            return pkt;
        }

        public static bool TryDeserialize(byte[] data, out OnlineWorldObjectPacket pkt)
        {
            pkt = new OnlineWorldObjectPacket { Rotation = Quaternion.identity };
            if (data == null || data.Length < 38) return false;
            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms))
                {
                    pkt.Action = (OnlineWorldObjectAction)r.ReadByte();
                    pkt.NetId = r.ReadInt32();
                    pkt.SubType = r.ReadByte();
                    pkt.Position = OnlineLobbyState.SanitizeVector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    pkt.Rotation = OnlineLobbyState.SanitizeQuaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    pkt.ExtraFloat = OnlineLobbyState.SanitizeFinite(r.ReadSingle());
                    return true;
                }
            }
            catch
            {
                pkt = new OnlineWorldObjectPacket { Rotation = Quaternion.identity };
                return false;
            }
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
            TryDeserialize(data, out OnlineChatPacket pkt);
            return pkt;
        }

        public static bool TryDeserialize(byte[] data, out OnlineChatPacket pkt)
        {
            pkt = new OnlineChatPacket();
            if (data == null || data.Length < 3) return false;
            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms, Encoding.UTF8))
                {
                    pkt.SenderSlot = r.ReadByte();
                    if (!OnlineLobbyState.TryReadBoundedString(r, ms, 128, out string rawName)) return false;
                    if (!OnlineLobbyState.TryReadBoundedString(r, ms, 512, out string rawMsg)) return false;
                    pkt.SenderName = SanitizeName(rawName, pkt.SenderSlot);
                    pkt.Message = SanitizeMessage(rawMsg);
                    if (ms.Position + 1 <= ms.Length)
                        pkt.VoiceStyle = r.ReadByte();
                    return true;
                }
            }
            catch
            {
                pkt = new OnlineChatPacket();
                return false;
            }
        }
    }

    /// <summary>
    /// F-173: Authoritative Host -> Client tournament scoreboard, cup schedule, and phase snapshot.
    /// </summary>
    public sealed class OnlineTournamentSyncPacket
    {
        public const int MaxPlayers = 4;
        public const int MaxScheduleRounds = 5;

        public byte CupPreset;
        public byte TotalRounds = (byte)TournamentEngine.DefaultRounds;
        public byte CompletedRounds;
        public byte CurrentRoundIndex;
        public sbyte LastRoundWinnerSlot = -1;
        public byte Phase;
        public byte ActiveMask = 0x0F;
        public byte CpuMask = 0x0E;
        public ushort[] Points = new ushort[MaxPlayers];
        public byte[] LastRoundDelta = new byte[MaxPlayers];
        public byte[] LastRoundPlacement = new byte[MaxPlayers];
        public byte[] RoundWins = new byte[MaxPlayers];
        public byte[] LastWinRound = new byte[MaxPlayers];
        public byte[] ColorIndices = new byte[MaxPlayers];
        public byte[] Hats = new byte[MaxPlayers];
        public string[] Names = new string[MaxPlayers];
        public byte ScheduleCount;
        public byte[] RoundModes = new byte[MaxScheduleRounds];
        public byte[] RoundArenaMaps = new byte[MaxScheduleRounds];
        public byte[] RoundRaceMaps = new byte[MaxScheduleRounds];
        public string[] RoundTitleKeys = new string[MaxScheduleRounds];

        public byte[] Serialize()
        {
            using (var ms = new MemoryStream(256))
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(CupPreset);
                w.Write(TotalRounds);
                w.Write(CompletedRounds);
                w.Write(CurrentRoundIndex);
                w.Write(LastRoundWinnerSlot);
                w.Write(Phase);
                w.Write(ActiveMask);
                w.Write(CpuMask);
                for (int i = 0; i < MaxPlayers; i++)
                {
                    w.Write(Points[i]);
                    w.Write(LastRoundDelta[i]);
                    w.Write(LastRoundPlacement[i]);
                    w.Write(RoundWins[i]);
                    w.Write(LastWinRound[i]);
                    w.Write(ColorIndices[i]);
                    w.Write(Hats[i]);
                    w.Write(Names[i] ?? $"P{i + 1}");
                }
                byte sc = (byte)Mathf.Clamp(ScheduleCount, 0, MaxScheduleRounds);
                w.Write(sc);
                for (int r = 0; r < sc; r++)
                {
                    w.Write(RoundModes[r]);
                    w.Write(RoundArenaMaps[r]);
                    w.Write(RoundRaceMaps[r]);
                    w.Write(RoundTitleKeys[r] ?? "HIGHWAY BRAWL");
                }
                return ms.ToArray();
            }
        }

        public static OnlineTournamentSyncPacket Deserialize(byte[] data)
        {
            TryDeserialize(data, out OnlineTournamentSyncPacket pkt);
            return pkt;
        }

        public static bool TryDeserialize(byte[] data, out OnlineTournamentSyncPacket pkt)
        {
            pkt = new OnlineTournamentSyncPacket();
            if (data == null || data.Length < 12) return false;
            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms, Encoding.UTF8))
                {
                    pkt.CupPreset = r.ReadByte();
                    pkt.TotalRounds = (byte)Mathf.Clamp(r.ReadByte(), TournamentEngine.MinRounds, TournamentEngine.MaxRounds);
                    pkt.CompletedRounds = r.ReadByte();
                    pkt.CurrentRoundIndex = r.ReadByte();
                    pkt.LastRoundWinnerSlot = r.ReadSByte();
                    pkt.Phase = r.ReadByte();
                    pkt.ActiveMask = r.ReadByte();
                    pkt.CpuMask = r.ReadByte();

                    for (int i = 0; i < MaxPlayers; i++)
                    {
                        if (ms.Length - ms.Position < 8) return false;
                        pkt.Points[i] = r.ReadUInt16();
                        pkt.LastRoundDelta[i] = r.ReadByte();
                        pkt.LastRoundPlacement[i] = r.ReadByte();
                        pkt.RoundWins[i] = r.ReadByte();
                        pkt.LastWinRound[i] = r.ReadByte();
                        pkt.ColorIndices[i] = r.ReadByte();
                        pkt.Hats[i] = r.ReadByte();
                        if (!OnlineLobbyState.TryReadBoundedString(r, ms, 64, out string nm)) return false;
                        pkt.Names[i] = string.IsNullOrWhiteSpace(nm) ? $"P{i + 1}" : nm;
                    }

                    if (ms.Position >= ms.Length) return false;
                    int sc = Mathf.Clamp(r.ReadByte(), 0, MaxScheduleRounds);
                    pkt.ScheduleCount = (byte)sc;
                    for (int k = 0; k < sc; k++)
                    {
                        if (ms.Length - ms.Position < 3) return false;
                        pkt.RoundModes[k] = r.ReadByte();
                        pkt.RoundArenaMaps[k] = r.ReadByte();
                        pkt.RoundRaceMaps[k] = r.ReadByte();
                        if (!OnlineLobbyState.TryReadBoundedString(r, ms, 64, out string tk)) return false;
                        pkt.RoundTitleKeys[k] = tk;
                    }
                    return true;
                }
            }
            catch
            {
                pkt = new OnlineTournamentSyncPacket();
                return false;
            }
        }
    }
}
