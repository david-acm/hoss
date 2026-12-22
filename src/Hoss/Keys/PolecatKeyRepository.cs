using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Polecat;

namespace Hoss.Keys;

/// <summary>Data Protection's key ring in the database. Not yet written: see <see cref="KeyStorage"/>.</summary>
public sealed class PolecatKeyRepository(IDocumentStore store) : IXmlRepository
{
  public IReadOnlyCollection<XElement> GetAllElements() => throw new NotImplementedException(store.ToString());

  public void StoreElement(XElement element, string friendlyName) => throw new NotImplementedException();
}
