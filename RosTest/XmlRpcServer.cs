using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net;
using System.Text;

namespace RosTest
{
    /// <summary>
    /// XmlRpc Server to commnicate with the ROS master
    /// </summary>
    public class XmlRpcServer : IDisposable
    {
        private readonly HttpListener _listener;
        private readonly int _port;
        private Thread _listenerThread;
        private readonly CancellationTokenSource _cancellationTokenSource;
        private volatile bool _disposed = false;

        public XmlRpcServer(int port)
        {
            _port = port;
            _listener = new HttpListener();
            _listener.Prefixes.Add($"http://+:{_port}/");
            _cancellationTokenSource = new CancellationTokenSource();
        }

        public void Start()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(XmlRpcServer));

            _listener.Start();
            Console.WriteLine($"✅ XML-RPC server started successfully on port {_port}");
            Console.WriteLine($"   This server handles ROS topic requests from subscribers");
            _listenerThread = new Thread(ListenLoop);
            _listenerThread.IsBackground = true;
            _listenerThread.Start();
        }

        public void Stop()
        {
            if (_disposed) return;

            Console.WriteLine("🛑 Stopping XML-RPC server...");
            _cancellationTokenSource.Cancel();
            _listener.Stop();

            if (_listenerThread != null && _listenerThread.IsAlive)
            {
                _listenerThread.Join(TimeSpan.FromSeconds(5));
                if (_listenerThread.IsAlive)
                {
                    Console.WriteLine("⚠️  XML-RPC server thread did not stop gracefully");
                }
            }
        }

        private void ListenLoop()
        {
            Console.WriteLine($"🔄 XML-RPC server listening for incoming connections...");
            try
            {
                while (!_cancellationTokenSource.Token.IsCancellationRequested)
                {
                    var context = _listener.GetContext();
                    Console.WriteLine($"📡 Received XML-RPC request from {context.Request.RemoteEndPoint}");
                    ThreadPool.QueueUserWorkItem(_ => HandleRequest(context));
                }
            }
            catch (HttpListenerException ex)
            {
                if (!_cancellationTokenSource.Token.IsCancellationRequested)
                {
                    Console.WriteLine($"💥 XML-RPC server error: {ex.Message}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"💥 Unexpected error in XML-RPC server: {ex.Message}");
            }
        }

        private void HandleRequest(HttpListenerContext context)
        {
            try
            {
                using var reader = new StreamReader(context.Request.InputStream, context.Request.ContentEncoding);
                string xml = reader.ReadToEnd();

                Console.WriteLine($"📄 Raw XML-RPC request received:");
                Console.WriteLine($"   {xml.Replace("\n", "\n   ")}");

                Console.WriteLine($"📋 Request headers:");
                foreach (string key in context.Request.Headers.AllKeys)
                {
                    Console.WriteLine($"   {key}: {context.Request.Headers[key]}");
                }

                if (xml.Contains("<methodName>requestTopic</methodName>"))
                {
                    Console.WriteLine($"🎯 Processing requestTopic method...");
                    string wslIp = GetWslInterfaceIp();
                    Console.WriteLine($"🌐 Using WSL interface IP: {wslIp}");
                    string response = BuildRequestTopicResponse(wslIp);
                    byte[] buffer = Encoding.UTF8.GetBytes(response);

                    context.Response.StatusCode = 200;
                    context.Response.ContentType = "text/xml";
                    context.Response.ContentEncoding = Encoding.UTF8;
                    context.Response.ContentLength64 = buffer.Length;

                    using var output = context.Response.OutputStream;
                    output.Write(buffer, 0, buffer.Length);
                    Console.WriteLine($"✅ Successfully responded to requestTopic with TCPROS endpoint: {wslIp}:45678");
                }
                else
                {
                    Console.WriteLine($"❌ Unknown XML-RPC method received");
                    context.Response.StatusCode = 500;
                    using var output = context.Response.OutputStream;
                    byte[] buffer = Encoding.UTF8.GetBytes("<methodResponse><fault><value><string>Method not supported</string></value></fault></methodResponse>");
                    output.Write(buffer, 0, buffer.Length);
                    Console.WriteLine($"⚠️  Sent error response for unsupported method");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"💥 Exception while handling XML-RPC request: {ex.Message}");
                Console.WriteLine($"   Stack trace: {ex.StackTrace}");
            }
        }

        /// <summary>
        /// Search the interface for the WSL subsystem 
        /// </summary>
        /// <returns>The name of the interface for the WSL subsystem</returns>
        public static string GetWslInterfaceIp()
        {
            try
            {
                Console.WriteLine("🔍 Scanning network interfaces...");
                // Get all network interfaces
                var interfaces = NetworkInterface.GetAllNetworkInterfaces();
                Console.WriteLine($"   Found {interfaces.Length} network interfaces");

                // Look for WSL interface (usually starts with "vEthernet (WSL)" or similar)
                var wslInterface = interfaces.FirstOrDefault(ni =>
                    ni.Name.Contains("WSL", StringComparison.OrdinalIgnoreCase) ||
                    ni.Name.Contains("vEthernet", StringComparison.OrdinalIgnoreCase) ||
                    ni.Description.Contains("WSL", StringComparison.OrdinalIgnoreCase));

                if (wslInterface != null)
                {
                    Console.WriteLine($"🎯 Found WSL interface: {wslInterface.Name}");
                    Console.WriteLine($"   Description: {wslInterface.Description}");
                    Console.WriteLine($"   Status: {wslInterface.OperationalStatus}");

                    var ipProperties = wslInterface.GetIPProperties();
                    var ipv4Address = ipProperties.UnicastAddresses
                        .FirstOrDefault(addr => addr.Address.AddressFamily == AddressFamily.InterNetwork);

                    if (ipv4Address != null)
                    {
                        Console.WriteLine($"✅ Using WSL interface IP: {ipv4Address.Address}");
                        return ipv4Address.Address.ToString();
                    }
                    else
                    {
                        Console.WriteLine($"⚠️  WSL interface found but no IPv4 address available");
                    }
                }
                else
                {
                    Console.WriteLine($"⚠️  No WSL interface found by name/description");
                }

                // Fallback: try to find any interface with IP in the 172.x.x.x range (common WSL range)
                Console.WriteLine("🔍 Searching for interfaces with 172.x.x.x IP addresses...");
                foreach (var ni in interfaces)
                {
                    if (ni.OperationalStatus == OperationalStatus.Up)
                    {
                        var ipProperties = ni.GetIPProperties();
                        var ipv4Address = ipProperties.UnicastAddresses
                            .FirstOrDefault(addr => addr.Address.AddressFamily == AddressFamily.InterNetwork);

                        if (ipv4Address != null)
                        {
                            string ip = ipv4Address.Address.ToString();
                            if (ip.StartsWith("172."))
                            {
                                Console.WriteLine($"✅ Found potential WSL interface: {ni.Name}");
                                Console.WriteLine($"   IP: {ip}");
                                Console.WriteLine($"   Description: {ni.Description}");
                                return ip;
                            }
                        }
                    }
                }

                // If no WSL interface found, return localhost
                Console.WriteLine("⚠️  No WSL interface found, using localhost (127.0.0.1)");
                Console.WriteLine("   This may not work for WSL communication");
                return "127.0.0.1";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"💥 Error detecting WSL IP: {ex.Message}");
                Console.WriteLine("   Using localhost as fallback");
                return "127.0.0.1";
            }
        }

        private string BuildRequestTopicResponse(string ip)
        {
            return $@"<?xml version='1.0'?>
<methodResponse>
  <params>
    <param>
      <value>
        <array><data>
          <value><i4>1</i4></value>
          <value><string>Ready on TCPROS</string></value>
          <value>
            <array><data>
              <value><string>TCPROS</string></value>
              <value><string>{ip}</string></value>
              <value><int>45678</int></value>
            </data></array>
          </value>
        </data></array>
      </value>
    </param>
  </params>
</methodResponse>";
        }

        public void Dispose()
        {
            if (_disposed) return;

            Stop();
            _cancellationTokenSource?.Dispose();
            _listener?.Close();
            _disposed = true;
        }
    }
}
