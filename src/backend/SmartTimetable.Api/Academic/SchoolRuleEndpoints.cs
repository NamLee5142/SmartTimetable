using SmartTimetable.Api.Authentication;
using SmartTimetable.Api.Authorization;
using SmartTimetable.Api.Errors;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Academic;

namespace SmartTimetable.Api.Academic;

/// <param name="Version">0 while the school has not set up the rule. Type and parameters are empty then.</param>
public sealed record SchoolRuleDetails(
    string Code,
    RuleParameterKind ParameterKind,
    IReadOnlyList<RuleType> AllowedTypes,
    RuleType? Type,
    int? Weight,
    bool IsActive,
    RuleParameters? Parameters,
    int Version);

public sealed record SchoolRuleRequest(
    RuleType? Type, int? Weight, RuleParameters? Parameters, bool? IsActive, int Version);

public static class SchoolRuleEndpoints
{
    public static void MapSchoolRules(this IEndpointRouteBuilder api)
    {
        var rules = api.MapGroup("/semesters/{id:long}/school-rules");
        rules.MapGet("", ListAsync).RequirePermission(PermissionCodes.AcademicRead);
        rules.MapPut("/{code}", SaveAsync).RequirePermission(PermissionCodes.AcademicManage);
    }

    private static async Task<IResult> ListAsync(
        long id, SchoolRuleService rules, CancellationToken cancellationToken) =>
        await rules.ListAsync(id, cancellationToken) is { } rows
            ? Results.Ok(rows.Select(Describe))
            : ApiErrors.Problem(StatusCodes.Status404NotFound, "semester_not_found");

    private static async Task<IResult> SaveAsync(
        long id,
        string code,
        SchoolRuleRequest request,
        HttpContext http,
        SchoolRuleService rules,
        CancellationToken cancellationToken) =>
        ApiErrors.Validate(
            ("type", request.Type is null ? "required" : null),
            ("isActive", request.IsActive is null ? "required" : null))
        ?? Answers.Saved(id, await rules.SaveAsync(
            http.SessionUser().Id,
            id,
            code,
            request.Version,
            new SchoolRuleValues(
                request.Type!.Value,
                request.Weight,
                request.IsActive!.Value,
                request.Parameters ?? new RuleParameters()),
            cancellationToken));

    private static SchoolRuleDetails Describe(SchoolRuleRow row) => new(
        row.Definition.Code,
        row.Definition.Parameter,
        row.Definition.AllowedTypes,
        row.Values?.Type,
        row.Values?.Weight,
        row.Values?.IsActive ?? false,
        row.Values?.Parameters,
        row.Version);
}
