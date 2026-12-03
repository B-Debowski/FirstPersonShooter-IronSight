using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using UnityEngine;

namespace IronSight.Networking
{
    public struct LocalInterfaceAddress
    {
        public string Label;
        public string Address;
        public bool IsVpn;
        public bool IsVirtualSwitch;
    }

    public sealed class NatDiscoveryResult
    {
        public string LocalIp = "127.0.0.1";
        public string PublicEndpoint = "Checking...";
        public string UpnpStatus = "Checking router UPnP...";
        public bool UpnpSucceeded;
    }

    /// <summary>
    /// Network diagnostics and NAT traversal helper:
    /// - Lists active LAN and Mesh VPN (NetBird/WireGuard/Radmin/Tailscale/ZeroTier) interfaces,
    /// - Resolves IPv4/IPv6/domain endpoints,
    /// - Probes RFC 5389 STUN servers on the active game socket,
    /// - Attempts automatic UPnP IGD router port forwarding (TCP & UDP),
    /// - Runs a full live loopback + STUN + target reachability self-test.
    /// </summary>
    public static class NatHelper
    {
        private static readonly (string host, int port)[] StunServers =
        {
            ("stun.l.google.com", 19302),
            ("stun1.l.google.com", 19302),
            ("stun.cloudflare.com", 3478)
        };

        public static string GetLocalLanIp()
        {
            List<LocalInterfaceAddress> all = GetAllLocalIps();
            foreach (LocalInterfaceAddress item in all)
            {
                if (!item.IsVpn && !item.IsVirtualSwitch && !item.Address.Contains(":"))
                    return item.Address;
            }
            foreach (LocalInterfaceAddress item in all)
            {
                if (!item.IsVirtualSwitch && !item.Address.Contains(":"))
                    return item.Address;
            }

            try
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
                socket.Connect("8.8.8.8", 65530);
                if (socket.LocalEndPoint is IPEndPoint ep)
                    return ep.Address.ToString();
            }
            catch { }

            return all.Count > 0 ? all[0].Address : "127.0.0.1";
        }

        public static string GetPrimaryVpnIp()
        {
            foreach (LocalInterfaceAddress item in GetAllLocalIps())
            {
                if (item.IsVpn) return item.Address;
            }
            return null;
        }

        public static string FormatHostAddressSummary(int port)
        {
            List<LocalInterfaceAddress> list = GetAllLocalIps();
            var parts = new List<string>();
            foreach (LocalInterfaceAddress item in list)
            {
                if (item.IsVirtualSwitch) continue;
                string addr = item.Address.Contains(":") ? $"[{item.Address}]:{port}" : $"{item.Address}:{port}";
                parts.Add($"{item.Label}: {addr}");
                if (parts.Count >= 3) break;
            }
            return parts.Count > 0 ? string.Join("  |  ", parts) : $"127.0.0.1:{port}";
        }

        public static List<LocalInterfaceAddress> GetAllLocalIps()
        {
            var result = new List<LocalInterfaceAddress>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    string nameLower = ((ni.Name ?? "") + " " + (ni.Description ?? "")).ToLowerInvariant();
                    bool isHypervisor = nameLower.Contains("virtualbox")
                        || nameLower.Contains("vmware")
                        || nameLower.Contains("vethernet")
                        || nameLower.Contains("wsl")
                        || nameLower.Contains("hyper-v")
                        || nameLower.Contains("loopback");

                    bool isVpnName = nameLower.Contains("netbird")
                        || nameLower.Contains("wt0")
                        || nameLower.Contains("wireguard")
                        || nameLower.Contains("radmin")
                        || nameLower.Contains("tailscale")
                        || nameLower.Contains("zerotier")
                        || nameLower.Contains("hamachi")
                        || nameLower.Contains("tap-")
                        || nameLower.Contains("tun")
                        || nameLower.Contains("wintun");

                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        IPAddress ip = ua.Address;
                        if (IPAddress.IsLoopback(ip)) continue;

                        if (ip.AddressFamily == AddressFamily.InterNetwork)
                        {
                            byte[] b = ip.GetAddressBytes();
                            if (b[0] == 169 && b[1] == 254) continue; // APIPA

                            bool cgnatVpnRange = (b[0] == 100 && b[1] >= 64 && b[1] <= 127) // Tailscale/NetBird CGNAT range
                                || b[0] == 26 // Radmin VPN
                                || b[0] == 25; // Hamachi
                            bool isVpn = isVpnName || cgnatVpnRange;

                            string label = ClassifyLabel(ni, isVpn, isHypervisor);
                            result.Add(new LocalInterfaceAddress
                            {
                                Label = label,
                                Address = ip.ToString(),
                                IsVpn = isVpn,
                                IsVirtualSwitch = isHypervisor && !isVpn
                            });
                        }
                        else if (ip.AddressFamily == AddressFamily.InterNetworkV6 && !ip.IsIPv6LinkLocal && !ip.IsIPv6SiteLocal)
                        {
                            string s = ip.ToString();
                            if (!s.StartsWith("fe80", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("fd", StringComparison.OrdinalIgnoreCase))
                            {
                                result.Add(new LocalInterfaceAddress
                                {
                                    Label = "IPv6",
                                    Address = s,
                                    IsVpn = isVpnName,
                                    IsVirtualSwitch = isHypervisor && !isVpnName
                                });
                            }
                        }
                    }
                }
            }
            catch { }

            result.Sort((a, b) =>
            {
                int Score(LocalInterfaceAddress x)
                {
                    if (x.IsVirtualSwitch) return 3;
                    if (x.IsVpn) return 0; // Highlight Mesh VPN right up top when available!
                    if (!x.Address.Contains(":")) return 1;
                    return 2;
                }
                return Score(a).CompareTo(Score(b));
            });

            return result;
        }

        private static string ClassifyLabel(NetworkInterface ni, bool isVpn, bool isHypervisor)
        {
            string n = (ni.Name ?? "").ToLowerInvariant();
            string d = (ni.Description ?? "").ToLowerInvariant();
            if (isVpn)
            {
                if (n.Contains("wt0") || d.Contains("netbird")) return "VPN NetBird";
                if (d.Contains("radmin") || n.Contains("radmin")) return "VPN Radmin";
                if (d.Contains("tailscale") || n.Contains("tailscale")) return "VPN Tailscale";
                if (d.Contains("zerotier")) return "VPN ZeroTier";
                if (d.Contains("wireguard")) return "VPN WireGuard";
                return "VPN";
            }
            if (isHypervisor) return "VM Switch";
            if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || n.Contains("wi-fi") || n.Contains("wlan"))
                return "Wi-Fi LAN";
            return "Ethernet LAN";
        }

        public static bool TryResolveEndPoint(string hostOrIp, int port, out IPEndPoint endPoint, out string error)
        {
            endPoint = null;
            error = null;

            if (string.IsNullOrWhiteSpace(hostOrIp))
            {
                error = "Enter a valid IP address or hostname.";
                return false;
            }

            string trimmed = hostOrIp.Trim().Trim('"', '\'');
            if (trimmed.StartsWith("udp://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("tcp://", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(6);
            }
            else if (trimmed.StartsWith("ws://", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(5);
            }
            else if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(7);
            }
            else if (trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(8);
            }

            int slashIdx = trimmed.IndexOf('/');
            if (slashIdx > 0) trimmed = trimmed.Substring(0, slashIdx);

            // Handle bracketed IPv6: [2001:db8::1]:7777
            if (trimmed.StartsWith("["))
            {
                int closeBracket = trimmed.IndexOf(']');
                if (closeBracket > 1)
                {
                    string ipPart = trimmed.Substring(1, closeBracket - 1);
                    if (closeBracket + 2 <= trimmed.Length && trimmed[closeBracket + 1] == ':' &&
                        int.TryParse(trimmed.Substring(closeBracket + 2), out int p6))
                    {
                        port = p6;
                    }
                    trimmed = ipPart;
                }
            }
            else
            {
                // Support "ipv4:port" or "domain.com:port" (ignore raw multi-colon IPv6 without brackets)
                int firstColon = trimmed.IndexOf(':');
                int lastColon = trimmed.LastIndexOf(':');
                if (firstColon > 0 && firstColon == lastColon &&
                    int.TryParse(trimmed.Substring(lastColon + 1).Trim(), out int parsedPort))
                {
                    trimmed = trimmed.Substring(0, lastColon).Trim();
                    port = parsedPort;
                }
            }

            if (port < 1 || port > 65535)
            {
                error = "Port must be between 1 and 65535.";
                return false;
            }

            if (IPAddress.TryParse(trimmed, out IPAddress ip))
            {
                endPoint = new IPEndPoint(ip, port);
                return true;
            }

            try
            {
                IPAddress[] addresses = Dns.GetHostAddresses(trimmed);
                IPAddress ipv6Fallback = null;
                foreach (IPAddress addr in addresses)
                {
                    if (addr.AddressFamily == AddressFamily.InterNetwork)
                    {
                        endPoint = new IPEndPoint(addr, port);
                        return true;
                    }
                    if (ipv6Fallback == null && addr.AddressFamily == AddressFamily.InterNetworkV6)
                    {
                        ipv6Fallback = addr;
                    }
                }
                if (ipv6Fallback != null)
                {
                    endPoint = new IPEndPoint(ipv6Fallback, port);
                    return true;
                }
                error = "No IP address found for host: " + trimmed;
                return false;
            }
            catch (Exception ex)
            {
                error = "DNS lookup failed: " + ex.Message;
                return false;
            }
        }

        public static byte[] BuildStunBindingRequest(out byte[] transactionId)
        {
            transactionId = new byte[12];
            new System.Random().NextBytes(transactionId);

            byte[] req = new byte[20];
            req[0] = 0x00;
            req[1] = 0x01;
            req[2] = 0x00;
            req[3] = 0x00;
            req[4] = 0x21;
            req[5] = 0x12;
            req[6] = 0xA4;
            req[7] = 0x42;
            Buffer.BlockCopy(transactionId, 0, req, 8, 12);
            return req;
        }

        public static bool TryParseStunBindingResponse(byte[] buf, int len, out IPEndPoint mappedEndPoint)
        {
            mappedEndPoint = null;
            if (buf == null || len < 20) return false;
            if (buf[0] != 0x01 || buf[1] != 0x01) return false;
            if (buf[4] != 0x21 || buf[5] != 0x12 || buf[6] != 0xA4 || buf[7] != 0x42) return false;

            int msgLen = (buf[2] << 8) | buf[3];
            int end = Mathf.Min(len, 20 + msgLen);
            int pos = 20;

            while (pos + 4 <= end)
            {
                ushort attrType = (ushort)((buf[pos] << 8) | buf[pos + 1]);
                ushort attrLen = (ushort)((buf[pos + 2] << 8) | buf[pos + 3]);
                pos += 4;
                if (pos + attrLen > end) break;

                if ((attrType == 0x0020 || attrType == 0x0001) && attrLen >= 8)
                {
                    byte family = buf[pos + 1];
                    if (family == 0x01)
                    {
                        int port = (buf[pos + 2] << 8) | buf[pos + 3];
                        byte[] ipBytes = new byte[4];
                        Buffer.BlockCopy(buf, pos + 4, ipBytes, 0, 4);

                        if (attrType == 0x0020)
                        {
                            port ^= 0x2112;
                            ipBytes[0] ^= 0x21;
                            ipBytes[1] ^= 0x12;
                            ipBytes[2] ^= 0xA4;
                            ipBytes[3] ^= 0x42;
                        }

                        mappedEndPoint = new IPEndPoint(new IPAddress(ipBytes), port);
                        return true;
                    }
                }

                int padded = (attrLen + 3) & ~3;
                pos += padded;
            }

            return false;
        }

        public static async Task<IPEndPoint> QueryStunPublicEndpointAsync(int localBindPort = 0, string hostOverride = null, int serverPort = 0)
        {
            if (!string.IsNullOrEmpty(hostOverride))
            {
                return await QuerySingleStunAsync(hostOverride, serverPort, localBindPort);
            }

            foreach (var (host, port) in StunServers)
            {
                IPEndPoint res = await QuerySingleStunAsync(host, port, localBindPort);
                if (res != null) return res;
            }
            return null;
        }

        private static async Task<IPEndPoint> QuerySingleStunAsync(string host, int port, int localBindPort)
        {
            try
            {
                IPAddress[] ips = await Dns.GetHostAddressesAsync(host);
                IPAddress ipv4 = null;
                foreach (IPAddress a in ips)
                {
                    if (a.AddressFamily == AddressFamily.InterNetwork)
                    {
                        ipv4 = a;
                        break;
                    }
                }
                if (ipv4 == null) return null;

                using var udp = new UdpClient(localBindPort);
                udp.Client.ReceiveTimeout = 1600;
                byte[] req = BuildStunBindingRequest(out _);
                var target = new IPEndPoint(ipv4, port);
                await udp.SendAsync(req, req.Length, target);

                Task<UdpReceiveResult> recvTask = udp.ReceiveAsync();
                if (await Task.WhenAny(recvTask, Task.Delay(1600)) == recvTask)
                {
                    UdpReceiveResult res = recvTask.Result;
                    if (TryParseStunBindingResponse(res.Buffer, res.Buffer.Length, out IPEndPoint mapped))
                        return mapped;
                }
            }
            catch { }
            return null;
        }

        /// <summary>
        /// Runs a complete live connection diagnostic report (local adapters, loopback UDP/TCP socket self-test,
        /// STUN NAT type probe, UPnP status, and optional TCP reachability probe against targetHost:port).
        /// </summary>
        public static async Task<string> RunConnectionDiagnosticsAsync(int testPort, string targetHost, int targetPort)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== IRONSIGHT CONNECTION DIAGNOSTICS ===");

            // 1. Network Adapters (LAN + VPN)
            List<LocalInterfaceAddress> ips = GetAllLocalIps();
            sb.AppendLine("[1] ACTIVE NETWORK INTERFACES:");
            bool hasVpn = false;
            foreach (LocalInterfaceAddress item in ips)
            {
                if (item.IsVirtualSwitch) continue;
                if (item.IsVpn) hasVpn = true;
                sb.AppendLine($"  • {item.Label}: {item.Address}");
            }
            if (!hasVpn)
            {
                sb.AppendLine("  • No Mesh VPN active (tip: NetBird/Radmin/Tailscale bypasses Symmetric NAT!).");
            }

            // 2. Localhost Loopback UDP + TCP Socket Self-Test (verifies firewall/OS socket permissions)
            var loopbackRes = await Task.Run(() => RunLocalhostLoopbackCheck());
            sb.AppendLine($"[2] LOCAL OS / FIREWALL SOCKET TEST: {(loopbackRes.ok ? "PASS" : "FAIL")} ({loopbackRes.detail})");

            // 3. Multi-STUN NAT Test (same bound UDP port against Google & Cloudflare STUN)
            int probeLocalPort = 0;
            IPEndPoint st1 = null;
            IPEndPoint st2 = null;
            try
            {
                using var stunSock = new UdpClient(0);
                probeLocalPort = ((IPEndPoint)stunSock.Client.LocalEndPoint).Port;
                byte[] req1 = BuildStunBindingRequest(out _);
                byte[] req2 = BuildStunBindingRequest(out _);

                IPAddress ip1 = ResolveIpv4Sync("stun.l.google.com");
                IPAddress ip2 = ResolveIpv4Sync("stun.cloudflare.com");
                if (ip1 != null) await stunSock.SendAsync(req1, req1.Length, new IPEndPoint(ip1, 19302));
                if (ip2 != null) await stunSock.SendAsync(req2, req2.Length, new IPEndPoint(ip2, 3478));

                DateTime endAt = DateTime.UtcNow.AddMilliseconds(1800);
                while (DateTime.UtcNow < endAt && (st1 == null || st2 == null))
                {
                    int left = Mathf.Max(50, (int)(endAt - DateTime.UtcNow).TotalMilliseconds);
                    var recv = stunSock.ReceiveAsync();
                    if (await Task.WhenAny(recv, Task.Delay(left)) != recv) break;
                    if (TryParseStunBindingResponse(recv.Result.Buffer, recv.Result.Buffer.Length, out IPEndPoint m))
                    {
                        if (recv.Result.RemoteEndPoint.Port == 19302) st1 = m;
                        else st2 = m;
                    }
                }
            }
            catch { }

            if (st1 != null && st2 != null)
            {
                bool symmetric = st1.Port != st2.Port || !st1.Address.Equals(st2.Address);
                sb.AppendLine($"[3] PUBLIC NAT CHECK: {(symmetric ? "SYMMETRIC NAT / CGNAT DETECTED!" : "CONE NAT (Direct P2P Ready)")}");
                sb.AppendLine($"  • Google STUN -> {st1} | Cloudflare STUN -> {st2} (local :{probeLocalPort})");
            }
            else if (st1 != null || st2 != null)
            {
                sb.AppendLine($"[3] PUBLIC NAT CHECK: Online ({(st1 ?? st2)})");
            }
            else
            {
                sb.AppendLine("[3] PUBLIC NAT CHECK: STUN unreachable (offline or strict UDP firewall)");
            }

            // 4. Router UPnP Check
            var upnp = await TryUpnpForwardUdpAsync(testPort, GetLocalLanIp());
            sb.AppendLine($"[4] ROUTER UPnP PORT-FORWARD (:{testPort}): {upnp.status}");

            // 5. Optional Target TCP Probe (supports WebSocket wss:// / https:// Relay URLs as well)
            if (!string.IsNullOrWhiteSpace(targetHost))
            {
                string probeHost = targetHost;
                int probePort = targetPort;
                if (UdpNetworkManager.TryBuildWebSocketRelayUri(targetHost, out Uri wsUri))
                {
                    probeHost = wsUri.Host;
                    probePort = wsUri.Port > 0 ? wsUri.Port : (wsUri.Scheme == "wss" ? 443 : 80);
                }

                if (TryResolveEndPoint(probeHost, probePort, out IPEndPoint targetEp, out string resolveErr))
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    bool tcpReachable = false;
                    string tcpDetail = "";
                    try
                    {
                        using var tcp = new TcpClient(targetEp.AddressFamily);
                        var connTask = tcp.ConnectAsync(targetEp.Address, targetEp.Port);
                        if (await Task.WhenAny(connTask, Task.Delay(2000)) == connTask && tcp.Connected)
                        {
                            tcpReachable = true;
                            tcpDetail = $"Connected cleanly in {sw.ElapsedMilliseconds} ms!";
                        }
                        else
                        {
                            tcpDetail = $"Timed out ({sw.ElapsedMilliseconds} ms) — host port not open or blocked by CGNAT/firewall.";
                        }
                    }
                    catch (Exception ex)
                    {
                        tcpDetail = ex.Message;
                    }
                    sb.AppendLine($"[5] TARGET PROBE ({targetEp} TCP): {(tcpReachable ? "OPEN" : "UNREACHABLE")} — {tcpDetail}");
                }
                else
                {
                    sb.AppendLine($"[5] TARGET PROBE ({targetHost}): Resolve failed — {resolveErr}");
                }
            }

            sb.AppendLine();
            if (hasVpn)
            {
                sb.AppendLine("RECOMMENDATION: Both players can use Mesh VPN (" + GetPrimaryVpnIp() + ":" + testPort + ") with TCP or UDP — works even behind CGNAT!");
            }
            else if (st1 != null && st2 != null && st1.Port != st2.Port)
            {
                sb.AppendLine("RECOMMENDATION: Your ISP uses Symmetric NAT/CGNAT! Direct UDP P2P is blocked by your ISP.");
                sb.AppendLine("Use either: (A) RELAY CODE tab + Relay Server (wss:// or host:7778), (B) DIRECT TCP + Playit/Tunnel, or (C) Radmin/Tailscale VPN.");
            }
            else if (!upnp.ok)
            {
                sb.AppendLine("RECOMMENDATION: Router UPnP unavailable. On same Wi-Fi use LAN IP; online from LTE/other networks use RELAY ROOM CODE (wss:// or host:7778) or Mesh VPN.");
            }
            else
            {
                sb.AppendLine("RECOMMENDATION: UPnP & NAT look open! On same Wi-Fi use LAN IP; online use DIRECT TCP / UDP / Relay Code.");
            }

            return sb.ToString();
        }

        private static (bool ok, string detail) RunLocalhostLoopbackCheck()
        {
            try
            {
                using var udpA = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
                using var udpB = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
                udpB.Client.ReceiveTimeout = 500;
                int portB = ((IPEndPoint)udpB.Client.LocalEndPoint).Port;
                byte[] ping = { 0x49, 0x52, 0x4F, 0x4E };
                udpA.Send(ping, ping.Length, new IPEndPoint(IPAddress.Loopback, portB));
                IPEndPoint dummy = new IPEndPoint(IPAddress.Any, 0);
                byte[] rxUdp = udpB.Receive(ref dummy);

                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                int tcpPort = ((IPEndPoint)listener.LocalEndpoint).Port;
                using var client = new TcpClient();
                client.Connect(IPAddress.Loopback, tcpPort);
                using TcpClient serverClient = listener.AcceptTcpClient();
                listener.Stop();

                client.GetStream().Write(ping, 0, ping.Length);
                byte[] rxTcp = new byte[4];
                int n = serverClient.GetStream().Read(rxTcp, 0, 4);

                bool pass = rxUdp.Length == 4 && n == 4;
                return (pass, $"UDP & TCP localhost OK (ephemeral :{portB}/:{tcpPort})");
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        private static IPAddress ResolveIpv4Sync(string host)
        {
            try
            {
                foreach (IPAddress a in Dns.GetHostAddresses(host))
                {
                    if (a.AddressFamily == AddressFamily.InterNetwork) return a;
                }
            }
            catch { }
            return null;
        }

        public static async Task<(bool ok, string status)> TryUpnpForwardUdpAsync(int port, string localIp)
        {
            try
            {
                var (controlUrl, serviceType) = await DiscoverUpnpServiceAsync();
                if (string.IsNullOrEmpty(controlUrl))
                {
                    return (false, $"UPnP unavailable (forward TCP+UDP {port} on router or use VPN / Relay)");
                }

                bool udpOk = await SendUpnpMapRequestAsync(controlUrl, serviceType, port, localIp, "UDP", "IronSight FPS UDP");
                bool tcpOk = await SendUpnpMapRequestAsync(controlUrl, serviceType, port, localIp, "TCP", "IronSight FPS TCP");

                if (udpOk || tcpOk)
                {
                    string protos = (udpOk && tcpOk) ? "TCP+UDP" : (tcpOk ? "TCP" : "UDP");
                    return (true, $"UPnP Auto-Forwarded {protos} :{port} -> {localIp}!");
                }
                return (false, $"UPnP rejected mapping; forward TCP+UDP {port} manually or use Relay/VPN");
            }
            catch
            {
                return (false, $"UPnP unavailable; use LAN/VPN IP or Relay Server");
            }
        }

        private static async Task<bool> SendUpnpMapRequestAsync(string controlUrl, string serviceType, int port, string localIp, string proto, string desc)
        {
            string soap =
                "<?xml version=\"1.0\"?>" +
                "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">" +
                "<s:Body>" +
                $"<u:AddPortMapping xmlns:u=\"{serviceType}\">" +
                "<NewRemoteHost></NewRemoteHost>" +
                "<NewExternalPort>" + port + "</NewExternalPort>" +
                "<NewProtocol>" + proto + "</NewProtocol>" +
                "<NewInternalPort>" + port + "</NewInternalPort>" +
                "<NewInternalClient>" + localIp + "</NewInternalClient>" +
                "<NewEnabled>1</NewEnabled>" +
                "<NewPortMappingDescription>" + desc + "</NewPortMappingDescription>" +
                "<NewLeaseDuration>0</NewLeaseDuration>" +
                "</u:AddPortMapping>" +
                "</s:Body>" +
                "</s:Envelope>";

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            var content = new StringContent(soap, Encoding.UTF8, "text/xml");
            content.Headers.Add("SOAPACTION", $"\"{serviceType}#AddPortMapping\"");
            HttpResponseMessage resp = await http.PostAsync(controlUrl, content);
            return resp.IsSuccessStatusCode;
        }

        private static async Task<(string controlUrl, string serviceType)> DiscoverUpnpServiceAsync()
        {
            string[] searchTargets =
            {
                "urn:schemas-upnp-org:device:InternetGatewayDevice:1",
                "urn:schemas-upnp-org:device:InternetGatewayDevice:2",
                "urn:schemas-upnp-org:service:WANIPConnection:1",
                "urn:schemas-upnp-org:service:WANIPConnection:2"
            };

            var localIps = new List<IPAddress>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    IPInterfaceProperties props = ni.GetIPProperties();
                    if (props.GatewayAddresses.Count == 0) continue;
                    foreach (UnicastIPAddressInformation addr in props.UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addr.Address))
                            localIps.Add(addr.Address);
                    }
                }
            }
            catch { }

            if (localIps.Count == 0) localIps.Add(IPAddress.Any);

            IPEndPoint ssdpEp = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
            var locations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (IPAddress bindIp in localIps)
            {
                try
                {
                    using var udp = new UdpClient(new IPEndPoint(bindIp, 0));
                    udp.EnableBroadcast = true;

                    foreach (string st in searchTargets)
                    {
                        string q =
                            "M-SEARCH * HTTP/1.1\r\n" +
                            "HOST: 239.255.255.250:1900\r\n" +
                            $"ST: {st}\r\n" +
                            "MAN: \"ssdp:discover\"\r\n" +
                            "MX: 1\r\n\r\n";
                        byte[] req = Encoding.ASCII.GetBytes(q);
                        await udp.SendAsync(req, req.Length, ssdpEp);
                    }

                    DateTime deadline = DateTime.UtcNow.AddMilliseconds(1200);
                    while (DateTime.UtcNow < deadline)
                    {
                        int leftMs = Mathf.Max(50, (int)(deadline - DateTime.UtcNow).TotalMilliseconds);
                        Task<UdpReceiveResult> recvTask = udp.ReceiveAsync();
                        if (await Task.WhenAny(recvTask, Task.Delay(leftMs)) != recvTask)
                            break;

                        string response = Encoding.ASCII.GetString(recvTask.Result.Buffer);
                        Match m = Regex.Match(response, @"LOCATION:\s*(http://[^\r\n]+)", RegexOptions.IgnoreCase);
                        if (m.Success)
                            locations.Add(m.Groups[1].Value.Trim());
                    }
                }
                catch { }
            }

            foreach (string descUrl in locations)
            {
                try
                {
                    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2.5) };
                    string xml = await http.GetStringAsync(descUrl);
                    XDocument doc = XDocument.Parse(xml);
                    foreach (XElement service in doc.Descendants())
                    {
                        if (service.Name.LocalName != "service") continue;
                        string st = service.Element(service.Name.Namespace + "serviceType")?.Value ?? "";
                        if (st.Contains("WANIPConnection") || st.Contains("WANPPPConnection"))
                        {
                            string ctrl = service.Element(service.Name.Namespace + "controlURL")?.Value;
                            if (!string.IsNullOrEmpty(ctrl))
                            {
                                var baseUri = new Uri(descUrl);
                                return (new Uri(baseUri, ctrl).ToString(), st);
                            }
                        }
                    }
                }
                catch { }
            }

            return (null, null);
        }

        public static List<IPEndPoint> GetStunTargetsForSocket()
        {
            var list = new List<IPEndPoint>();
            foreach (var (host, port) in StunServers)
            {
                try
                {
                    foreach (IPAddress a in Dns.GetHostAddresses(host))
                    {
                        if (a.AddressFamily == AddressFamily.InterNetwork)
                        {
                            list.Add(new IPEndPoint(a, port));
                            break;
                        }
                    }
                }
                catch { }
            }
            return list;
        }
    }
}
