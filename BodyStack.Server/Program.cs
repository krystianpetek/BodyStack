using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using BodyStack.Server.Api;
using BodyStack.Server.Application.Accounts;
using BodyStack.Server.Application.Checks;
using BodyStack.Server.Application.Connections;
using BodyStack.Server.Application.Days;
using BodyStack.Server.Application.Demo;
using BodyStack.Server.Application.Imports;
using BodyStack.Server.Application.Races;
using BodyStack.Server.Application.Tracking;
using BodyStack.Server.Application.Weights;
using BodyStack.Server.Domain.Accounts;
using BodyStack.Server.Infrastructure.Background;
using BodyStack.Server.Infrastructure.Persistence;
using BodyStack.Server.Infrastructure.Security;
using BodyStack.Server.Integrations.Fitatu;
using BodyStack.Server.Integrations.Intervals;
using BodyStack.Server.Integrations.Suunto;
using BodyStack.Server.Realtime;
using BodyStack.Server.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

AddServerLimits(builder);
AddReverseProxy(builder);
AddDatabase(builder);
AddAccounts(builder);
AddConnections(builder);
AddDays(builder);
AddHistory(builder);
AddDemo(builder);
AddApi(builder);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

switch (args)
{
    case [CreateAccountCommand.Name, .. var options]:
        return await CreateAccountCommand.RunAsync(app.Services, options, ConsolePassword.Read);
    case [SetPasswordCommand.Name, .. var options]:
        return await SetPasswordCommand.RunAsync(app.Services, options, ConsolePassword.Read);
}

// The demo has to be complete for its very first visitor.
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<DemoAccount>().EnsureCreatedAsync(CancellationToken.None);
    await app.Services.GetRequiredService<DemoData>().BringUpToDateAsync(CancellationToken.None);
}

app.UseForwardedHeaders();
app.UseSecurityHeaders();
app.UseHsts();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseRequestLocalization();
app.UseOwnOriginOnly(MonthHub.Path);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous();
app.MapFallbackToFile("/index.html").AllowAnonymous();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapHub<MonthHub>(MonthHub.Path, hub => hub.CloseOnAuthenticationExpiration = true)
    .RequireRateLimiting(RequestLimits.LiveUpdates);

var api = app.MapGroup("/api").RequireCsrfToken().ProtectDemo().StartWatchOnFirstVisit();
api.MapGet("/health", () => new { status = "ok" }).AllowAnonymous();
api.MapAccountEndpoints();
api.MapDemoEndpoints();
api.MapConnectionEndpoints();
api.MapDayEndpoints();
api.MapTrackingEndpoints();
api.MapWeightEndpoints();
api.MapCheckEndpoints();
api.MapHistoryImportEndpoints();
api.MapYearEndpoints();
api.MapRaceEndpoints();
api.MapFallback(() => Results.NotFound());

await app.RunAsync();
return 0;

static void AddServerLimits(WebApplicationBuilder builder)
{
    // The largest thing anyone sends is a Suunto token. Files with weights and routes have their own, larger limits. The server reads a request before it knows who sent it.
    builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 64 * 1024);
    builder.Services.AddRequestLimits();

    // Only for this host: other addresses of the same domain are not this app's to decide about.
    builder.Services.AddHsts(options =>
    {
        options.MaxAge = TimeSpan.FromDays(365);
        options.IncludeSubDomains = false;
        options.Preload = false;
    });
}

static void AddReverseProxy(WebApplicationBuilder builder)
{
    // A proxy that ends HTTPS tells the app the visitor's scheme and address in headers. Anybody can send those
    // headers, so they count only when they come from a network listed here, or from this machine.
    var trustedNetworks = builder.Configuration.GetSection("ReverseProxy:TrustedNetworks").Get<string[]>() ?? [];
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        foreach (var network in trustedNetworks)
        {
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        }
    });
}

static void AddDatabase(WebApplicationBuilder builder)
{
    builder.Services.AddDbContext<AppDbContext>((services, options) =>
    {
        var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:Default is not set. The README explains how to set it.");
        }

        options.UseNpgsql(connectionString);
    });
}

static void AddAccounts(WebApplicationBuilder builder)
{
    // The keys encrypt connection tokens and sign-in cookies. They live outside the database on purpose (ADR 0003).
    var dataProtection = builder.Services.AddDataProtection().SetApplicationName("BodyStack");
    var keysPath = builder.Configuration["DataProtection:KeysPath"];
    if (!string.IsNullOrWhiteSpace(keysPath))
    {
        dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
    }
    else if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("DataProtection:KeysPath is not set. The README explains how to set it.");
    }

    builder.Services
        .AddIdentityCore<Account>(options =>
        {
            options.User.RequireUniqueEmail = true;

            // A long password beats a short one with odd characters.
            options.Password.RequiredLength = 12;
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
        })
        .AddEntityFrameworkStores<AppDbContext>()
        .AddSignInManager();

    builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
    builder.Services.ConfigureApplicationCookie(options =>
    {
        options.Cookie.Name = "__Host-BodyStack";
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.ExpireTimeSpan = TimeSpan.FromDays(14);

        // This is an API, so answer with a status code instead of sending people to a sign-in page.
        options.Events.OnRedirectToLogin = context => Reject(context.Response, StatusCodes.Status401Unauthorized);
        options.Events.OnRedirectToAccessDenied = context => Reject(context.Response, StatusCodes.Status403Forbidden);
    });

    // Endpoints need a signed-in account unless they say otherwise.
    builder.Services.AddAuthorizationBuilder()
        .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

    builder.Services.AddAntiforgery(options =>
    {
        options.HeaderName = Csrf.HeaderName;
        options.Cookie.Name = "__Host-BodyStack.Csrf";
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
    });

    // Signing out and a new password change the account's stamp. This is how soon other sessions notice.
    builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(2));

    builder.Services.AddSingleton<SignInLimits>();
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<CurrentAccount>();

    static Task Reject(HttpResponse response, int statusCode)
    {
        response.StatusCode = statusCode;
        return Task.CompletedTask;
    }
}

static void AddConnections(WebApplicationBuilder builder)
{
    builder.Services.AddOptions<FitatuOptions>()
        .BindConfiguration("Fitatu")
        .Validate(o => !string.IsNullOrWhiteSpace(o.BaseUrl), "Fitatu:BaseUrl is required")
        .Validate(o => !string.IsNullOrWhiteSpace(o.ApiKey), "Fitatu:ApiKey is required")
        .ValidateOnStart();

    builder.Services.AddSingleton<JwtParser>();
    builder.Services.AddHttpClient<FitatuClient>((services, http) =>
        http.BaseAddress = new Uri(services.GetRequiredService<IOptions<FitatuOptions>>().Value.BaseUrl));

    builder.Services.AddSingleton<SuuntoParser>();
    builder.Services.AddHttpClient<SuuntoClient>()
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
        });

    builder.Services.AddHttpClient<IntervalsClient>(IntervalsClient.Configure)
        .ConfigurePrimaryHttpMessageHandler(IntervalsClient.CreateHandler);

    builder.Services.AddMemoryCache();
    builder.Services.AddSingleton<AccountLocks>();
    builder.Services.AddOptions<FetchOptions>().BindConfiguration("Fetch");
    builder.Services.AddSingleton<BackgroundFetches>();
    builder.Services.AddSingleton<WatchMemory>();
    builder.Services.AddSingleton<FitatuRenewals>();
    builder.Services.AddSingleton<ConnectionTokenProtector>();
    builder.Services.AddScoped<IServiceClientFactory, ServiceClientFactory>();
    builder.Services.AddScoped<ConnectionStore>();
    builder.Services.AddScoped<FitatuMeals>();
    builder.Services.AddScoped<SuuntoWatch>();
    builder.Services.AddSingleton<IntervalsPauses>();
    builder.Services.AddScoped<IntervalsData>();
    builder.Services.AddScoped<IntervalsHistory>();
}

static void AddDays(WebApplicationBuilder builder)
{
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddScoped<DayReader>();
    builder.Services.AddScoped<YearReader>();
    builder.Services.AddScoped<GenerateDailyTrackingExportUseCase>();
    builder.Services.AddScoped<GenerateWeeklyTrackingExportUseCase>();
    builder.Services.AddSingleton<MonthRecalculationQueue>();
    builder.Services.AddSingleton<MonthRecalculator>();
    builder.Services.AddHostedService<MonthRecalculationWorker>();
}

static void AddHistory(WebApplicationBuilder builder)
{
    builder.Services.AddScoped<WatchHistory>();
    builder.Services.AddScoped<WeightStore>();
    builder.Services.AddScoped<RaceStore>();
    builder.Services.AddScoped<PlannedRaces>();
    builder.Services.AddScoped<RacePlanner>();
    builder.Services.AddScoped<CheckReader>();

    builder.Services.AddOptions<HistoryImportOptions>().BindConfiguration("HistoryImport");
    builder.Services.AddSingleton<HistoryImportSignal>();
    builder.Services.AddScoped<HistoryImports>();
    builder.Services.AddHostedService<HistoryImportWorker>();
}

static void AddDemo(WebApplicationBuilder builder)
{
    builder.Services.AddScoped<DemoAccount>();
    builder.Services.AddSingleton<DemoData>();
    builder.Services.AddSingleton<DemoAnswers>();
    builder.Services.AddSingleton<DemoRecalculationQueue>();
    builder.Services.AddHostedService<DemoRecalculationWorker>();
    builder.Services.Configure<SecurityStampValidatorOptions>(options =>
        options.OnRefreshingPrincipal = DemoVisitor.KeepWhenRefreshing);

    // Names of the demo's food follow the Accept-Language header. Numbers and dates never do.
    builder.Services.Configure<RequestLocalizationOptions>(options =>
    {
        options.DefaultRequestCulture = new RequestCulture(CultureInfo.InvariantCulture, new CultureInfo("en"));
        options.SupportedCultures = [CultureInfo.InvariantCulture];
        options.SupportedUICultures = [new CultureInfo("en"), new CultureInfo("pl")];
        options.RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()];
    });
}

static void AddApi(WebApplicationBuilder builder)
{
    builder.Services.ConfigureHttpJsonOptions(options =>
        options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<ApiErrorHandler>();
    builder.Services.AddSignalR();
    builder.Services.AddSingleton<IUserIdProvider, ListenerIdProvider>();
    builder.Services.AddOpenApi();
}
