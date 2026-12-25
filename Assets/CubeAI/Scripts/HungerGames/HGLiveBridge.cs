using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

[Serializable]
public class HGLiveEvent
{
    public string type;      // chat, gift, like, follow, share, status
    public string user;      // @uniqueId
    public string comment;   // texte du chat
    public string giftName;  // Rose, Doughnut, Galaxy...
    public int diamonds;     // valeur en diamants TikTok
    public int count = 1;    // répétition / nombre de likes
}

/// Récepteur UDP local (JSON par datagramme) pour le pont TikTok Node.js.
/// Non bloquant, tolérant aux déconnexions/redémarrages du pont.
public class HGLiveBridge : IDisposable
{
    readonly int port;
    readonly ConcurrentQueue<HGLiveEvent> queue = new ConcurrentQueue<HGLiveEvent>();
    UdpClient client;
    Thread thread;
    volatile bool running;
    public float LastPacketTime { get; private set; } = -999f;
    public bool Connected => Time.unscaledTime - LastPacketTime < 30f;
    public int PacketsReceived { get; private set; }

    public HGLiveBridge(int port) { this.port = port; }

    public void Start()
    {
        if (running) return;
        running = true;
        thread = new Thread(Loop) { IsBackground = true, Name = "HGLiveBridgeUDP" };
        thread.Start();
    }

    void Loop()
    {
        while (running)
        {
            try
            {
                client = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
                client.Client.ReceiveTimeout = 1000;
                var ep = new IPEndPoint(IPAddress.Any, 0);
                while (running)
                {
                    try
                    {
                        var bytes = client.Receive(ref ep);
                        if (bytes == null || bytes.Length == 0) continue;
                        string json = Encoding.UTF8.GetString(bytes).Trim();
                        if (string.IsNullOrEmpty(json)) continue;
                        var ev = JsonUtility.FromJson<HGLiveEvent>(json);
                        if (ev != null && !string.IsNullOrEmpty(ev.type))
                        {
                            queue.Enqueue(ev);
                            PacketsReceived++;
                        }
                    }
                    catch (SocketException se) when (se.SocketErrorCode == SocketError.TimedOut) { }
                }
            }
            catch (Exception e)
            {
                if (running) Debug.LogWarning($"[HGLIVE] UDP port {port} : {e.Message} (nouvelle tentative dans 2 s)");
                Thread.Sleep(2000);
            }
            finally
            {
                try { client?.Close(); } catch { }
                client = null;
            }
        }
    }

    public bool TryDequeue(out HGLiveEvent ev)
    {
        if (queue.TryDequeue(out ev)) { LastPacketTime = Time.unscaledTime; return true; }
        return false;
    }

    public void Dispose()
    {
        running = false;
        try { client?.Close(); } catch { }
        try { if (thread != null && thread.IsAlive) thread.Join(500); } catch { }
    }
}
