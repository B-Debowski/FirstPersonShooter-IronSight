using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using UnityEngine;

namespace IronSight.Networking
{
    public sealed class NatDiscoveryResult
    {
        public string LocalIp = "127.0.0.1";
        public string PublicEndpoint = "Checking...";
        public string UpnpStatus = "Checking router UPnP...";
        public bool UpnpSucceeded;
    }

    /// <summary>
    /// Assists with online UDP play:
    /// 1. Finds the active LAN IPv4 address.
    /// 2. Queries public STUN servers (RFC 5389) to discover the player's public IP:Port.
    /// 3. Attempts automatic UPnP IGD UDP port forwarding on the local router.
    /// 4. Resolves hostnames/IPs for joining.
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
            try
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
                socket.Connect("8.8.8.8", 65530);
                if (socket.LocalEndPoint is IPEndPoint ep)
                    return ep.Address.ToString();
            }
            catch
            {
                // Fallback to interface enumeration below
            }

            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation addr in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !IPAddress.IsLoopback(addr.Address))
                        {
                            return addr.Address.ToString();
                        }
                    }
                }
            }
            catch
            {
                // Ignore
            }

            return "127.0.0.1";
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
            if (trimmed.StartsWith("udp://", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(6);
            int slashIdx = trimmed.IndexOf('/');
            if (slashIdx > 0) trimmed = trimmed.Substring(0, slashIdx);

            // Support "ip:port" pasted directly into the IP box
            int colonIdx = trimmed.LastIndexOf(':');
            if (colonIdx > 0 && int.TryParse(trimmed.Substring(colonIdx + 1).Trim(), out int parsedPort))
            {
                trimmed = trimmed.Substring(0, colonIdx).Trim();
                port = parsedPort;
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
                foreach (IPAddress addr in addresses)
                {
                    if (addr.AddressFamily == AddressFamily.InterNetwork)
                    {
                        endPoint = new IPEndPoint(addr, port);
                        return true;
                    }
                }
                error = "No IPv4 address found for host: " + trimmed;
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
            // Message Type: 0x0001 (Binding Request)
            req[0] = 0x00;
            req[1] = 0x01;
            // Message Length: 0x0000
            req[2] = 0x00;
            req[3] = 0x00;
            // Magic Cookie: 0x2112A442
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
            // Binding Success Response = 0x0101, Magic Cookie = 0x2112A442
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

                // 0x0020 = XOR-MAPPED-ADDRESS, 0x0001 = MAPPED-ADDRESS
                if ((attrType == 0x0020 || attrType == 0x0001) && attrLen >= 8)
                {
                    byte family = buf[pos + 1];
                    if (family == 0x01) // IPv4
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

        public static async Task<IPEndPoint> QueryStunPublicEndpointAsync(int localBindPort = 0)
        {
            foreach (var (host, port) in StunServers)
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
                    if (ipv4 == null) continue;

                    using var udp = new UdpClient(localBindPort);
                    udp.Client.ReceiveTimeout = 1800;
                    byte[] req = BuildStunBindingRequest(out _);
                    var target = new IPEndPoint(ipv4, port);
                    await udp.SendAsync(req, req.Length, target);

                    Task<UdpReceiveResult> recvTask = udp.ReceiveAsync();
                    if (await Task.WhenAny(recvTask, Task.Delay(1800)) == recvTask)
                    {
                        UdpReceiveResult res = recvTask.Result;
                        if (TryParseStunBindingResponse(res.Buffer, res.Buffer.Length, out IPEndPoint mapped))
                            return mapped;
                    }
                }
                catch
                {
                    // Try next STUN server
                }
            }
            return null;
        }

        public static async Task<(bool ok, string status)> TryUpnpForwardUdpAsync(int port, string localIp)
        {
            try
            {
                var (controlUrl, serviceType) = await DiscoverUpnpServiceAsync();
                if (string.IsNullOrEmpty(controlUrl))
                {
                    return (false, $"UPnP unavailable (forward UDP {port} on router or use Hole Punch / Radmin VPN)");
                }

                string soap =
                    "<?xml version=\"1.0\"?>" +
                    "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">" +
                    "<s:Body>" +
                    $"<u:AddPortMapping xmlns:u=\"{serviceType}\">" +
                    "<NewRemoteHost></NewRemoteHost>" +
                    "<NewExternalPort>" + port + "</NewExternalPort>" +
                    "<NewProtocol>UDP</NewProtocol>" +
                    "<NewInternalPort>" + port + "</NewInternalPort>" +
                    "<NewInternalClient>" + localIp + "</NewInternalClient>" +
                    "<NewEnabled>1</NewEnabled>" +
                    "<NewPortMappingDescription>IronSight FPS UDP</NewPortMappingDescription>" +
                    "<NewLeaseDuration>0</NewLeaseDuration>" +
                    "</u:AddPortMapping>" +
                    "</s:Body>" +
                    "</s:Envelope>";

                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
                var content = new StringContent(soap, Encoding.UTF8, "text/xml");
                content.Headers.Add("SOAPACTION", $"\"{serviceType}#AddPortMapping\"");
                HttpResponseMessage resp = await http.PostAsync(controlUrl, content);
                if (resp.IsSuccessStatusCode)
                {
                    return (true, $"UPnP Auto-Forwarded UDP {port} -> {localIp}!");
                }
                return (false, $"UPnP rejected ({(int)resp.StatusCode}); forward UDP {port} manually");
            }
            catch
            {
                return (false, $"UPnP unavailable; forward UDP {port} or use Hole Punch / Radmin VPN");
            }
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
                    if (props.GatewayAddresses.Count == 0) continue; // Only adapters with real router gateway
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

                    DateTime deadline = DateTime.UtcNow.AddMilliseconds(1400);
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
                catch
                {
                    // Ignore unreachable DNS
                }
            }
            return list;
        }
    }
}
