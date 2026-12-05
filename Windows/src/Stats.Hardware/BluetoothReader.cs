using System.Runtime.InteropServices;
using System.Text;
using Stats.Core.Models;

namespace Stats.Hardware;

public sealed class BluetoothReader
{
    private static readonly Guid GuidDevClassBluetooth = new("e0cbf06c-cd8b-4647-bb8a-263b43f0f974");
    private static readonly DEVPROPKEY DevPkeyDeviceFriendlyName = new(new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);
    private static readonly DEVPROPKEY DevPkeyDeviceInstanceId = new(new Guid("78c34fc8-104a-4aca-9ea4-524d52996e57"), 256);
    private static readonly DEVPROPKEY DevPkeyBluetoothBattery = new(new Guid("104ea319-6ee2-4701-bd47-8ddbf425bbe5"), 2);
    private static readonly DEVPROPKEY DevPkeyBluetoothAddress = new(new Guid("2bd67d8b-8beb-48d5-87e0-6cda3428040a"), 1);
    private static readonly DEVPROPKEY DevPkeyDeviceIsPresent = new(new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2"), 5);

    private const uint DIGCF_PRESENT = 0x00000002;
    private const uint DIGCF_ALLCLASSES = 0x00000004;

    public BluetoothSnapshot Read()
    {
        var byName = new Dictionary<string, BluetoothDeviceInfo>(StringComparer.OrdinalIgnoreCase);

        try
        {
            // Query present PnP devices to capture Bluetooth battery properties (both Classic & BLE/HFP)
            var hDevInfo = SetupDiGetClassDevs(IntPtr.Zero, "BTHENUM", IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
            ScanDeviceSet(hDevInfo, byName);

            var hBleInfo = SetupDiGetClassDevs(IntPtr.Zero, "BTHLE", IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
            ScanDeviceSet(hBleInfo, byName);

            var hBleDev = SetupDiGetClassDevs(IntPtr.Zero, "BTHLEDEVICE", IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
            ScanDeviceSet(hBleDev, byName);
        }
        catch { }

        var list = byName.Values
            .OrderByDescending(d => d.BatteryPercent.HasValue)
            .ThenBy(d => d.Name)
            .ToList();

        return new BluetoothSnapshot
        {
            Timestamp = DateTime.Now,
            Devices = list
        };
    }

    private static void ScanDeviceSet(IntPtr hDevInfo, Dictionary<string, BluetoothDeviceInfo> map)
    {
        if (hDevInfo == IntPtr.Zero || hDevInfo == new IntPtr(-1)) return;
        try
        {
            var devData = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>() };
            for (uint i = 0; SetupDiEnumDeviceInfo(hDevInfo, i, ref devData); i++)
            {
                var name = GetStringProperty(hDevInfo, ref devData, DevPkeyDeviceFriendlyName);
                if (string.IsNullOrWhiteSpace(name)) continue;

                // Filter out generic OS enumerator/protocol nodes
                if (IsSystemBluetoothServiceName(name)) continue;

                var battery = GetByteProperty(hDevInfo, ref devData, DevPkeyBluetoothBattery);
                var addr = GetStringProperty(hDevInfo, ref devData, DevPkeyBluetoothAddress) ?? "";
                var instId = GetStringProperty(hDevInfo, ref devData, DevPkeyDeviceInstanceId) ?? name;

                if (map.TryGetValue(name, out var existing))
                {
                    if (!existing.BatteryPercent.HasValue && battery.HasValue)
                    {
                        map[name] = existing with { BatteryPercent = battery, Address = string.IsNullOrEmpty(existing.Address) ? addr : existing.Address };
                    }
                }
                else
                {
                    map[name] = new BluetoothDeviceInfo
                    {
                        Id = instId,
                        Name = name,
                        Address = addr,
                        IsConnected = true,
                        BatteryPercent = battery
                    };
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(hDevInfo);
        }
    }

    private static bool IsSystemBluetoothServiceName(string name)
    {
        string[] ignore =
        [
            "Enumerator", "枚举器", "Protocol", "协议", "Attribute", "属性",
            "Device Information", "设备信息", "Generic Access", "通用访问",
            "Generic Attribute", "通用属性", "Avrcp", "Hands-Free", "RFCOMM",
            "Bluetooth LE", "蓝牙 LE", "Adapter", "适配器"
        ];
        return ignore.Any(tok => name.Contains(tok, StringComparison.OrdinalIgnoreCase));
    }

    private static string? GetStringProperty(IntPtr hDevInfo, ref SP_DEVINFO_DATA devData, DEVPROPKEY key)
    {
        var buf = new byte[512];
        if (SetupDiGetDeviceProperty(hDevInfo, ref devData, ref key, out _, buf, (uint)buf.Length, out var reqSize, 0) && reqSize > 2)
        {
            return Encoding.Unicode.GetString(buf, 0, (int)Math.Min(reqSize, buf.Length)).TrimEnd('\0').Trim();
        }
        return null;
    }

    private static int? GetByteProperty(IntPtr hDevInfo, ref SP_DEVINFO_DATA devData, DEVPROPKEY key)
    {
        var buf = new byte[16];
        if (SetupDiGetDeviceProperty(hDevInfo, ref devData, ref key, out _, buf, (uint)buf.Length, out var reqSize, 0) && reqSize >= 1)
        {
            int val = buf[0];
            if (val is >= 0 and <= 100) return val;
        }
        return null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DEVPROPKEY(Guid fmtid, uint pid)
    {
        public Guid fmtid = fmtid;
        public uint pid = pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVINFO_DATA
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(IntPtr classGuid, string? enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint memberIndex, ref SP_DEVINFO_DATA deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceProperty(
        IntPtr deviceInfoSet,
        ref SP_DEVINFO_DATA deviceInfoData,
        ref DEVPROPKEY propertyKey,
        out uint propertyType,
        byte[] propertyBuffer,
        uint propertyBufferSize,
        out uint requiredSize,
        uint flags);
}
