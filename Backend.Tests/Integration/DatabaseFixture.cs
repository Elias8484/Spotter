using Backend.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace Backend.Tests.Integration;

public class DatabaseFixture(IMessageSink log) : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:17-alpine")
        .Build();

    public CustomWebApplicationFactory Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        Factory = new CustomWebApplicationFactory(_postgres.GetConnectionString());

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Stop if the API is connected to anything other than the test container.
        var port = _postgres.GetMappedPublicPort(PostgreSqlBuilder.PostgreSqlPort);
        if (db.Database.GetDbConnection().DataSource is var source && !source.Contains(port.ToString()))
            throw new InvalidOperationException($"Integration tests must use the test container (port {port}), but the API is connected to {source}.");

        await db.Database.MigrateAsync();
        log.OnMessage(new DiagnosticMessage($"[db] test container ready on port {port}"));
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Test database";
}
