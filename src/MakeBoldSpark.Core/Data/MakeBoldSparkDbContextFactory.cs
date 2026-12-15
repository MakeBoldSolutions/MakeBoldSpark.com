using Microsoft.EntityFrameworkCore.Design;

namespace MakeBoldSpark.Core.Data;

public class MakeBoldSparkCoreDbContextFactory : IDesignTimeDbContextFactory<MakeBoldSparkCoreDbContext>
{
    public MakeBoldSparkCoreDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<MakeBoldSparkCoreDbContext>();
        optionsBuilder.UseSqlite("Data Source=cms-design.db");

        return new MakeBoldSparkCoreDbContext(optionsBuilder.Options);
    }
}
