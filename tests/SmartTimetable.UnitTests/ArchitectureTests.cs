using System.Reflection;

namespace SmartTimetable.UnitTests;

/// <summary>Protects the dependency direction of the modular monolith.</summary>
public class ArchitectureTests
{
    [Theory]
    [InlineData("SmartTimetable.Domain", "SmartTimetable.Application")]
    [InlineData("SmartTimetable.Domain", "SmartTimetable.Infrastructure")]
    [InlineData("SmartTimetable.Domain", "SmartTimetable.Scheduling")]
    [InlineData("SmartTimetable.Domain", "Microsoft.EntityFrameworkCore")]
    [InlineData("SmartTimetable.Domain", "Microsoft.AspNetCore")]
    [InlineData("SmartTimetable.Domain", "Google.OrTools")]
    [InlineData("SmartTimetable.Application", "SmartTimetable.Infrastructure")]
    [InlineData("SmartTimetable.Application", "SmartTimetable.Scheduling")]
    [InlineData("SmartTimetable.Application", "Google.OrTools")]
    [InlineData("SmartTimetable.Scheduling", "SmartTimetable.Infrastructure")]
    [InlineData("SmartTimetable.Infrastructure", "SmartTimetable.Scheduling")]
    public void Module_does_not_depend_on(string module, string forbidden)
    {
        var references = Assembly.Load(module).GetReferencedAssemblies();

        Assert.DoesNotContain(
            references,
            reference => reference.Name!.StartsWith(forbidden, StringComparison.Ordinal));
    }
}
