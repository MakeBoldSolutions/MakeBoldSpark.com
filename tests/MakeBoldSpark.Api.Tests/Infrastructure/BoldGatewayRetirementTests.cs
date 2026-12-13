using System.Net;
using MakeBoldSpark.Api.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MakeBoldSpark.Api.Tests.Infrastructure;

/// <summary>ADR 0015: the Bold gateway is gone, and retiring it does not delete stored records.</summary>
[TestClass]
public class BoldGatewayRetirementTests
{
    [TestMethod]
    [DataRow("GET", "/api/integrations/bold/v1/health")]
    [DataRow("POST", "/api/integrations/bold/v1/completions")]
    [DataRow("POST", "/api/admin/bold/tokens")]
    public async Task Retired_routes_are_not_found(string method, string route)
    {
        await using var factory = new MakeBoldSparkWebApplicationFactory();
        await factory.InitializeAsync();
        var response = await factory.CreateAdminClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), route));
        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task Upgrade_keeps_existing_bold_records()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bold-retirement-test-{Guid.NewGuid():N}.db");
        var options = new DbContextOptionsBuilder<MakeBoldSparkDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
        try
        {
            await using var db = new MakeBoldSparkDbContext(options);
            await db.GetService<IMigrator>().MigrateAsync("20260912180541_AddFamilyMemories");
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO BoldInstallTokens (Name, TokenHash, CreatedAt) VALUES ('Fictional install', 'hash', '2026-01-01 00:00:00+00:00')");
            await db.Database.MigrateAsync();
            Assert.IsFalse(db.Database.HasPendingModelChanges());
            Assert.AreEqual(1, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM BoldInstallTokens").SingleAsync());
            Assert.AreEqual(0, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM BoldRuns").SingleAsync());
        }
        finally { File.Delete(path); }
    }
}
