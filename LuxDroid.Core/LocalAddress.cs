// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Net;
using System.Net.Sockets;

namespace LuxDroid.Core;

/// <summary>
/// Whether an address of LuxDSP is on the local network, the one Android 17 opens with its permission: loopback, the
/// private ranges of IPv4, link-local and unique local addresses of IPv6. A name with a single label, or ending in
/// <c>.local</c> or <c>.home.arpa</c>, is local as it is; any other name is local when one of the addresses it
/// resolves to is, as the name of a proxy that the network of home resolves to the server at home
/// </summary>
public static class LocalAddress
{
    #region Public methods

    /// <summary>
    /// Whether <paramref name="address"/> points to the local network now, resolving its name when needed
    /// </summary>
    /// <param name="address">The address of LuxDSP</param>
    /// <param name="resolve">Resolves a name to its addresses; it throws <see cref="SocketException"/> when the name
    /// does not resolve</param>
    /// <returns>True when its host is on the local network; false also for a name that does not resolve, which no
    /// permission would reach</returns>
    public static bool Is(Uri address, Func<string, IPAddress[]> resolve)
    {
        string host = address.IdnHost.TrimEnd('.');

        if (IPAddress.TryParse(host, out IPAddress? ip))
            return IsLocal(ip);
        if (!host.Contains('.')
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".home.arpa", StringComparison.OrdinalIgnoreCase))
            return true;
        try
        {
            return resolve(host).Any(IsLocal);
        }
        catch (SocketException)
        {
            return false;
        }
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Whether <paramref name="ip"/> is on the local network
    /// </summary>
    /// <param name="ip">The address</param>
    /// <returns>True for loopback, the private ranges of IPv4, link-local and unique local addresses</returns>
    private static bool IsLocal(IPAddress ip)
    {
        byte[] bytes;

        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip))
            return true;
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
            return ip.IsIPv6LinkLocal || ip.IsIPv6UniqueLocal;

        bytes = ip.GetAddressBytes();
        // 10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16, 169.254.0.0/16
        return bytes[0] == 10
            || (bytes[0] == 172 && (bytes[1] & 0xF0) == 16)
            || (bytes[0] == 192 && bytes[1] == 168)
            || (bytes[0] == 169 && bytes[1] == 254);
    }

    #endregion
}
