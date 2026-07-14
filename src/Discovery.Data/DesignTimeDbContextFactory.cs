using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Discovery.Data;

/// <summary>
/// Used ONLY by the dotnet-ef command-line tool, which needs a way to build
/// the context without a running application. The connection string here is
/// the local dev container's; the real application supplies its own via
/// configuration.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<DiscoveryDbContext>
{
	public DiscoveryDbContext CreateDbContext(string[] args)
	{
		var options = new DbContextOptionsBuilder<DiscoveryDbContext>()
			.UseNpgsql(
				"Host=localhost;Port=5432;Database=discovery;Username=discovery;Password=discovery_dev",
				npgsql => npgsql.UseVector())
			.Options;

		return new DiscoveryDbContext(options);
	}
}
