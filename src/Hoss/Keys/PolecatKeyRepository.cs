using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Polecat;
using Polecat.Linq;

namespace Hoss.Keys;

/// <summary>
/// Data Protection's key ring in the database (#295): each key's XML is one <see cref="ProtectionKey"/> document in the
/// <c>hoss</c> schema, so a restart, a redeploy or a scale from zero keeps the keys, and with them every antiforgery
/// token and circuit Blazor protected. The keys are stored as XML in the clear, as Data Protection writes them: only the
/// database's owner can read the table.
/// <para>
/// <see cref="IXmlRepository"/> is synchronous. Data Protection calls it rarely (when it loads or refreshes its key ring,
/// about once a day, and when it makes a new key), so each call runs Polecat's async API on the thread pool and waits,
/// which keeps a caller with a synchronization context (a Blazor circuit) from deadlocking.
/// </para>
/// </summary>
public sealed class PolecatKeyRepository(IDocumentStore store) : IXmlRepository
{
  public IReadOnlyCollection<XElement> GetAllElements() => Task.Run(ReadAllAsync).GetAwaiter().GetResult();

  public void StoreElement(XElement element, string friendlyName)
  {
    var key = new ProtectionKey(friendlyName, element.ToString(SaveOptions.DisableFormatting));
    Task.Run(() => StoreAsync(key)).GetAwaiter().GetResult();
  }

  private async Task<IReadOnlyCollection<XElement>> ReadAllAsync()
  {
    await using var session = store.QuerySession();
    var keys = await session.Query<ProtectionKey>().ToListAsync(CancellationToken.None);
    return [.. keys.Select(k => XElement.Parse(k.Xml))];
  }

  private async Task StoreAsync(ProtectionKey key)
  {
    await using var session = store.LightweightSession();
    session.Store(key);
    await session.SaveChangesAsync(CancellationToken.None);
  }
}
