// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using LuxDroid.Core;
using System.Net;
using System.Net.Sockets;

namespace LuxDroid.Tests;

/// <summary>
/// Whether an address of LuxDSP is on the local network
/// </summary>
public class LocalAddressTests
{
    #region Public methods

    /// <summary>
    /// Loopback, private, link-local and unique local addresses are local, IPv4 mapped to IPv6 too, and so are names
    /// of the local network, all without resolving
    /// </summary>
    /// <param name="address">The address</param>
    [Theory]
    [InlineData("http://127.0.0.1:8790/")]
    [InlineData("http://10.1.2.3:8790/")]
    [InlineData("http://172.16.0.1:8790/")]
    [InlineData("http://172.31.255.254:8790/")]
    [InlineData("http://192.168.1.10:8790/")]
    [InlineData("http://169.254.10.1:8790/")]
    [InlineData("http://[::1]:8790/")]
    [InlineData("http://[fe80::1]:8790/")]
    [InlineData("http://[fd12:3456::10]:8790/")]
    [InlineData("http://[::ffff:192.168.1.10]:8790/")]
    [InlineData("http://luxdsp:8790/")]
    [InlineData("http://luxdsp.local:8790/")]
    [InlineData("http://luxdsp.home.arpa:8790/")]
    public void LocalAddressesAreLocalWithoutResolving(string address)
    {
        Assert.True(LocalAddress.Is(new Uri(address), _ => throw new InvalidOperationException("resolved")));
    }

    /// <summary>
    /// Public addresses and the shared address space of carriers are not local, without resolving
    /// </summary>
    /// <param name="address">The address</param>
    [Theory]
    [InlineData("https://203.0.113.10/")]
    [InlineData("https://172.32.0.1/")]
    [InlineData("https://100.64.0.1/")]
    [InlineData("https://8.8.8.8/")]
    [InlineData("https://[2001:db8::1]/")]
    [InlineData("https://[::ffff:203.0.113.10]/")]
    public void PublicAddressesAreNotLocalWithoutResolving(string address)
    {
        Assert.False(LocalAddress.Is(new Uri(address), _ => throw new InvalidOperationException("resolved")));
    }

    /// <summary>
    /// A public name is local when one of the addresses it resolves to is, as a proxy that the network of home
    /// resolves to the server at home
    /// </summary>
    [Fact]
    public void ANameIsLocalWhenAnAddressItResolvesToIs()
    {
        Uri proxy = new Uri("https://luxdsp.example.org/");

        Assert.True(LocalAddress.Is(proxy, _ => [IPAddress.Parse("2001:db8::1"), IPAddress.Parse("192.168.1.10")]));
        Assert.True(LocalAddress.Is(proxy, _ => [IPAddress.Parse("fd00::10")]));
        Assert.False(LocalAddress.Is(proxy, _ => [IPAddress.Parse("203.0.113.10"), IPAddress.Parse("2001:db8::1")]));
    }

    /// <summary>
    /// The name resolved is the host of the address
    /// </summary>
    [Fact]
    public void TheHostIsResolved()
    {
        string? resolved = null;

        LocalAddress.Is(new Uri("https://LuxDSP.Example.org:8443/"), host =>
        {
            resolved = host;
            return [];
        });
        Assert.Equal("luxdsp.example.org", resolved);
    }

    /// <summary>
    /// A name that does not resolve is not local: no permission would reach it
    /// </summary>
    [Fact]
    public void ANameThatDoesNotResolveIsNotLocal()
    {
        Assert.False(LocalAddress.Is(new Uri("https://luxdsp.example.org/"), _ => throw new SocketException((int)SocketError.HostNotFound)));
    }

    #endregion
}
