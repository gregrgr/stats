using System.Diagnostics;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using Stats.Core.Helpers;
using Stats.Core.Models;

namespace Stats.Hardware;

public sealed class NetworkReader : IDisposable
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };

    private long _prevSent;
    private long _prevReceived;
    private string _prevAdapterId = "";
    private DateTime _prevSample = DateTime.MinValue;

    private long _totalSent;
    private long _totalReceived;

    private string? _publicIpv4;
    private string? _publicIpv6;
    private string? _publicCountry;
    private DateTime _lastPublicIpFetch = DateTime.MinValue;
    private int _publicIpInFlight;

    private bool _internetConnected = true;
    private double? _latencyMs;
    private double? _jitterMs;
    private readonly Queue<double> _recentLatencies = new();
    private DateTime _lastPingTime = DateTime.MinValue;
    private int _pingInFlight;

    private string? _cachedWifiSsid;
    private string? _cachedWifiSignal;
    private string? _cachedWifiProtocol;
    private DateTime _lastWifiFetch = DateTime.MinValue;

    public event Action<bool>? ConnectivityProbed;

    public void ResetTotals()
    {
        Interlocked.Exchange(ref _totalSent, 0);
        Interlocked.Exchange(ref _totalReceived, 0);
    }

    public void ForceRefreshPublicIp()
    {
        _lastPublicIpFetch = DateTime.MinValue;
        TriggerPublicIpFetchAsync();
    }

    public NetworkSnapshot Read(
        string selectedAdapterId = "auto",
        bool fetchPublicIp = true,
        int publicIpRefreshHours = 12,
        string connectivityHost = "1.1.1.1",
        int connectivityIntervalSec = 2,
        bool vpnMode = false,
        int topProcessCount = 8,
        bool includeProcesses = false)
    {
        var adapters = new List<NetworkAdapterDetails>();
        NetworkInterface? chosenNic = null;
        var allNics = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                        n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
            .ToList();

        foreach (var nic in allNics)
        {
            var isWifi = nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
            var isUp = nic.OperationalStatus == OperationalStatus.Up;
            var props = nic.GetIPProperties();
            var ipv4 = props.UnicastAddresses
                .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "";
            var ipv6 = props.UnicastAddresses
                .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetworkV6 && !a.Address.IsIPv6LinkLocal)?.Address.ToString() ?? "";
            var dns = props.DnsAddresses
                .Where(d => d.AddressFamily == AddressFamily.InterNetwork)
                .Select(d => d.ToString())
                .Take(3)
                .ToList();
            var mac = FormatMac(nic.GetPhysicalAddress().GetAddressBytes());

            adapters.Add(new NetworkAdapterDetails
            {
                Id = nic.Id,
                Name = nic.Name,
                Description = nic.Description,
                TypeName = isWifi ? "Wi-Fi" : "Ethernet",
                IsWifi = isWifi,
                IsUp = isUp,
                LinkSpeedBitsPerSec = nic.Speed,
                MacAddress = mac,
                LocalIpv4 = ipv4,
                LocalIpv6 = ipv6,
                DnsServers = dns
            });
        }

        if (!string.IsNullOrWhiteSpace(selectedAdapterId) && !selectedAdapterId.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            chosenNic = allNics.FirstOrDefault(n => n.Id == selectedAdapterId || n.Name == selectedAdapterId);
        }

        chosenNic ??= allNics
            .Where(n => n.OperationalStatus == OperationalStatus.Up)
            .OrderByDescending(n => n.GetIPProperties().GatewayAddresses.Count > 0)
            .ThenByDescending(n => n.Speed)
            .FirstOrDefault();

        long upBps = 0, downBps = 0;
        var now = DateTime.UtcNow;

        if (chosenNic is not null)
        {
            try
            {
                var stats = chosenNic.GetIPv4Statistics();
                var curSent = stats.BytesSent;
                var curRecv = stats.BytesReceived;

                if (_prevSample != DateTime.MinValue && _prevAdapterId == chosenNic.Id)
                {
                    var dt = (now - _prevSample).TotalSeconds;
                    if (dt > 0.15)
                    {
                        var dSent = curSent >= _prevSent ? curSent - _prevSent : 0;
                        var dRecv = curRecv >= _prevReceived ? curRecv - _prevReceived : 0;
                        if (vpnMode) { dSent /= 2; dRecv /= 2; }
                        upBps = (long)(dSent / dt);
                        downBps = (long)(dRecv / dt);
                        Interlocked.Add(ref _totalSent, dSent);
                        Interlocked.Add(ref _totalReceived, dRecv);
                    }
                }

                _prevSent = curSent;
                _prevReceived = curRecv;
                _prevAdapterId = chosenNic.Id;
                _prevSample = now;
            }
            catch { }
        }

        var activeDetails = chosenNic is not null
            ? adapters.FirstOrDefault(a => a.Id == chosenNic.Id)
            : null;

        if (activeDetails is { IsWifi: true, IsUp: true })
        {
            RefreshWifiInfoIfNeeded();
            activeDetails = activeDetails with
            {
                WifiSsid = _cachedWifiSsid,
                WifiSignal = _cachedWifiSignal,
                WifiProtocol = _cachedWifiProtocol
            };
        }

        // Background Public IP check
        if (fetchPublicIp && activeDetails is { IsUp: true })
        {
            var refreshSpan = publicIpRefreshHours <= 0
                ? TimeSpan.FromDays(365)
                : TimeSpan.FromHours(publicIpRefreshHours);
            if (_lastPublicIpFetch == DateTime.MinValue || now - _lastPublicIpFetch > refreshSpan)
            {
                TriggerPublicIpFetchAsync();
            }
        }

        // Background Connectivity ping
        if (!string.IsNullOrWhiteSpace(connectivityHost) &&
            (now - _lastPingTime).TotalSeconds >= Math.Max(1, connectivityIntervalSec))
        {
            TriggerPingAsync(connectivityHost);
        }

        var topProcs = includeProcesses && topProcessCount > 0
            ? ReadActiveNetworkProcesses(topProcessCount)
            : [];

        return new NetworkSnapshot
        {
            Timestamp = DateTime.Now,
            Adapters = adapters,
            ActiveAdapter = activeDetails,
            UploadBytesPerSec = upBps,
            DownloadBytesPerSec = downBps,
            TotalUploadBytes = Interlocked.Read(ref _totalSent),
            TotalDownloadBytes = Interlocked.Read(ref _totalReceived),
            PublicIpv4 = _publicIpv4,
            PublicIpv6 = _publicIpv6,
            PublicCountryCode = _publicCountry,
            IsInternetConnected = _internetConnected && (activeDetails?.IsUp ?? false),
            LatencyMs = _latencyMs,
            JitterMs = _jitterMs,
            TopProcesses = topProcs
        };
    }

    private void TriggerPublicIpFetchAsync()
    {
        if (Interlocked.CompareExchange(ref _publicIpInFlight, 1, 0) != 0) return;
        _ = Task.Run(async () =>
        {
            try
            {
                _lastPublicIpFetch = DateTime.UtcNow;
                using var resp = await Http.GetAsync("https://ip.mac-stats.com/");
                if (resp.IsSuccessStatusCode)
                {
                    var text = (await resp.Content.ReadAsStringAsync()).Trim();
                    if (text.StartsWith('{'))
                    {
                        using var doc = JsonDocument.Parse(text);
                        if (doc.RootElement.TryGetProperty("ipv4", out var v4)) _publicIpv4 = v4.GetString();
                        else if (doc.RootElement.TryGetProperty("ip", out var ip)) _publicIpv4 = ip.GetString();
                        if (doc.RootElement.TryGetProperty("ipv6", out var v6)) _publicIpv6 = v6.GetString();
                        if (doc.RootElement.TryGetProperty("country", out var cc)) _publicCountry = cc.GetString();
                    }
                    else if (!string.IsNullOrWhiteSpace(text))
                    {
                        _publicIpv4 = text;
                    }
                }
            }
            catch
            {
                try
                {
                    var fallback = (await Http.GetStringAsync("https://api.ipify.org")).Trim();
                    if (!string.IsNullOrWhiteSpace(fallback))
                        _publicIpv4 = fallback;
                }
                catch { }
            }
            finally
            {
                Interlocked.Exchange(ref _publicIpInFlight, 0);
            }
        });
    }

    private void TriggerPingAsync(string host)
    {
        if (Interlocked.CompareExchange(ref _pingInFlight, 1, 0) != 0) return;
        _lastPingTime = DateTime.UtcNow;
        _ = Task.Run(async () =>
        {
            try
            {
                using var ping = new Ping();
                var reply = await ping.SendPingAsync(host, 1500);
                if (reply.Status == IPStatus.Success)
                {
                    _internetConnected = true;
                    var rtt = (double)reply.RoundtripTime;
                    _latencyMs = rtt;
                    lock (_recentLatencies)
                    {
                        _recentLatencies.Enqueue(rtt);
                        while (_recentLatencies.Count > 10) _recentLatencies.Dequeue();
                        if (_recentLatencies.Count >= 2)
                        {
                            var arr = _recentLatencies.ToArray();
                            double diffSum = 0;
                            for (var i = 1; i < arr.Length; i++)
                                diffSum += Math.Abs(arr[i] - arr[i - 1]);
                            _jitterMs = Math.Round(diffSum / (arr.Length - 1), 1);
                        }
                    }
                    ConnectivityProbed?.Invoke(true);
                }
                else
                {
                    _internetConnected = false;
                    _latencyMs = null;
                    ConnectivityProbed?.Invoke(false);
                }
            }
            catch
            {
                _internetConnected = false;
                _latencyMs = null;
                ConnectivityProbed?.Invoke(false);
            }
            finally
            {
                Interlocked.Exchange(ref _pingInFlight, 0);
            }
        });
    }

    private void RefreshWifiInfoIfNeeded()
    {
        if (DateTime.UtcNow - _lastWifiFetch < TimeSpan.FromSeconds(15)) return;
        _lastWifiFetch = DateTime.UtcNow;
        try
        {
            var psi = new ProcessStartInfo("netsh", "wlan show interfaces")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            if (p is null) return;
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(1000);
            foreach (var rawLine in output.Split('\n'))
            {
                var line = rawLine.Trim();
                var idx = line.IndexOf(':');
                if (idx <= 0) continue;
                var key = line[..idx].Trim();
                var val = line[(idx + 1)..].Trim();
                if (key.Equals("SSID", StringComparison.OrdinalIgnoreCase)) _cachedWifiSsid = val;
                else if (key.Contains("Signal", StringComparison.OrdinalIgnoreCase) || key.Contains("信号")) _cachedWifiSignal = val;
                else if (key.Contains("Radio type", StringComparison.OrdinalIgnoreCase) || key.Contains("无线电类型")) _cachedWifiProtocol = val;
            }
        }
        catch { }
    }

    private static IReadOnlyList<TopProcess> ReadActiveNetworkProcesses(int count)
    {
        var connCounts = new Dictionary<int, int>();
        try
        {
            int buffSize = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref buffSize, false, 2 /* AF_INET */, 5 /* TCP_TABLE_OWNER_PID_ALL */, 0);
            if (buffSize > 0)
            {
                var ptr = Marshal.AllocHGlobal(buffSize);
                try
                {
                    if (GetExtendedTcpTable(ptr, ref buffSize, false, 2, 5, 0) == 0)
                    {
                        var numEntries = Marshal.ReadInt32(ptr);
                        var rowSize = Marshal.SizeOf<MIB_TCPROW_OWNER_PID>();
                        var rowPtr = IntPtr.Add(ptr, 4);
                        for (var i = 0; i < numEntries; i++)
                        {
                            var row = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(rowPtr);
                            if (row.dwOwningPid > 4 && row.dwState == 5 /* ESTABLISHED */)
                            {
                                connCounts[row.dwOwningPid] = connCounts.GetValueOrDefault(row.dwOwningPid) + 1;
                            }
                            rowPtr = IntPtr.Add(rowPtr, rowSize);
                        }
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
        }
        catch { }

        var list = new List<TopProcess>();
        foreach (var kv in connCounts.OrderByDescending(k => k.Value).Take(count))
        {
            var name = $"PID {kv.Key}";
            try
            {
                using var p = Process.GetProcessById(kv.Key);
                name = p.ProcessName;
            }
            catch { }
            list.Add(new TopProcess(kv.Key, name, kv.Value, $"{kv.Value} conn"));
        }
        return list;
    }

    private static string FormatMac(byte[] bytes) =>
        bytes.Length == 0 ? "" : string.Join(":", bytes.Select(b => b.ToString("X2")));

    public void Dispose() { }

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_TCPROW_OWNER_PID
    {
        public uint dwState;
        public uint dwLocalAddr;
        public uint dwLocalPort;
        public uint dwRemoteAddr;
        public uint dwRemotePort;
        public int dwOwningPid;
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(
        IntPtr pTcpTable,
        ref int dwOutBufLen,
        bool sort,
        int ipVersion,
        int tblClass,
        uint reserved);
}
