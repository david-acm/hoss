using Hoss.Domain;
using Hoss.Features.DealHand;
using JasperFx.Events;
using JasperFx.Events.Projections;
using Microsoft.Extensions.DependencyInjection;
using Polecat;
using Wolverine;
using Wolverine.Polecat;

namespace Hoss;

public static class CritterStack
{
  /// <summary>
  /// The whole write/read path: Polecat as the SQL Server event store with <see cref="HossGame"/> as an
  /// Inline self-aggregating snapshot, backing Wolverine's outbox; Wolverine discovers the slices here.
  /// </summary>
  public static IServiceCollection AddHoss(this IServiceCollection services, string connectionString)
  {
    services
      .AddPolecat(opts =>
      {
        opts.Connection(connectionString);
        opts.DatabaseSchemaName = "hoss";
        opts.Events.StreamIdentity = StreamIdentity.AsString;            // "hoss-{code}"
        opts.Projections.Snapshot<HossGame>(SnapshotLifecycle.Inline);   // read-your-own-writes, no daemon
      })
      // Polecat does NOT create pc_streams/pc_events lazily on FetchForWriting (unlike Marten), so a
      // [WriteAggregate] on a fresh database fails with "Invalid object name". Build everything at startup.
      .ApplyAllDatabaseChangesOnStartup()
      .IntegrateWithWolverine();

    // GameChangedHandler pushes through IHubContext<GameHub>; the host maps the hub at /hubs/game.
    services.AddSignalR();

    services.AddSingleton(new Shuffler(Random.Shared));   // the deal's randomness, method-injected into DealHand

    services.AddWolverine(opts =>
    {
      opts.Policies.AutoApplyTransactions();
      opts.Discovery.IncludeAssembly(typeof(CritterStack).Assembly);
    });

    return services;
  }
}
