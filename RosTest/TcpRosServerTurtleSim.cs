using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace RosTest
{
    /// <summary>
    /// Simple implementation of a TcpRps protocol server. Very specialized for the turlesim twist message
    /// </summary>
    public class TcpRosServer : IDisposable
    {
        private readonly int _port;
        private Thread _tcpThread;
        private readonly CancellationTokenSource _cancellationTokenSource;
        private TcpListener _tcpListener;
        private volatile bool _disposed = false;
        private readonly object _lockObject = new object();

        public TcpRosServer(int port)
        {
            _port = port;
            _cancellationTokenSource = new CancellationTokenSource();
        }

        public void Start()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(TcpRosServer));

            _tcpThread = new Thread(Run);
            _tcpThread.IsBackground = true;
            _tcpThread.Start();
            Console.WriteLine($"🚀 TCPROS server thread started");
        }

        public void Stop()
        {
            if (_disposed) return;

            Console.WriteLine($"🛑 Stopping TCPROS server...");
            _cancellationTokenSource.Cancel();

            lock (_lockObject)
            {
                _tcpListener?.Stop();
            }

            if (_tcpThread != null && _tcpThread.IsAlive)
            {
                _tcpThread.Join(TimeSpan.FromSeconds(5));
                if (_tcpThread.IsAlive)
                {
                    Console.WriteLine("⚠️  TCPROS server thread did not stop gracefully");
                }
            }
        }

        // Thread-safe properties for movement control
        private volatile bool _up = false;
        private volatile bool _down = false;
        private volatile bool _left = false;
        private volatile bool _right = false;

        public bool Up
        {
            get => _up;
            set => _up = value;
        }

        public bool Down
        {
            get => _down;
            set => _down = value;
        }

        public bool Left
        {
            get => _left;
            set => _left = value;
        }

        public bool Right
        {
            get => _right;
            set => _right = value;
        }

        private void Run()
        {
            try
            {
                lock (_lockObject)
                {
                    _tcpListener = new TcpListener(IPAddress.Any, _port);
                    _tcpListener.Start();
                }

                Console.WriteLine($"✅ TCPROS server listening on port {_port}");
                Console.WriteLine($"   This server publishes geometry_msgs/Twist messages to subscribers");

                while (!_cancellationTokenSource.Token.IsCancellationRequested)
                {
                    Console.WriteLine($"👂 Waiting for TCPROS subscriber connections...");

                    TcpClient client = null;
                    try
                    {
                        lock (_lockObject)
                        {
                            if (_tcpListener != null)
                            {
                                client = _tcpListener.AcceptTcpClient();
                            }
                        }

                        if (client == null) break;

                        Console.WriteLine($"🔗 Subscriber connected from {client.Client.RemoteEndPoint}");
                        HandleClient(client);
                    }
                    catch (SocketException ex) when (_cancellationTokenSource.Token.IsCancellationRequested)
                    {
                        // Expected when stopping
                        break;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"💥 Error accepting TCP connection: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"💥 Error in TCPROS server: {ex.Message}");
            }
            finally
            {
                lock (_lockObject)
                {
                    _tcpListener?.Stop();
                }
                Console.WriteLine($"✅ TCPROS server stopped");
            }
        }

        private void HandleClient(TcpClient client)
        {
            using (client)
            {
                try
                {
                    NetworkStream stream = client.GetStream();
                    byte[] buffer = new byte[4096];
                    int bytesRead = stream.Read(buffer, 0, buffer.Length);
                    string header = Encoding.ASCII.GetString(buffer, 0, bytesRead);
                    Console.WriteLine($"📋 Received TCPROS connection header:");
                    Console.WriteLine($"   {header.Replace("\n", "\n   ")}");

                    using var ms = new MemoryStream();
                    using var bw = new BinaryWriter(ms);

                    string[] fields =
                    {
                        "type=geometry_msgs/Twist",
                        "md5sum=9f195f881246fdfa2798d1d3eebca84a",
                        "message_definition=geometry_msgs/Twist message",
                        "callerid=csharp_node"
                    };

                    using var headerStream = new MemoryStream();
                    using var headerWriter = new BinaryWriter(headerStream);

                    foreach (string field in fields)
                    {
                        byte[] fieldBytes = Encoding.ASCII.GetBytes(field);
                        headerWriter.Write((UInt32)fieldBytes.Length);
                        headerWriter.Write(fieldBytes);
                    }

                    byte[] headerBytes = headerStream.ToArray();
                    bw.Write((UInt32)headerBytes.Length);
                    bw.Write(headerBytes);

                    stream.Write(ms.ToArray(), 0, (int)ms.Length);
                    Console.WriteLine($"✅ Sent TCPROS handshake header to subscriber");
                    Console.WriteLine($"📊 Starting message publishing loop (20 Hz)...");

                    // Publishing loop
                    while (!_cancellationTokenSource.Token.IsCancellationRequested)
                    {
                        double[] values = { 0.0, 0.0, 0.0, 0.0, 0.0, 0.0 };
                        if (_up)
                            values[0] = 1.0;
                        if (_down)
                            values[0] = -1.0;
                        if (_left)
                            values[5] = 1.0;
                        if (_right)
                            values[5] = -1.0;

                        using var msgStream = new MemoryStream();
                        using var msgWriter = new BinaryWriter(msgStream);

                        foreach (double val in values)
                            msgWriter.Write(val);

                        byte[] msgBytes = msgStream.ToArray();
                        byte[] msgLength = BitConverter.GetBytes((UInt32)msgBytes.Length);

                        stream.Write(msgLength, 0, msgLength.Length);
                        stream.Write(msgBytes, 0, msgBytes.Length);

                        // Only log when there's actual movement to reduce console spam
                        if (_up || _down || _left || _right)
                        {
                            Console.WriteLine($"🎮 Published Twist: linear.x={values[0]:F1}, angular.z={values[5]:F1}");
                        }

                        // Use cancellation token for sleep
                        if (_cancellationTokenSource.Token.WaitHandle.WaitOne(50))
                        {
                            break; // Cancellation requested
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"💥 Exception in TCPROS publishing loop: {ex.Message}");
                }
                finally
                {
                    Console.WriteLine($"🔌 TCPROS connection closed");
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;

            Stop();
            _cancellationTokenSource?.Dispose();
            _disposed = true;
        }
    }
}
