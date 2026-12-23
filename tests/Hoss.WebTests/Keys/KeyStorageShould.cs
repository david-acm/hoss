using System.Xml.Linq;
using Hoss.Keys;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polecat;

namespace Hoss.WebTests.Keys;

/// <summary>
/// ASP.NET Core Data Protection's keys live in the database (#295), not in the container: what one start of the server
/// protects (the antiforgery token, Blazor's circuit state), the next start, or another replica, can still read.
/// </summary>
public sealed class KeyStorageShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private IDocumentStore Store => Host.Services.GetRequiredService<IDocumentStore>();

  /// <summary>A server start of its own over the same database: a new container with only the store and Data Protection.</summary>
  private ServiceProvider AStart() =>
    new ServiceCollection().AddLogging().AddSingleton(Store).AddHossDataProtection().BuildServiceProvider();

  [Fact]
  public void Keep_the_hosts_keys_in_the_database()
  {
    var options = Host.Services.GetRequiredService<IOptions<KeyManagementOptions>>().Value;

    options.XmlRepository.Should().BeOfType<PolecatKeyRepository>();
  }

  [Fact]
  public async Task Read_on_the_next_start_what_this_start_protected()
  {
    string sealedText;
    await using (var first = AStart())
      sealedText = first.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Protect("hello");

    await using var next = AStart();
    next.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Unprotect(sealedText).Should().Be("hello");
  }

  [Fact]
  public async Task Give_back_every_stored_key()
  {
    var (a, b) = (Guid.NewGuid().ToString(), Guid.NewGuid().ToString());
    var repository = new PolecatKeyRepository(Store);
    repository.StoreElement(new XElement("key", new XAttribute("id", a)), $"key-{a}");
    repository.StoreElement(new XElement("key", new XAttribute("id", b)), $"key-{b}");

    var again = new PolecatKeyRepository(Store).GetAllElements();

    again.Select(k => k.Attribute("id")!.Value).Should().Contain([a, b]);
    await using var session = Store.QuerySession();
    (await session.LoadAsync<ProtectionKey>($"key-{a}"))!.Xml.Should().Be($"<key id=\"{a}\" />");
  }
}
