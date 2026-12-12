using Hoss;
using Hoss.Realtime;
using JasperFx;
using JasperFx.CodeGeneration;
using Wolverine.Http;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Hoss")
  ?? throw new InvalidOperationException("ConnectionStrings:Hoss is not configured.");

builder.Services.AddHoss(connectionString);

// Codegen: Production runs on the committed code in Internal/Generated (Wolverine 7's default is Static +
// AssertAllPreGeneratedTypesExist); Development and the tests generate in memory. The slices live in the
// Hoss assembly but the generated code is compiled into this host, so point JasperFx here.
builder.Services.CritterStackDefaults(opts =>
{
  opts.ApplicationAssembly = typeof(Program).Assembly;
  opts.Development.GeneratedCodeMode = TypeLoadMode.Dynamic;
  opts.Production.GeneratedCodeMode = TypeLoadMode.Static;
});

builder.Services.AddWolverineHttp();

var app = builder.Build();

app.MapWolverineEndpoints();
app.MapHub<GameHub>("/hubs/game");

// No args runs the host; otherwise the JasperFx CLI (describe, codegen, db-apply, resources, ...).
return await app.RunJasperFxCommands(args);

public partial class Program;
