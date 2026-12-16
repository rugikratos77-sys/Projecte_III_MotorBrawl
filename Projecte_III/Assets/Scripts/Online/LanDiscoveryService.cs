using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Online
{
    /// <summary>
    /// UDP LAN broadcast advertiser & listener for zero-config local network server discovery.
    /// Also broadcasts to 127.0.0.1 so two instances on the same machine discover each other immediately.
    /// </summary>
    public class LanDiscoveryService : MonoBehaviour
    {
        public int DiscoveryPort { get; set; } = LanDiscoveryProtocol.DefaultDiscoveryPort;
        public bool IsAdvertising { get; private set; }
        public bool IsListening { get; private set; }
        public ServerListRegistry Registry { get; } = new ServerListRegistry();

        public event Action OnServerListUpdated;

        private const int MaxIncomingQueueSize = 256;
        private const int MaxDequeuePerFrame = 64;

        private sealed class ListenSession
        {
            public UdpClient Client;
            public volatile bool Stop;
        }

        private readonly ConcurrentQueue<DiscoveredServerInfo> _incomingQueue = new ConcurrentQueue<DiscoveredServerInfo>();

        private UdpClient _broadcastClient;
        private ListenSession _listenSession;
        private Thread _listenThread;

        private string _serverId;
        private Func<byte[]> _beaconProvider;
        private float _broadcastTimer;
        private float _pruneTimer;

        public void StartAdvertising(Func<byte[]> beaconProvider, int? portOverride = null)
        {
            StopAdvertising();
            if (portOverride.HasValue) DiscoveryPort = portOverride.Value;

            _serverId = Guid.NewGuid().ToString("N").Substring(0, 8);
            _beaconProvider = beaconProvider;

            try
            {
                _broadcastClient = new UdpClient();
                _broadcastClient.EnableBroadcast = true;
                IsAdvertising = true;
                _broadcastTimer = 0f;
                SendBeaconNow();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LanDiscovery] Failed to start advertising: {ex.Message}");
                StopAdvertising();
            }
        }

        public void StopAdvertising()
        {
            IsAdvertising = false;
            _beaconProvider = null;
            if (_broadcastClient != null)
            {
                try { _broadcastClient.Close(); } catch { }
                _broadcastClient.Dispose();
                _broadcastClient = null;
            }
        }

        public void StartListening(int? portOverride = null)
        {
            StopListening();
            if (portOverride.HasValue) DiscoveryPort = portOverride.Value;

            UdpClient client = null;
            try
            {
                client = new UdpClient();
                client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                // On macOS / BSD sockets, SO_REUSEPORT (0x0200) is required so two MotorBrawl instances
                // running on the same Mac can bind the LAN discovery UDP port simultaneously!
                try
                {
                    client.Client.SetSocketOption(SocketOptionLevel.Socket, (SocketOptionName)0x0200, true);
                }
                catch { }
                client.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                client.Client.ReceiveTimeout = 500;

                var session = new ListenSession { Client = client, Stop = false };
                _listenSession = session;
                IsListening = true;
                _listenThread = new Thread(() => ListenLoop(session)) { IsBackground = true, Name = "MotorBrawl_LanDiscovery" };
                _listenThread.Start();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LanDiscovery] Failed to bind discovery port {DiscoveryPort}: {ex.Message}");
                if (client != null && (_listenSession == null || _listenSession.Client != client))
                {
                    try { client.Close(); } catch { }
                    try { client.Dispose(); } catch { }
                }
                StopListening();
            }
        }

        public void StopListening()
        {
            IsListening = false;
            ListenSession session = _listenSession;
            _listenSession = null;

            if (session != null)
            {
                session.Stop = true;
                if (session.Client != null)
                {
                    try { session.Client.Close(); } catch { }
                    try { session.Client.Dispose(); } catch { }
                }
            }

            if (_listenThread != null && _listenThread.IsAlive)
            {
                try { _listenThread.Join(700); } catch { }
                _listenThread = null;
            }
        }

        public void ClearServers()
        {
            Registry.Clear();
            OnServerListUpdated?.Invoke();
        }

        public List<DiscoveredServerInfo> GetDiscoveredServers()
        {
            return Registry.GetSnapshot();
        }

        public void SendBeaconNow()
        {
            if (!IsAdvertising || _broadcastClient == null || _beaconProvider == null) return;
            byte[] payload = _beaconProvider();
            if (payload == null || payload.Length == 0) return;

            // Send to LAN broadcast AND loopback for same-machine testing
            try
            {
                _broadcastClient.Send(payload, payload.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));
            }
            catch { }

            try
            {
                _broadcastClient.Send(payload, payload.Length, new IPEndPoint(IPAddress.Loopback, DiscoveryPort));
            }
            catch { }
        }

        private void Update()
        {
            if (IsAdvertising)
            {
                _broadcastTimer += Time.unscaledDeltaTime;
                if (_broadcastTimer >= 0.75f)
                {
                    _broadcastTimer = 0f;
                    SendBeaconNow();
                }
            }

            bool changed = false;
            int processed = 0;
            while (processed < MaxDequeuePerFrame && _incomingQueue.TryDequeue(out DiscoveredServerInfo info))
            {
                processed++;
                if (Registry.UpsertDetectChange(info))
                    changed = true;
            }

            if (IsListening)
            {
                _pruneTimer += Time.unscaledDeltaTime;
                if (_pruneTimer >= 1.0f)
                {
                    _pruneTimer = 0f;
                    if (Registry.PruneExpired(DateTime.UtcNow.Ticks, 4.5) > 0)
                        changed = true;
                }
            }

            if (changed)
                OnServerListUpdated?.Invoke();
        }

        private void ListenLoop(ListenSession session)
        {
            UdpClient client = session != null ? session.Client : null;
            while (session != null && !session.Stop && client != null)
            {
                try
                {
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = client.Receive(ref remote);
                    if (data != null && data.Length > 0)
                    {
                        string ip = remote.Address != null ? remote.Address.ToString() : "127.0.0.1";
                        if (LanDiscoveryProtocol.TryDecodeBeacon(data, data.Length, ip, DateTime.UtcNow.Ticks, out DiscoveredServerInfo info))
                        {
                            if (_incomingQueue.Count < MaxIncomingQueueSize)
                                _incomingQueue.Enqueue(info);
                        }
                    }
                }
                catch (SocketException)
                {
                    // Timeout or socket closed during shutdown
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch
                {
                    break;
                }
            }
        }

        private void OnDestroy()
        {
            StopAdvertising();
            StopListening();
        }

        public static string GetLocalLanIPv4()
        {
            try
            {
                using (Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
                {
                    socket.Connect("8.8.8.8", 65530);
                    if (socket.LocalEndPoint is IPEndPoint endPoint)
                        return endPoint.Address.ToString();
                }
            }
            catch { }

            try
            {
                foreach (IPAddress ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                        return ip.ToString();
                }
            }
            catch { }

            return "127.0.0.1";
        }
    }
}
