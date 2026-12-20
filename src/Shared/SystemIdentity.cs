using System;
using System.Collections.Generic;
using System.Management;
using System.Net.NetworkInformation;
using System.Text;
using System.Windows.Forms;

namespace TsSuite.Shared
{
    public static class SystemIdentity
    {
        public static string NormalizeMac(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return "";
            }
            StringBuilder sb = new StringBuilder(16);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = char.ToUpperInvariant(raw[i]);
                if ((c >= '0' && c <= '9') || (c >= 'A' && c <= 'F'))
                {
                    sb.Append(c);
                }
            }
            string result = sb.ToString();
            if (result.Length == 0)
            {
                return "";
            }
            bool allZeros = true;
            for (int i = 0; i < result.Length; i++)
            {
                if (result[i] != '0')
                {
                    allZeros = false;
                    break;
                }
            }
            return allZeros ? "" : result;
        }

        public static string FormatMacForDisplay(string norm)
        {
            string clean = NormalizeMac(norm);
            if (clean.Length != 12)
            {
                return string.IsNullOrEmpty(norm) ? "" : norm;
            }
            StringBuilder sb = new StringBuilder(17);
            for (int i = 0; i < 12; i += 2)
            {
                if (i > 0)
                {
                    sb.Append(':');
                }
                sb.Append(clean.Substring(i, 2));
            }
            return sb.ToString();
        }

        public static MachineIdentity GetCurrentIdentity()
        {
            MachineIdentity id = new MachineIdentity();
            id.hostname = Environment.MachineName ?? "";

            List<string> preferredMacs = new List<string>();
            List<string> otherMacs = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    {
                        continue;
                    }
                    PhysicalAddress pa = nic.GetPhysicalAddress();
                    if (pa == null)
                    {
                        continue;
                    }
                    byte[] bytes = pa.GetAddressBytes();
                    if (bytes == null || bytes.Length == 0)
                    {
                        continue;
                    }
                    string norm = NormalizeMac(BitConverter.ToString(bytes));
                    if (string.IsNullOrEmpty(norm) || seen.Contains(norm))
                    {
                        continue;
                    }
                    seen.Add(norm);

                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.FastEthernetT)
                    {
                        preferredMacs.Add(norm);
                    }
                    else
                    {
                        otherMacs.Add(norm);
                    }
                }
            }
            catch
            {
                // Ignore NIC enumeration errors
            }

            preferredMacs.Sort(StringComparer.OrdinalIgnoreCase);
            otherMacs.Sort(StringComparer.OrdinalIgnoreCase);
            id.macs.AddRange(preferredMacs);
            id.macs.AddRange(otherMacs);

            id.smbiosUuid = GetSmbiosUuid();
            return id;
        }

        private static string GetSmbiosUuid()
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT UUID FROM Win32_ComputerSystemProduct"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        object raw = obj["UUID"];
                        if (raw != null)
                        {
                            string uuid = raw.ToString().Trim().ToUpperInvariant();
                            if (string.IsNullOrEmpty(uuid) ||
                                uuid == "FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF" ||
                                uuid == "00000000-0000-0000-0000-000000000000")
                            {
                                return "";
                            }
                            return uuid;
                        }
                    }
                }
            }
            catch
            {
                // Graceful fallback when WMI is unavailable
            }
            return "";
        }

        public static ScreenInfo GetPrimaryScreenInfo()
        {
            ScreenInfo info = new ScreenInfo();
            try
            {
                Screen primary = Screen.PrimaryScreen;
                if (primary != null)
                {
                    info.width = primary.Bounds.Width;
                    info.height = primary.Bounds.Height;
                }
            }
            catch
            {
                info.width = 0;
                info.height = 0;
            }
            return info;
        }
    }
}
