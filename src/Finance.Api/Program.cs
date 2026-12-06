using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Claims;
using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Finance.Api.Configuration;
using Finance.Api.Errors;
using Finance.Api.Features;
using Finance.Api.Features.Accounts;
using Finance.Api.Features.Auth;
using Finance.Api.Features.BudgetPlanning;
using Finance.Api.Features.BudgetSpaces;
using Finance.Api.Features.Categories;
using Finance.Api.Features.Notifications;
using Finance.Api.Features.Reports;
using Finance.Api.Features.Transactions;
using Finance.Api.Features.Transfers;
using Finance.Api.Services;
using Finance.Infrastructure.Data;
using Finance.Infrastructure.Identity;
using Finance.Localization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsEnvironment("Testing"))
{
    var databaseName = $"Finance.TestMode.{Guid.NewGuid():N}";
    builder.Services.AddDbContext<FinanceDbContext>(options =>
        options.UseInMemoryDatabase(databaseName));
}
else
{
    var connectionString = builder.Configuration.GetConnectionString("FinanceDb");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException(
            "Configure ConnectionStrings:FinanceDb using user secrets or environment variables.");

    builder.Services.AddDbContext<FinanceDbContext>(options =>
        options.UseSqlServer(connectionString));
}
var production = builder.Environment.IsProduction();
var trustedProxy = builder.Configuration["ReverseProxy:KnownProxy"];
var keyPath = builder.Configuration["DataProtection:KeyPath"];
var mailSection = builder.Configuration.GetSection(production ? "Smtp" : "Mailpit");
builder.Services.AddOptions<SmtpOptions>().Bind(mailSection).Validate(mail => !production ||
    mail.UseSsl && !string.IsNullOrWhiteSpace(mail.User) && !string.IsNullOrWhiteSpace(mail.Password) &&
    !string.IsNullOrWhiteSpace(mail.Host) && !mail.Host.Equals("mailpit", StringComparison.OrdinalIgnoreCase) &&
    !string.IsNullOrWhiteSpace(mail.From) &&
    mail.Port is > 0 and <= 65535 && mail.TimeoutSeconds > 0 &&
    Uri.TryCreate(mail.FrontendUrl, UriKind.Absolute, out var origin) && origin.Scheme == "https" &&
    origin.AbsolutePath == "/" && origin.UserInfo.Length == 0 && origin.Query.Length == 0 && origin.Fragment.Length == 0,
    "Configure an authenticated STARTTLS SMTP service and a public HTTPS origin for production.").ValidateOnStart();

if (production && string.IsNullOrWhiteSpace(keyPath))
    throw new InvalidOperationException("Configure a persistent DataProtection:KeyPath in production.");
var protection = builder.Services.AddDataProtection();
if (!string.IsNullOrWhiteSpace(keyPath))
    protection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
else if (builder.Environment.IsEnvironment("Testing"))
    protection.UseEphemeralDataProtectionProvider();

if (!string.IsNullOrWhiteSpace(trustedProxy) || production)
{
    if (!IPAddress.TryParse(trustedProxy, out var proxy))
        throw new InvalidOperationException("Configure ReverseProxy:KnownProxy with the trusted proxy IP address.");
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        options.KnownProxies.Add(proxy);
        options.ForwardLimit = 1;
        options.RequireHeaderSymmetry = true;
    });
}
builder.Services.AddIdentityCore<FinanceUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Tokens.PasswordResetTokenProvider = PasswordResetTokenOptions.ProviderName;
    })
    .AddEntityFrameworkStores<FinanceDbContext>()
    .AddDefaultTokenProviders()
    .AddTokenProvider<PasswordResetTokenProvider>(PasswordResetTokenOptions.ProviderName);
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = production ? "__Host-PodliczSession" : "PodliczSession";
        options.Cookie.Path = "/";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = production ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = BrowserSessions.Lifetime;
        options.SlidingExpiration = false;
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var sessions = context.HttpContext.RequestServices.GetRequiredService<BrowserSessions>();
                if (!await sessions.IsValidAsync(context.Principal, context.HttpContext.RequestAborted))
                    context.RejectPrincipal();
            },
            OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            },
            OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.SuppressReadingTokenFromFormBody = true;
    options.Cookie.SecurePolicy = production ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
});
builder.Services.AddAuthorization();
builder.Services.AddOptions<AuthRateLimitOptions>().BindConfiguration("AuthRateLimits")
    .Validate(limits => limits.PublicEmailRequests > 0 && limits.AuthenticatedEmailRequests > 0 && limits.RecipientDeliveries > 0,
        "Auth rate limits must be positive.").ValidateOnStart();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (rejection, token) =>
    {
        if (rejection.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            rejection.HttpContext.Response.Headers.RetryAfter =
                Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        await rejection.HttpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Detail = ValidationMessages.Get("RateLimitExceeded"),
            Extensions = { ["code"] = "RateLimitExceeded" }
        }, options: null, contentType: "application/problem+json", cancellationToken: token);
    };
    options.AddPolicy("login", LimitAuthAttempts);
    options.AddPolicy("reset-link", LimitAuthAttempts);
    options.AddPolicy("public-email", context => RateLimitPartition.GetFixedWindowLimiter(
        ClientAddress(context), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = context.RequestServices.GetRequiredService<IOptions<AuthRateLimitOptions>>().Value.PublicEmailRequests,
            Window = TimeSpan.FromMinutes(15),
            QueueLimit = 0
        }));
    options.AddPolicy("authenticated-email", context =>
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return RateLimitPartition.GetNoLimiter("anonymous");
        return RateLimitPartition.GetFixedWindowLimiter(userId, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = context.RequestServices.GetRequiredService<IOptions<AuthRateLimitOptions>>().Value.AuthenticatedEmailRequests,
            Window = TimeSpan.FromMinutes(15),
            QueueLimit = 0
        });
    });
});
builder.Services.AddLocalization();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddOpenApi();
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddSingleton<PublicMailQueue>();
builder.Services.AddHostedService(services => services.GetRequiredService<PublicMailQueue>());
builder.Services.AddSingleton<EmailDeliveryLimits>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<BudgetSpaceSharingService>();
builder.Services.AddScoped<IAuthManager, AuthManager>();
builder.Services.AddScoped<BrowserSessions>();
builder.Services.AddScoped<IOnboardingService, OnboardingService>();
builder.Services.AddScoped<BudgetSpaceAccess>();
builder.Services.AddScoped<BudgetSpacesService>();
builder.Services.AddScoped<AccountsService>();
builder.Services.AddScoped<CategoriesService>();
builder.Services.AddScoped<TransactionsService>();
builder.Services.AddScoped<TransfersService>();
builder.Services.AddScoped<ReportsService>();
builder.Services.AddBudgetPlanning();
builder.Services.Configure<NotificationPushOptions>(builder.Configuration.GetSection("WebPush"));
builder.Services.AddScoped<NotificationsService>();
builder.Services.AddScoped<ReminderSchedule>();
builder.Services.AddScoped<ReminderDeliveryQueue>();
builder.Services.AddHttpClient<NotificationPush>(http => http.Timeout = TimeSpan.FromSeconds(25))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    .RemoveAllLoggers();
if (!builder.Environment.IsEnvironment("Testing"))
    builder.Services.AddHostedService<ReminderWorker>();
builder.Services.AddSingleton<AuthRequestValidator>();

var app = builder.Build();
if (!string.IsNullOrWhiteSpace(trustedProxy))
    app.UseForwardedHeaders();
var supportedCultures = new[] { new CultureInfo("en"), new CultureInfo("pl") };
var localizationOptions = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture("en"),
    SupportedCultures = supportedCultures,
    SupportedUICultures = supportedCultures,
    RequestCultureProviders =
    [
        new QueryStringRequestCultureProvider(),
        new CookieRequestCultureProvider(),
        new AcceptLanguageHeaderRequestCultureProvider()
    ]
};
app.UseRequestLocalization(localizationOptions);
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsEnvironment("Testing"))
    await TestDataSeeder.SeedAsync(app.Services, app.Configuration);
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    var method = context.Request.Method;
    if (context.Request.Path.StartsWithSegments("/api") &&
        (HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method)))
    {
        var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
        try { await antiforgery.ValidateRequestAsync(context); }
        catch (AntiforgeryValidationException)
        {
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "RequestVerificationFailed");
        }
    }
    await next(context);
});
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.MapControllers();
app.Run();

static string ClientAddress(HttpContext context) => context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown";

static RateLimitPartition<string> LimitAuthAttempts(HttpContext context) => RateLimitPartition.GetFixedWindowLimiter(
    ClientAddress(context),
    _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = 20,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
        AutoReplenishment = true
    });

public partial class Program;
