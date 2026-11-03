using System;
using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Nguồn bàn tay từ tracker Python qua UDP (desktop). Dùng UDPReceiver (thread nền);
    /// parse JSON trên main thread. HasData = có gói trong GameConfig.InputTimeout giây gần nhất.
    /// </summary>
    public class UdpHandSource : IHandInputSource
    {
        readonly UDPReceiver _receiver;
        HandPacket _last;
        float _lastTime = -999f;

        public event Action<HandPacket, float> PacketProcessed;

        public UdpHandSource(UDPReceiver receiver) { _receiver = receiver; }

        public UDPReceiver Receiver => _receiver;
        public string Name => "Bàn tay (UDP)";
        public bool IsAvailable => !Application.isMobilePlatform;
        public bool HasData => Time.unscaledTime - _lastTime <= GameConfig.InputTimeout;
        public bool Detected => _last != null && _last.detected;
        public Vector2 ViewportPos => _last == null ? new Vector2(0.5f, 0.5f) : new Vector2(Mathf.Clamp01(_last.x), Mathf.Clamp01(_last.y));
        public GestureType Gesture => Detected ? GestureTypeExt.Parse(_last.gesture) : GestureType.None;
        public bool NeedsSmoothing => true;
        public bool SupportsDwell => true;
        public float Fps { get; private set; }
        public float LatencyMs { get; private set; }

        public void Tick(Camera cam)
        {
            if (_receiver == null || !_receiver.TryGetLatest(out string json)) return;
            HandPacket p;
            try { p = JsonUtility.FromJson<HandPacket>(json); }
            catch (Exception) { return; }
            if (p == null) return;
            _last = p;
            _lastTime = Time.unscaledTime;
            Fps = p.fps;
            if (p.ts > 0) LatencyMs = Mathf.Max(0f, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - p.ts);
            PacketProcessed?.Invoke(p, LatencyMs);
        }

        public void Shutdown() => _receiver?.StopListening();
    }
}
