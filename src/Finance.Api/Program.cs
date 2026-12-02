using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Claims;
using System.Globalization;
using System.Threading.RateLimiting;
using Finance.Api.Configuration;
using Finance.Api.Errors;
using Finance.Api.Features;
using Finance.Api.Features.Accounts;
using Finance.Api.Features.Auth;
using Finance.Api.Features.BudgetSpaces;
using Finance.Api.Features.Categories;
using Finance.Api.Features.Reports;
using Finance.Api.Features.Transactions;
using Finance.Api.Features.Transfers;
using Finance.Api.Services;
using Finance.Infrastructure.Data;
using Finance.Infrastructure.Identity;
using Finance.Localization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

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
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
builder.Services.Configure<MailpitOptions>(builder.Configuration.GetSection("Mailpit"));
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ??
          throw new InvalidOperationException("Configure the Jwt section.");
if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
    throw new InvalidOperationException("Configure Jwt:Key with a secret of at least 32 characters.");
builder.Services.AddIdentityCore<FinanceUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<FinanceDbContext>()
    .AddDefaultTokenProviders();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var securityStamp = context.Principal?.FindFirstValue(ClaimTypes.SerialNumber);
                if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(securityStamp))
                {
                    context.Fail(ValidationMessages.Get("InvalidToken"));
                    return;
                }

                var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<FinanceUser>>();
                var user = await users.FindByIdAsync(userId);
                if (user is null || !string.Equals(user.SecurityStamp, securityStamp, StringComparison.Ordinal))
                    context.Fail(ValidationMessages.Get("RevokedToken"));
            }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});
builder.Services.AddLocalization();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddOpenApi();
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<BudgetSpaceSharingService>();
builder.Services.AddScoped<IAuthManager, AuthManager>();
builder.Services.AddScoped<IJwtTokenManager, JwtTokenManager>();
builder.Services.AddScoped<IOnboardingService, OnboardingService>();
builder.Services.AddScoped<BudgetSpaceAccess>();
builder.Services.AddScoped<BudgetSpacesService>();
builder.Services.AddScoped<AccountsService>();
builder.Services.AddScoped<CategoriesService>();
builder.Services.AddScoped<TransactionsService>();
builder.Services.AddScoped<TransfersService>();
builder.Services.AddScoped<ReportsService>();
builder.Services.AddSingleton<AuthRequestValidator>();
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy
            .AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod()));

var app = builder.Build();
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
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.MapControllers();
app.Run();

public partial class Program;
