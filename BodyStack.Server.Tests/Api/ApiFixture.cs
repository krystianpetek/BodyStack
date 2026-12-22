using Testcontainers.PostgreSql;
using Xunit;

namespace BodyStack.Server.Tests.Api;

/// <summary>
/// The API tests need PostgreSQL. This starts a throwaway one in Docker before the first of them and removes it after
/// the last, so all a developer needs is a running Docker.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        // Every test with an app of its own leaves its connections open for a while.
        .WithCommand("-c", "max_connections=300").Build();
    private readonly DirectoryInfo _keys = Directory.CreateTempSubdirectory("bodystack-test-keys");

    /// <summary>One app shared by the tests that do not need to restart it.</summary>
    public BodyStackApi Api { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        Api = new BodyStackApi(NewDatabase(), _keys.FullName);
    }

    public async Task DisposeAsync()
    {
        await Api.DisposeAsync();
        await _postgres.DisposeAsync();
        _keys.Delete(recursive: true);
    }

    /// <summary>A connection string for a new, empty database.</summary>
    public string NewDatabase()
        => _postgres.GetConnectionString().Replace("Database=postgres", $"Database=test_{Guid.NewGuid():N}");
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Api";
}
