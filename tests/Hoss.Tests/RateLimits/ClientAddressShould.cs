using System.Net;
using Hoss.RateLimits;
using Microsoft.AspNetCore.Http;

namespace Hoss.Tests.RateLimits;

/// <summary>The caller's address: the ingress's own (last) <c>X-Forwarded-For</c> entry, else the connection's.</summary>
public class ClientAddressShould
{
  [Fact]
  public void Take_the_address_the_ingress_appended() =>
    ClientAddress.Of(Request(["203.0.113.7"])).Should().Be("203.0.113.7");

  [Fact]
  public void Ignore_the_entries_a_caller_sent_ahead_of_the_ingress() =>
    ClientAddress.Of(Request(["10.0.0.1, 192.0.2.9,203.0.113.7"])).Should().Be("203.0.113.7");

  [Fact]
  public void Take_the_last_header_when_it_comes_more_than_once() =>
    ClientAddress.Of(Request(["192.0.2.9", "203.0.113.7"])).Should().Be("203.0.113.7");

  [Fact]
  public void Read_an_ipv6_address() =>
    ClientAddress.Of(Request(["2001:db8::1"])).Should().Be("2001:db8::1");

  [Fact]
  public void Fall_back_to_the_connections_address_without_the_header() =>
    ClientAddress.Of(Request(remote: IPAddress.Parse("198.51.100.20"))).Should().Be("198.51.100.20");

  [Fact]
  public void Fall_back_to_the_connections_address_for_an_empty_header() =>
    ClientAddress.Of(Request([" , "], IPAddress.Parse("198.51.100.20"))).Should().Be("198.51.100.20");

  [Fact]
  public void Say_unknown_with_no_address_at_all() =>
    ClientAddress.Of(Request()).Should().Be(ClientAddress.Unknown);

  private static HttpContext Request(string[]? forwardedFor = null, IPAddress? remote = null)
  {
    var context = new DefaultHttpContext();
    context.Connection.RemoteIpAddress = remote;
    if (forwardedFor is not null)
      context.Request.Headers["X-Forwarded-For"] = forwardedFor;
    return context;
  }
}
