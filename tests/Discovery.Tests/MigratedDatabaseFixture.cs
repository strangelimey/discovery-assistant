using Discovery.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Discovery.Tests;

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<MigratedDatabaseFixture>
{
	public const string Name = "postgres";
}

/// <summary>
/// Ensures migrations (including CREATE EXTENSION vector) have run before any
/// database test connects. On a fresh database (CI), a test that connects
/// pre-migration caches a type map without the vector type and fails with
/// "cannot resolve 'vector'" - an ordering race a warm local database never
/// shows. Contexts created after this fixture get a correct type map.
/// </summary>
public sealed class MigratedDatabaseFixture : IAsyncLifetime
{
	public async Task InitializeAsync()
	{
		try
		{
			await using var db = new DiscoveryDbContext(
				new DbContextOptionsBuilder<DiscoveryDbContext>()
					.UseNpgsql(
						"Host=localhost;Port=5432;Database=discovery;Username=discovery;Password=discovery_dev",
						npgsql => npgsql.UseVector())
					.Options);
			await db.Database.MigrateAsync();

			// The connection that RAN the migration cached the database's
			// type catalogue before CREATE EXTENSION vector executed - and
			// that cache is shared with later connections. Reload it, or
			// every vector write fails with "cannot resolve 'vector'".
			var connection = (NpgsqlConnection)db.Database.GetDbConnection();
			await connection.OpenAsync();
			await connection.ReloadTypesAsync();
		}
		catch
		{
			// Postgres unreachable: the [PostgresFact]-gated tests will skip
			// themselves; the fixture must not fail the run.
		}
	}

	public Task DisposeAsync() => Task.CompletedTask;
}
