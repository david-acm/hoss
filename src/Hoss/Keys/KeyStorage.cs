using Microsoft.Extensions.DependencyInjection;

namespace Hoss.Keys;

/// <summary>Data Protection with its keys in the database (#295). Not yet wired.</summary>
public static class KeyStorage
{
  public const string ApplicationName = "Hoss";

  public static IServiceCollection AddHossDataProtection(this IServiceCollection services) => services;
}
