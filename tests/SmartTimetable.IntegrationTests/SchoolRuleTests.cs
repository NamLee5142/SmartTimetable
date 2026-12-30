using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartTimetable.Api.Academic;
using SmartTimetable.Api.Paging;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.IntegrationTests;

public sealed class SchoolRuleTests : SchoolDataTestBase
{
    private static readonly object Monday = new { dayOfWeek = 1, session = "MORNING", period = 1 };

    [Fact]
    public async Task All_rules_are_listed_and_off_at_first()
    {
        var (_, semester, _) = await CreateCalendar();

        var rules = await List<SchoolRuleDetails>(Rules(semester));

        Assert.Equal(["S01", "S02", "S03", "S04", "S05", "S06"], rules.Select(rule => rule.Code));
        Assert.All(rules, rule => Assert.Equal((false, 0, null), (rule.IsActive, rule.Version, rule.Type)));
        Assert.Equal([RuleType.Hard, RuleType.Soft], rules[1].AllowedTypes);
        Assert.Equal(RuleParameterKind.SubjectSlots, rules[1].ParameterKind);
        await Manager.GetAsync(Rules(999)).AssertProblemAsync(HttpStatusCode.NotFound, "semester_not_found");
    }

    [Fact]
    public async Task A_rule_can_be_set_up_changed_and_switched_off()
    {
        var (_, semester, _) = await CreateCalendar();
        var maths = await CreateSubject("TOAN");
        var address = $"{Rules(semester)}/S02";
        var parameters = new { subjectSlots = new[] { new { subjectId = maths, slots = new[] { Monday } } } };

        await Put(address, new { type = "HARD", isActive = true, parameters, version = 0 });
        await Put(address, new { type = "SOFT", weight = 80, isActive = false, parameters, version = 1 });
        await Put(address, new { type = "SOFT", weight = 80, isActive = false, parameters, version = 2 });

        var rule = (await List<SchoolRuleDetails>(Rules(semester)))[1];
        Assert.Equal((RuleType.Soft, 80, false, 2), (rule.Type!.Value, rule.Weight!.Value, rule.IsActive, rule.Version));
        var row = Assert.Single(rule.Parameters!.SubjectSlots!);
        Assert.Equal(maths, row.SubjectId);
        Assert.Equal([new RuleSlot(1, Session.Morning, 1)], row.Slots);
        var logs = (await Manager.GetFromJsonAsync<Page<AuditLogEntry>>("/api/audit-logs?entityType=SchoolRule"))!;
        Assert.Equal(["SCHOOL_RULE_CHANGED", "SCHOOL_RULE_CHANGED"], logs.Items.Select(log => log.Action));
        Assert.Contains("\"type\":\"HARD\"", logs.Items[0].OldValue, StringComparison.Ordinal);
        Assert.Contains("\"weight\":80", logs.Items[0].NewValue, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Wrong_rules_are_refused()
    {
        var (_, semester, _) = await CreateCalendar();
        var address = Rules(semester);
        var slots = new { slots = new[] { Monday } };

        await AssertInvalid("PUT", $"{address}/S01", new { version = 0 }, "type", "required");
        await AssertInvalid("PUT", $"{address}/S01", new { type = "HARD", version = 0 }, "isActive", "required");
        await AssertInvalid(
            "PUT", $"{address}/S01",
            new
            {
                type = "HARD",
                isActive = true,
                version = 0,
                parameters = new { slots = new[] { new { dayOfWeek = 7, session = "MORNING", period = 1 } } },
            },
            "parameters.slots", "unknown");
        await Send("PUT", $"{address}/S99", new { type = "HARD", isActive = true, version = 0 })
            .AssertProblemAsync(HttpStatusCode.NotFound, "school_rule_not_found");
        await Put($"{address}/S01", new { type = "HARD", isActive = true, version = 0, parameters = slots });
        await Send("PUT", $"{address}/S01", new { type = "HARD", isActive = false, version = 0, parameters = slots })
            .AssertProblemAsync(HttpStatusCode.Conflict, "changed_by_someone_else");
    }

    [Fact]
    public async Task A_new_semester_takes_over_the_rules()
    {
        var (year, semester, _) = await CreateCalendar();
        await Put(
            $"{Rules(semester)}/S04",
            new { type = "HARD", isActive = true, version = 0, parameters = new { maxLessonsPerDay = 5 } });

        var next = await CreateSemester(year, "HK2", "2027-01-18", "2027-05-31", semester);
        await Put($"{Rules(next.Id)}/S04", new { type = "HARD", isActive = true, version = 1, parameters = new { maxLessonsPerDay = 4 } });

        Assert.Equal(4, (await List<SchoolRuleDetails>(Rules(next.Id)))[3].Parameters!.MaxLessonsPerDay);
        Assert.Equal(5, (await List<SchoolRuleDetails>(Rules(semester)))[3].Parameters!.MaxLessonsPerDay);
    }

    [Fact]
    public async Task The_database_refuses_wrong_rules()
    {
        var (_, semester, _) = await CreateCalendar();
        await Put($"{Rules(semester)}/S06", new { type = "SOFT", weight = 10, isActive = true, version = 0 });
        await using var scope = Factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<SmartTimetableDbContext>().Database;

        Assert.Equal(
            "SOFT {}", await database.SqlQueryRaw<string>("SELECT rule_type || ' ' || rule_data AS Value FROM school_rules").SingleAsync());
        foreach (var statement in new[]
        {
            "UPDATE school_rules SET weight = 101",
            "UPDATE school_rules SET weight = NULL",
            "UPDATE school_rules SET rule_type = 'HARD'",
            """
            INSERT INTO school_rules (semester_id, rule_code, rule_type, data_schema_version, rule_data, weight,
                is_active, created_by, created_at, row_version)
            SELECT semester_id, rule_code, rule_type, 1, rule_data, 5, 1, created_by, created_at, 1 FROM school_rules
            """,
        })
        {
            await Assert.ThrowsAsync<SqliteException>(() => database.ExecuteSqlRawAsync(statement));
        }
    }

    private static string Rules(long semester) => $"/api/semesters/{semester}/school-rules";
}
