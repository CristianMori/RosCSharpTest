// QnD test program to control turtlesim from windows using C#
// Cristian Mori

using System.Runtime.InteropServices;
using System.Text;

namespace RosTest
{
    

    internal class Program
    {
        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vKey);

        static void Main(string[] args)
        {
            Console.WriteLine("🤖 ROS Test Application Starting...");
            Console.WriteLine("=====================================");
            
            // Set up graceful shutdown
            var shutdownEvent = new ManualResetEvent(false);
            Console.CancelKeyPress += (sender, e) =>
            {
                Console.WriteLine("\n🛑 Ctrl+C received, shutting down gracefully...");
                e.Cancel = true; // Prevent immediate termination
                shutdownEvent.Set();
            };
            
            XmlRpcServer server = null;
            TcpRosServer tcpRosServer = null;
            
            try
            {
                // Use original hardcoded ports
                int xmlRpcPort = 12346;
                int tcpRosPort = 45678;
                
                Console.WriteLine($"🔍 Using hardcoded ports - XML-RPC: {xmlRpcPort}, TCPROS: {tcpRosPort}");
                
                server = new XmlRpcServer(xmlRpcPort);
                server.Start();

                Console.WriteLine("🌐 Detecting WSL network interface...");
                string wslIp = XmlRpcServer.GetWslInterfaceIp();
                string nodeUri = $"http://{wslIp}:{xmlRpcPort}/";
                
                Console.WriteLine("📡 Registering with ROS Master...");
                string rosMasterUrl = "http://localhost:11311/";
                string callerId = "/csharp_node2";
                string topic = "/turtle1/cmd_vel";
                string messageType = "geometry_msgs/Twist";

                string xmlRequest = $@"<?xml version='1.0'?>
<methodCall>
  <methodName>registerPublisher</methodName>
  <params>
    <param><value><string>{callerId}</string></value></param>
    <param><value><string>{topic}</string></value></param>
    <param><value><string>{messageType}</string></value></param>
    <param><value><string>{nodeUri}</string></value></param>
  </params>
</methodCall>";

                try
                {
                    using var httpClient = new HttpClient();
                    httpClient.Timeout = TimeSpan.FromSeconds(10);
                    var content = new StringContent(xmlRequest, Encoding.UTF8, "text/xml");
                    var response = httpClient.PostAsync(rosMasterUrl, content).Result;
                    var responseString = response.Content.ReadAsStringAsync().Result;

                    if (response.IsSuccessStatusCode)
                    {
                        Console.WriteLine($"✅ Successfully registered with ROS Master");
                        Console.WriteLine($"   Topic: {topic}");
                        Console.WriteLine($"   Message Type: {messageType}");
                        Console.WriteLine($"   Node URI: {nodeUri}");
                    }
                    else
                    {
                        Console.WriteLine($"⚠️  ROS Master registration failed with status: {response.StatusCode}");
                    }
                    
                    Console.WriteLine($"📄 ROS Master response:");
                    Console.WriteLine($"   {responseString.Replace("\n", "\n   ")}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"💥 Failed to register with ROS Master: {ex.Message}");
                    Console.WriteLine($"   Make sure ROS Master is running on {rosMasterUrl}");
                    Console.WriteLine($"   You can start it with: roscore");
                }

                Console.WriteLine("🎮 Starting TCPROS publisher...");
                tcpRosServer = new TcpRosServer(tcpRosPort);
                tcpRosServer.Start();

                Console.WriteLine("=====================================");
                Console.WriteLine("🎯 Application Ready! Use arrow keys to control:");
                Console.WriteLine("   ↑ Up Arrow: Move forward");
                Console.WriteLine("   ↓ Down Arrow: Move backward");
                Console.WriteLine("   ← Left Arrow: Turn left");
                Console.WriteLine("   → Right Arrow: Turn right");
                Console.WriteLine("   Q: Quit application");
                Console.WriteLine("   Ctrl+C: Graceful shutdown");
                Console.WriteLine("=====================================");

                // Main application loop
                while (!shutdownEvent.WaitOne(5)) // Check for shutdown every 5ms
                {
                    tcpRosServer.Up = (GetAsyncKeyState((int)ConsoleKey.UpArrow) & 0x8000) != 0;
                    tcpRosServer.Down = (GetAsyncKeyState((int)ConsoleKey.DownArrow) & 0x8000) != 0;
                    tcpRosServer.Left = (GetAsyncKeyState((int)ConsoleKey.LeftArrow) & 0x8000) != 0;
                    tcpRosServer.Right = (GetAsyncKeyState((int)ConsoleKey.RightArrow) & 0x8000) != 0;
                    
                    // Check for Q key to quit
                    if ((GetAsyncKeyState((int)ConsoleKey.Q) & 0x8000) != 0)
                    {
                        Console.WriteLine("🛑 Q key pressed, shutting down...");
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"💥 Unexpected error: {ex.Message}");
                Console.WriteLine($"   Stack trace: {ex.StackTrace}");
            }
            finally
            {
                Console.WriteLine("🛑 Shutting down...");
                
                // Stop servers in reverse order
                if (tcpRosServer != null)
                {
                    tcpRosServer.Stop();
                    tcpRosServer.Dispose();
                }
                
                if (server != null)
                {
                    server.Stop();
                    server.Dispose();
                }
                
                Console.WriteLine("✅ Application stopped successfully");
            }
        }
    }
}
