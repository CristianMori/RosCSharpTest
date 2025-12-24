# Native ROS Publisher in C# (No rosbridge_suite)

This project demonstrates how to **publish ROS messages directly from a C# application**, without using `rosbridge_suite`, `roslibjs`, or any Python/WebSocket bridge.

We build a minimal but functional implementation of:
- XML-RPC server to communicate with the ROS Master
- TCPROS server to stream serialized ROS messages (e.g., `geometry_msgs/Twist`)
- Full integration tested with `turtlesim`

---

## 🚀 Getting Started

### Prerequisites

- ROS 1 (tested with Noetic) running on WSL or a Linux VM
- turtlesim (`sudo apt install ros-noetic-turtlesim`)
- Visual Studio (Windows) with .NET Framework
- Proper firewall rules (see below)

### Running turtlesim

```bash
roscore
# In a separate terminal
rosrun turtlesim turtlesim_node
```

### Build and Run (Windows C#)

- Open the solution in Visual Studio
- Build and run as Administrator (for binding to external IP and listening on ports)
- Use keyboard to control the turtle (arrow keys, `Q` to quit)

---

## 🔁 Message Flow

```text
1. 🐢 turtlesim starts and registers /turtle1/cmd_vel as a subscriber (to the ROS master via XML-RPC)

2. 💬 Your C# node registers itself as a publisher for /turtle1/cmd_vel to the ROS master (via XML-RPC on port 11311)

3. 🔍 turtlesim asks ROS master for info on publishers for /turtle1/cmd_vel

4. 🔁 ROS master replies with your C# node URI

5. 🤝 turtlesim sends an XML-RPC `requestTopic` call to your C# server (XML-RPC server on port 12346)

6. 📡 Your server replies with IP + port of the TCPROS server (e.g., port 45678)

7. 🔌 turtlesim connects to your TCPROS server and performs a header handshake

8. 📤 Your C# app starts sending serialized Twist messages (binary format) over TCP

9. 🐢 turtlesim receives the messages and moves
```

---

## 🔐 Firewall Rules (Windows)

You must allow ROS to reach your services running in Windows:

```cmd
netsh advfirewall firewall add rule name="ROS XML-RPC" dir=in action=allow protocol=TCP localport=12346
netsh advfirewall firewall add rule name="ROS TCPROS" dir=in action=allow protocol=TCP localport=45678
```

---

## 🌐 Network Tips

- ROS is running in **WSL**, and the C# app is running in **Windows**.
- Windows can usually reach WSL via `localhost`, but **WSL must reach Windows via its gateway IP** (e.g., `172.21.144.1`).
- Always bind your C# XML-RPC/TCPROS servers to the Windows IP reachable by WSL.

---

## 🧪 Exploring ROS Topics

```bash
rostopic list                         # Show all topics
rostopic info /turtle1/cmd_vel       # Show publishers/subscribers for topic
rostopic type /turtle1/cmd_vel       # Show message type
rosmsg show geometry_msgs/Twist      # Show message structure
```

---

## 📖 References

- ROS XML-RPC protocol: https://wiki.ros.org/ROS/Master_API
- TCPROS protocol: https://wiki.ros.org/ROS/TCPROS
- Message definition format: https://wiki.ros.org/msg
- rosmsg & rostopic tools: https://wiki.ros.org/rostopic

---

## 🧠 Why Not rosbridge_suite?

While `rosbridge_suite` is excellent for **web-based applications** (like JavaScript + WebSocket clients), it introduces extra latency, complexity, and dependencies.

By using direct XML-RPC + TCPROS, we:
- Eliminate middleware
- Improve performance
- Understand ROS at the protocol level
- Unlock full control from native apps like C#, C++, or even game engines

---

## 🐍 turtlesim in Action

If you see the turtle moving, you're not dreaming. You’ve successfully built a native C# ROS publisher.

---

## 🛠️ Next Steps

- Add a subscriber in C# (e.g., listen to `/turtle1/pose`)
- Build a Unity3D visualization of the turtle
- Bridge data from industrial sensors to ROS in real time

---

Happy Hacking! 🐢⚙️🚀