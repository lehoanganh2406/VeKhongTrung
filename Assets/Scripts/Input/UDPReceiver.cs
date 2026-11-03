using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Nhận gói UDP trên một thread nền.
    /// Thread nền CHỈ dùng API .NET (socket, lock) — không gọi Unity API.
    /// Chỉ giữ lại gói MỚI NHẤT (chuỗi JSON thô); việc parse JSON làm trên main thread.
    /// </summary>
    public class UDPReceiver : MonoBehaviour
    {
        public int Port { get; private set; }
        public bool IsListening => _running;

        readonly object _lock = new object();
        string _latestJson;
        long _sequence;          // tăng mỗi khi có gói mới (để main thread biết có dữ liệu mới)
        long _readSequence;
        long _totalPackets;

        Thread _thread;
        UdpClient _client;
        volatile bool _running;

        public long TotalPackets { get { lock (_lock) return _totalPackets; } }

        public void StartListening(int port)
        {
            StopListening();
            Port = port;
            try
            {
                _client = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
            }
            catch (SocketException e)
            {
                Debug.LogWarning($"[UDPReceiver] Không mở được cổng UDP {port}: {e.Message}. Dùng chuột.");
                _client = null;
                return;
            }
            _running = true;
            _thread = new Thread(ReceiveLoop) { IsBackground = true, Name = "UDPReceiver" };
            _thread.Start();
            Debug.Log($"[UDPReceiver] Đang nghe UDP 127.0.0.1:{port}");
        }

        /// <summary>Vòng lặp chạy trên thread nền: Receive() chặn tới khi có gói.</summary>
        void ReceiveLoop()
        {
            var remote = new IPEndPoint(IPAddress.Any, 0);
            while (_running)
            {
                try
                {
                    byte[] data = _client.Receive(ref remote);
                    string json = System.Text.Encoding.UTF8.GetString(data);
                    lock (_lock)
                    {
                        _latestJson = json;
                        _sequence++;
                        _totalPackets++;
                    }
                }
                catch (SocketException)
                {
                    // Socket bị đóng khi dừng, hoặc lỗi tạm thời -> thoát nếu đang dừng.
                    if (!_running) break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception)
                {
                    if (!_running) break;
                }
            }
        }

        /// <summary>
        /// Lấy gói mới nhất nếu có gói mới kể từ lần đọc trước (gọi trên main thread).
        /// </summary>
        public bool TryGetLatest(out string json)
        {
            lock (_lock)
            {
                if (_sequence == _readSequence || _latestJson == null)
                {
                    json = null;
                    return false;
                }
                _readSequence = _sequence;
                json = _latestJson;
                return true;
            }
        }

        public void StopListening()
        {
            _running = false;
            try { _client?.Close(); } catch (Exception) { /* bỏ qua */ }
            _client = null;
            if (_thread != null && _thread.IsAlive) _thread.Join(200);
            _thread = null;
        }

        void OnDestroy() => StopListening();
        void OnApplicationQuit() => StopListening();
    }
}
