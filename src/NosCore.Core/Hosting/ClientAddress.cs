//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Net;
using System.Net.Sockets;

namespace NosCore.Core.Hosting
{
    public static class ClientAddress
    {
        private const int NetworkBytes = 8;

        // What limits count by. One IPv6 customer holds a whole /64 and could otherwise take a new address
        // for every try, and an IPv4 client counts the same on a socket that also takes IPv6.
        public static string Group(string? address)
        {
            if (!IPAddress.TryParse(address, out var ip))
            {
                return string.Empty;
            }

            if (ip.IsIPv4MappedToIPv6)
            {
                return ip.MapToIPv4().ToString();
            }

            if (ip.AddressFamily != AddressFamily.InterNetworkV6)
            {
                return ip.ToString();
            }

            var bytes = ip.GetAddressBytes();
            bytes.AsSpan(NetworkBytes).Clear();
            return $"{new IPAddress(bytes)}/64";
        }

        // This computer or its own network, as opposed to the internet.
        public static bool IsLocal(string? address)
        {
            if (!IPAddress.TryParse(address, out var ip))
            {
                return false;
            }

            if (ip.IsIPv4MappedToIPv6)
            {
                ip = ip.MapToIPv4();
            }

            if (IPAddress.IsLoopback(ip) || ip.IsIPv6LinkLocal || ip.IsIPv6UniqueLocal)
            {
                return true;
            }

            return ip.AddressFamily == AddressFamily.InterNetwork && ip.GetAddressBytes() is
                [10, ..] or [172, >= 16 and <= 31, ..] or [192, 168, ..] or [169, 254, ..];
        }
    }
}
