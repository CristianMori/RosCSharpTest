
# Network and Port Usage in ROS-C# Integration

This document outlines the network ports used during the custom C# publisher integration with ROS (Robot Operating System). It also explains firewall considerations and how traffic is routed between Windows and WSL.

---

## 🔁 Flow of Communication

1. **Start `turtlesim_node` in WSL** (it registers with `roscore` as a subscriber).
2. **Start the C# Publisher on Windows**.
3. The C# Publisher sends an **XML-RPC `registerPublisher`** request to the ROS Master (`roscore`) at port **11311**.
4. The ROS Master records the publisher’s info (URI, topic, etc.).
5. `turtlesim_node` notices a new publisher and sends an XML-RPC `requestTopic` to the C# publisher.
6. The C# XML-RPC server responds with IP and port (e.g., `TCPROS` via port **45678**).
7. `turtlesim_node` connects to the C# TCPROS server and starts receiving binary messages (e.g., `Twist` messages).
8. The connection remains open for streaming.

---

## 🌐 Default Port Numbers

| Port | Description                  |
|------|------------------------------|
| 11311 | ROS Master (XML-RPC)         |
| 12346 | XML-RPC Server in C# (custom) |
| 45678 | TCPROS Server in C# (custom) |

These can be changed but must match on both sides.

---

## 🧱 ROS Architecture Roles

| Component      | Role        | Protocol  | Port       |
|----------------|-------------|-----------|------------|
| ROS Master     | XML-RPC Server | XML-RPC | 11311       |
| C# Publisher   | XML-RPC Client & TCP Server | XML-RPC / TCP | 12346 / 45678 |
| turtlesim_node | XML-RPC Client & TCP Client | XML-RPC / TCP | dynamic      |

---

## 🔥 Required Windows Firewall Rules

If the C# Publisher runs in Windows and ROS is in WSL, you need to allow incoming connections:

```cmd
netsh advfirewall firewall add rule name="ROS XML-RPC" dir=in action=allow protocol=TCP localport=12346
netsh advfirewall firewall add rule name="ROS TCPROS" dir=in action=allow protocol=TCP localport=45678
```

These rules allow the WSL-based ROS subscriber to call into the Windows-based XML-RPC and TCP servers.

---

## 🧠 Localhost vs. WSL IP

- WSL **cannot** access Windows services on `localhost:<port>`.
- Instead, WSL connects via the **WSL gateway IP** (e.g., `172.21.144.1`).
- Conversely, Windows **can** access WSL services using `localhost` if WSL is listening.

**Tip:** Use `ip route` inside WSL to find the gateway address.

---

## ⚠️ Port Conflicts

If Windows has a service on the same port as your C# server (e.g., port 8080):

- WSL will not be able to bind to that port.
- Use an alternative port or stop the conflicting Windows service.

Check port usage in PowerShell:

```powershell
netstat -ano | findstr :8080
Get-Process -Id (Get-NetTCPConnection -LocalPort 8080).OwningProcess
```

---

## 📈 Diagram

Refer to the included `network-diagram.png` for a visual overview of communication flow and port usage.
