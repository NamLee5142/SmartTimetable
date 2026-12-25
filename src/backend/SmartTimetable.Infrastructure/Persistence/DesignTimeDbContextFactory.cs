using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SmartTimetable.Infrastructure.Persistence;

/// <summary>Used only by the "dotnet ef" tool to create migrations.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<SmartTimetableDbContext>
{
    public SmartTimetableDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SmartTimetableDbContext>()
            .UseSqlite(PersistenceSetup.ConnectionString(":memory:"))
            .Options);
}
