using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Polecat;

namespace Hoss.Keys;

/// <summary>
/// ASP.NET Core Data Protection with its keys in the database (#295; owner decision on the call of Dec 22: the SQL
/// database, which only the owner can read). Before this the keys lived in the container's memory, so every image roll,
/// restart or scale from zero made new ones and broke the antiforgery cookie and any circuit protected with the old.
/// The table (<see cref="ProtectionKey"/>, a Polecat document) is created at startup with the rest of the schema
/// (<c>ApplyAllDatabaseChangesOnStartup</c>). The application name is fixed, so the keys stay the same whatever folder
/// the app runs from.
/// </summary>
public static class KeyStorage
{
  public const string ApplicationName = "Hoss";

  public static IServiceCollection AddHossDataProtection(this IServiceCollection services)
  {
    services.AddDataProtection().SetApplicationName(ApplicationName);
    services.AddOptions<KeyManagementOptions>()
      .Configure<IDocumentStore>((options, store) => options.XmlRepository = new PolecatKeyRepository(store));
    return services;
  }
}
