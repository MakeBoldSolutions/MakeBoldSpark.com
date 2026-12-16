using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PromptSpark.Domain.Data;

public class GPTDbContextFactory : IDesignTimeDbContextFactory<GPTDbContext>
{
    public GPTDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<GPTDbContext>();
        optionsBuilder.UseSqlite("Data Source=prompts-design.db");

        return new GPTDbContext(optionsBuilder.Options);
    }
}
