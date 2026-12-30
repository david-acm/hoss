using Hoss;
using Hoss.Features;
using Hoss.Features.FeedbackInbox;
using Hoss.Features.RateLimits;
using Hoss.RateLimits;
using Hoss.Realtime;
using Hoss.Ui;
using Hoss.Web;
using Hoss.Web.Components;
using JasperFx;
using JasperFx.CodeGeneration;
using Microsoft.Extensions.Options;
using Wolverine.Http;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Hoss")
  ?? throw new InvalidOperationException("ConnectionStrings:Hoss is not configured.");

builder.Services.AddHoss(connectionString);
builder.Services.AddHossTelemetry(builder.Configuration);   // a no-op without APPLICATIONINSIGHTS_CONNECTION_STRING
builder.AddHossFeatureFlags();   // App Configuration with AppConfiguration:Endpoint, else configuration and the defaults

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
builder.Services.AddHossHealth();

// The UI: Blazor Interactive Server over the same host (docs/decisions/0001-ui-stack.md).
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
// The pages' own API calls carry this process's relay key, so the rate limits don't count every web player as this
// host's one address (docs/decisions/0012-rate-limits.md).
builder.Services.AddSingleton(RelayKey.New());
var tipsWebLink = Tips.WebLinkFrom(builder.Configuration["Tips:WebLink"]);   // Hoss's Ko-fi page unless configured
var configuredAppStore = builder.Configuration["AppStore:Url"];
var appStoreUrl = configuredAppStore is null ? AppStoreListing.DefaultUrl : AppStoreListing.Parse(configuredAppStore);
builder.Services.AddHossApiAddress();   // where the pages call the API and the hub: Api:Address, else where this server listens
builder.Services.AddHossUi(tipsWebLink: tipsWebLink, appStoreUrl: appStoreUrl);
builder.Services.AddHostedService<StayAwake>();   // a player at a quiet table keeps the server up (docs/deploy.md)

var app = builder.Build();

// The browser security headers on every response (#295): CSP, no framing, nosniff, referrer, permissions, HSTS.
app.UseHossSecurityHeaders();
app.MapHossHealth();
app.MapGet("/.well-known/apple-app-site-association", () => Results.Content(
  """
  {"applinks":{"details":[{"appIDs":["S742ZD4BF2.com.davidacm.hoss"],"components":[{"/":"/games/*"}]}]}}
  """,
  "application/json"));
// Each request runs in the visit its X-Hoss-Visit header names; its span gets the visit and the game (docs/telemetry.md).
app.UseHossVisits();
// Opening games, joining, feedback and new page connections are rate limited: a 429 with the RateLimits flag on, a log
// line with it off (docs/decisions/0012-rate-limits.md).
app.UseHossRateLimits();
// A database fault on an API call is a 503 the page can explain, not a 500 (#96).
DatabaseUnavailable.Guard(app);
// Every seat move must carry its seat's token (docs/decisions/0005-seat-tokens.md). A JSON body that can't be read stays a
// 400 (#347): Wolverine 7.2 made it a 422 by default, and the released app shows a 400's detail.
app.MapWolverineEndpoints(opts =>
{
  opts.InvalidRequestBodyStatusCode = StatusCodes.Status400BadRequest;
  opts.AddMiddleware(typeof(SeatGuard), SeatGuard.Guards);
  opts.AddMiddleware(typeof(TurnTimes), TurnTimes.Times);
});
app.MapHub<GameHub>("/hubs/game");

// The owner's feedback inbox page is a plain 404, like any unknown path, while the inbox is off (no key configured).
app.Use(async (context, next) =>
{
  if (context.Request.Path.StartsWithSegments(FeedbackInboxSettings.PagePath)
      && !InboxKey.IsOn(context.RequestServices.GetRequiredService<IOptions<FeedbackInboxSettings>>().Value.InboxKey))
    context.Response.StatusCode = StatusCodes.Status404NotFound;
  else
    await next();
});

app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
  .AddInteractiveServerRenderMode()
  .AddAdditionalAssemblies(typeof(Routes).Assembly);

// No args runs the host; otherwise the JasperFx CLI (describe, codegen, db-apply, resources, ...).
return await app.RunJasperFxCommands(args);

public partial class Program;
