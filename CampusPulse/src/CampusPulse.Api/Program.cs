using CampusPulse.Api.Data;
using CampusPulse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers(options => options.Filters.Add(new AuthorizeFilter("CampusStaff")));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services
    .AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);
builder.Services.AddHttpLogging(options =>
{
    options.LoggingFields = HttpLoggingFields.RequestMethod
        | HttpLoggingFields.ResponseStatusCode
        | HttpLoggingFields.Duration;
});
builder.Services
    .AddOptions<EngagementRuleOptions>()
    .BindConfiguration("EngagementRules")
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services
    .AddOptions<EngagementEvaluationScheduleOptions>()
    .BindConfiguration("EngagementEvaluation")
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
var authority = builder.Configuration["Authentication:Authority"];
var audience = builder.Configuration["Authentication:Audience"];
var roleClaimType = builder.Configuration["Authentication:RoleClaimType"] ?? "cognito:groups";
var requiredTokenUse = builder.Configuration["Authentication:RequiredTokenUse"];
var requiredScope = builder.Configuration["Authentication:RequiredScope"];
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = authority;
        options.Audience = audience;
        options.RequireHttpsMetadata = builder.Configuration.GetValue(
            "Authentication:RequireHttpsMetadata",
            defaultValue: true);
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            RoleClaimType = roleClaimType
        };
    });
var jwtOptions = builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Validate(
        options => Uri.TryCreate(options.Authority, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps,
        "Authentication:Authority must be a valid HTTPS issuer URL.")
    .Validate(options => !string.IsNullOrWhiteSpace(options.Audience),
        "Authentication:Audience must be configured.")
    .Validate(
        _ => !string.IsNullOrWhiteSpace(requiredTokenUse),
        "Authentication:RequiredTokenUse must be configured.")
    .Validate(
        _ => !string.IsNullOrWhiteSpace(requiredScope),
        "Authentication:RequiredScope must be configured.");
if (!builder.Environment.IsDevelopment())
{
    jwtOptions.ValidateOnStart();
}
void RequireCampusApiToken(AuthorizationPolicyBuilder policy)
{
    policy.RequireAuthenticatedUser();
    if (!string.IsNullOrWhiteSpace(requiredTokenUse))
    {
        policy.RequireClaim("token_use", requiredTokenUse);
    }

    if (!string.IsNullOrWhiteSpace(requiredScope))
    {
        var scope = requiredScope;
        policy.RequireAssertion(context => context.User
            .FindAll("scope")
            .SelectMany(claim => claim.Value.Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Contains(scope, StringComparer.Ordinal));
    }
}

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("CampusStaff", policy =>
    {
        RequireCampusApiToken(policy);
        policy.RequireRole("Staff", "Administrator");
    });
    options.AddPolicy("CampusStaffWithSubject", policy =>
    {
        RequireCampusApiToken(policy);
        policy.RequireRole("Staff", "Administrator").RequireClaim("sub");
    });
    options.AddPolicy("CampusAdministrator", policy =>
    {
        RequireCampusApiToken(policy);
        policy.RequireRole("Administrator");
    });
});
var connectionString = builder.Configuration.GetConnectionString("CampusPulse")
    ?? throw new InvalidOperationException("Connection string 'CampusPulse' is not configured.");
builder.Services.AddDbContext<CampusPulseDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped<ICampusPulseStore, EfCampusPulseStore>();
builder.Services.AddScoped<ICourseAccessService, CourseAccessService>();
builder.Services.AddScoped<IEngagementEvaluationService, EngagementEvaluationService>();
builder.Services.AddSingleton<IEngagementEvaluationRunState, EngagementEvaluationRunState>();
builder.Services.AddSingleton<EngagementEvaluationWorker>();
builder.Services.AddHostedService(serviceProvider =>
    serviceProvider.GetRequiredService<EngagementEvaluationWorker>());

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
}

app.UseHttpLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program { }
