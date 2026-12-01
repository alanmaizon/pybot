using System.Security.Claims;
using System.Text.Encodings.Web;
using CampusPulse.Api.Data;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace CampusPulse.Api.Tests;

public sealed class CampusPulseApiFactory : WebApplicationFactory<Program>
{
    private readonly string? _postgresConnectionString =
        Environment.GetEnvironmentVariable("CAMPUSPULSE_TEST_POSTGRES_CONNECTION_STRING");
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly string _postgresSchema = $"campuspulse_test_{Guid.NewGuid():N}";
    private string? _testPostgresConnectionString;
    private bool _postgresSchemaCreated;

    public TestTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (_postgresConnectionString is null)
        {
            _connection.Open();
        }

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<CampusPulseDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<CampusPulseDbContext>>();
            if (_postgresConnectionString is null)
            {
                services.AddDbContext<CampusPulseDbContext>(options => options.UseSqlite(_connection));
            }
            else
            {
                var connectionString = _testPostgresConnectionString
                    ?? throw new InvalidOperationException("The PostgreSQL test schema has not been initialized.");
                services.AddDbContext<CampusPulseDbContext>(options => options.UseNpgsql(connectionString));
            }

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services
                .AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = CampusPulseTestAuthHandler.TestSchemeName;
                    options.DefaultChallengeScheme = CampusPulseTestAuthHandler.TestSchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, CampusPulseTestAuthHandler>(
                    CampusPulseTestAuthHandler.TestSchemeName,
                    _ => { });
        });
    }

    public void EnsureDatabaseCreated()
    {
        if (_postgresConnectionString is not null)
        {
            CreatePostgresSchema();
        }

        using var scope = Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<CampusPulseDbContext>().Database;
        if (_postgresConnectionString is null)
        {
            database.EnsureCreated();
        }
        else
        {
            database.Migrate();
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
            DropPostgresSchema();
        }
    }

    private void CreatePostgresSchema()
    {
        if (_postgresSchemaCreated)
        {
            return;
        }

        var connectionStringBuilder = new NpgsqlConnectionStringBuilder(_postgresConnectionString);
        using var connection = new NpgsqlConnection(connectionStringBuilder.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"CREATE SCHEMA \"{_postgresSchema}\"";
        command.ExecuteNonQuery();

        connectionStringBuilder.SearchPath = _postgresSchema;
        connectionStringBuilder.Pooling = false;
        _testPostgresConnectionString = connectionStringBuilder.ConnectionString;
        _postgresSchemaCreated = true;
    }

    private void DropPostgresSchema()
    {
        if (!_postgresSchemaCreated || _postgresConnectionString is null)
        {
            return;
        }

        using var connection = new NpgsqlConnection(_postgresConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"DROP SCHEMA IF EXISTS \"{_postgresSchema}\" CASCADE";
        command.ExecuteNonQuery();
        _postgresSchemaCreated = false;
    }

    public sealed class TestTimeProvider(DateTimeOffset initialTime) : TimeProvider
    {
        private DateTimeOffset _currentTime = initialTime;

        public override DateTimeOffset GetUtcNow() => _currentTime;

        public void Advance(TimeSpan duration) => _currentTime = _currentTime.Add(duration);
    }

    public sealed class CampusPulseTestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string TestSchemeName = "CampusPulseTest";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (Request.Headers.ContainsKey("X-Test-Anonymous"))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var role = Request.Headers.TryGetValue("X-Test-Role", out var requestedRole)
                ? requestedRole.ToString()
                : "Administrator";
            var tokenUse = Request.Headers.TryGetValue("X-Test-Token-Use", out var requestedTokenUse)
                ? requestedTokenUse.ToString()
                : "access";
            var scope = Request.Headers.TryGetValue("X-Test-Scope", out var requestedScope)
                ? requestedScope.ToString()
                : "openid https://campuspulse-api.example.com/api.access";
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "test-adviser"),
                new Claim("cognito:groups", role),
                new Claim("token_use", tokenUse),
                new Claim("scope", scope)
            }.ToList();
            if (!Request.Headers.ContainsKey("X-Test-No-Subject"))
            {
                var subject = Request.Headers.TryGetValue("X-Test-Subject", out var requestedSubject)
                    ? requestedSubject.ToString()
                    : "test-adviser";
                claims.Add(new Claim("sub", subject));
            }
            var identity = new ClaimsIdentity(claims, TestSchemeName, ClaimTypes.Name, "cognito:groups");
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, TestSchemeName);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
