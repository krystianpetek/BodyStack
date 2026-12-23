using Testcontainers.PostgreSql;
using Xunit;

namespace BodyStack.Server.Tests.Api;

/// <summary>
/// The API tests need PostgreSQL. This starts a throwaway one in Docker before the first of them and removes it after
/// the last, so all a developer needs is a running Docker.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    // Every test database keeps connections of its own for a while, and together they are more than the usual 100.
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithCommand("-c", "max_connections=500")
        .Build();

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
