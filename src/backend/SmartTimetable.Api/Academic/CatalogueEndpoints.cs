using SmartTimetable.Api.Authentication;
using SmartTimetable.Api.Authorization;
using SmartTimetable.Api.Errors;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Identity;
using SmartTimetable.Infrastructure.Academic;

namespace SmartTimetable.Api.Academic;

public sealed record CreatedRecord(long Id);

public sealed record RoomTypeDetails(long Id, string Name);

public sealed record RoomTypeRequest(string? Name);

public sealed record RoomDetails(long Id, string Code, string Name, long? RoomTypeId, bool IsActive);

public sealed record RoomRequest(string? Code, string? Name, long? RoomTypeId, bool IsActive = true);

public sealed record SubjectDetails(
    long Id, string Code, string Name, SubjectKind Kind, RoomNeed RoomNeed, long? RoomTypeId, bool IsActive);

public sealed record SubjectRequest(
    string? Code, string? Name, SubjectKind? Kind, RoomNeed? RoomNeed, long? RoomTypeId, bool IsActive = true);

/// <summary>
/// Room types, rooms and subjects. A school has few of them, so the lists are complete and also contain
/// what is no longer in use.
/// </summary>
public static class CatalogueEndpoints
{
    public static void MapCatalogue(this IEndpointRouteBuilder api)
    {
        var types = api.MapGroup("/room-types");
        types.MapGet("", async (CatalogueService catalogue, CancellationToken cancellationToken) =>
            (await catalogue.ListRoomTypesAsync(cancellationToken))
                .Select(type => new RoomTypeDetails(type.Id, type.Name)))
            .RequirePermission(PermissionCodes.AcademicRead);
        types.MapPost("", (
            RoomTypeRequest request, HttpContext http, CatalogueService catalogue, CancellationToken cancellationToken) =>
            SaveRoomTypeAsync(null, request, http, catalogue, cancellationToken))
            .RequirePermission(PermissionCodes.AcademicManage);
        types.MapPut("/{id:long}", (
            long id,
            RoomTypeRequest request,
            HttpContext http,
            CatalogueService catalogue,
            CancellationToken cancellationToken) =>
            SaveRoomTypeAsync(id, request, http, catalogue, cancellationToken))
            .RequirePermission(PermissionCodes.AcademicManage);

        var rooms = api.MapGroup("/rooms");
        rooms.MapGet("", async (CatalogueService catalogue, CancellationToken cancellationToken) =>
            (await catalogue.ListRoomsAsync(cancellationToken))
                .Select(room => new RoomDetails(room.Id, room.Code, room.Name, room.RoomTypeId, room.IsActive)))
            .RequirePermission(PermissionCodes.AcademicRead);
        rooms.MapPost("", (
            RoomRequest request, HttpContext http, CatalogueService catalogue, CancellationToken cancellationToken) =>
            SaveRoomAsync(null, request, http, catalogue, cancellationToken))
            .RequirePermission(PermissionCodes.AcademicManage);
        rooms.MapPut("/{id:long}", (
            long id,
            RoomRequest request,
            HttpContext http,
            CatalogueService catalogue,
            CancellationToken cancellationToken) =>
            SaveRoomAsync(id, request, http, catalogue, cancellationToken))
            .RequirePermission(PermissionCodes.AcademicManage);

        var subjects = api.MapGroup("/subjects");
        subjects.MapGet("", async (CatalogueService catalogue, CancellationToken cancellationToken) =>
            (await catalogue.ListSubjectsAsync(cancellationToken))
                .Select(subject => new SubjectDetails(
                    subject.Id,
                    subject.Code,
                    subject.Name,
                    subject.Kind,
                    subject.RoomNeed,
                    subject.RoomTypeId,
                    subject.IsActive)))
            .RequirePermission(PermissionCodes.AcademicRead);
        subjects.MapPost("", (
            SubjectRequest request, HttpContext http, CatalogueService catalogue, CancellationToken cancellationToken) =>
            SaveSubjectAsync(null, request, http, catalogue, cancellationToken))
            .RequirePermission(PermissionCodes.AcademicManage);
        subjects.MapPut("/{id:long}", (
            long id,
            SubjectRequest request,
            HttpContext http,
            CatalogueService catalogue,
            CancellationToken cancellationToken) =>
            SaveSubjectAsync(id, request, http, catalogue, cancellationToken))
            .RequirePermission(PermissionCodes.AcademicManage);
    }

    private static async Task<IResult> SaveRoomTypeAsync(
        long? id,
        RoomTypeRequest request,
        HttpContext http,
        CatalogueService catalogue,
        CancellationToken cancellationToken) =>
        ApiErrors.Validate(("name", SchoolDataRules.CheckName(request.Name)))
        ?? Answers.Saved(id, await catalogue.SaveRoomTypeAsync(
            http.SessionUser().Id, id, request.Name!.Trim(), cancellationToken));

    private static async Task<IResult> SaveRoomAsync(
        long? id,
        RoomRequest request,
        HttpContext http,
        CatalogueService catalogue,
        CancellationToken cancellationToken) =>
        ApiErrors.Validate(
            ("code", SchoolDataRules.CheckCode(request.Code)),
            ("name", SchoolDataRules.CheckName(request.Name)))
        ?? Answers.Saved(id, await catalogue.SaveRoomAsync(
            http.SessionUser().Id,
            id,
            new RoomValues(
                SchoolDataRules.NormalizeCode(request.Code!),
                request.Name!.Trim(),
                request.RoomTypeId,
                request.IsActive),
            cancellationToken));

    private static async Task<IResult> SaveSubjectAsync(
        long? id,
        SubjectRequest request,
        HttpContext http,
        CatalogueService catalogue,
        CancellationToken cancellationToken) =>
        ApiErrors.Validate(
            ("code", SchoolDataRules.CheckCode(request.Code)),
            ("name", SchoolDataRules.CheckName(request.Name)),
            ("kind", request.Kind is null ? "required" : null),
            ("roomNeed", request.RoomNeed is null ? "required" : null),
            ("roomTypeId", SchoolDataRules.CheckRoomType(request.RoomNeed, request.RoomTypeId)))
        ?? Answers.Saved(id, await catalogue.SaveSubjectAsync(
            http.SessionUser().Id,
            id,
            new SubjectValues(
                SchoolDataRules.NormalizeCode(request.Code!),
                request.Name!.Trim(),
                request.Kind!.Value,
                request.RoomNeed!.Value,
                request.RoomTypeId,
                request.IsActive),
            cancellationToken));
}
