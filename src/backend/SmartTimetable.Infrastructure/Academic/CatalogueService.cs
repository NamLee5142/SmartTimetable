using Microsoft.EntityFrameworkCore;
using SmartTimetable.Domain.Academic;
using SmartTimetable.Domain.Auditing;
using SmartTimetable.Infrastructure.Audit;
using SmartTimetable.Infrastructure.Changes;
using SmartTimetable.Infrastructure.Persistence;

namespace SmartTimetable.Infrastructure.Academic;

public sealed record RoomValues(string Code, string Name, long? RoomTypeId, bool IsActive);

public sealed record SubjectValues(
    string Code, string Name, SubjectKind Kind, RoomNeed RoomNeed, long? RoomTypeId, bool IsActive);

/// <summary>Room types, rooms and subjects. Callers check the input first.</summary>
public sealed class CatalogueService(SmartTimetableDbContext context, AuditTrail audit)
{
    public Task<List<RoomType>> ListRoomTypesAsync(CancellationToken cancellationToken) =>
        context.RoomTypes.AsNoTracking().OrderBy(type => type.Id).ToListAsync(cancellationToken);

    public Task<List<Room>> ListRoomsAsync(CancellationToken cancellationToken) =>
        context.Rooms.AsNoTracking().OrderBy(room => room.Code).ToListAsync(cancellationToken);

    public Task<List<Subject>> ListSubjectsAsync(CancellationToken cancellationToken) =>
        context.Subjects.AsNoTracking().OrderBy(subject => subject.Code).ToListAsync(cancellationToken);

    /// <param name="typeId">Empty to create a new room type.</param>
    public async Task<ChangeResult> SaveRoomTypeAsync(
        long actorId, long? typeId, string name, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var types = await context.RoomTypes.ToListAsync(cancellationToken);
        var type = types.SingleOrDefault(item => item.Id == typeId);
        if (typeId is not null && type is null)
        {
            return ChangeResult.NotFound("room_type_not_found");
        }

        if (types.Any(item => item != type && string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return ChangeResult.Conflict("name_taken");
        }

        var before = type?.Name;
        if (type is null)
        {
            type = new RoomType { Name = name };
            context.RoomTypes.Add(type);
        }

        type.Name = name;
        await context.SaveChangesAsync(cancellationToken);
        if (before != name)
        {
            audit.Add(
                before is null ? AuditActions.RoomTypeCreated : AuditActions.RoomTypeChanged,
                actorId, nameof(RoomType), type.Id, before, name);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(type.Id);
    }

    /// <param name="roomId">Empty to create a new room.</param>
    public async Task<ChangeResult> SaveRoomAsync(
        long actorId, long? roomId, RoomValues values, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var room = await context.Rooms.SingleOrDefaultAsync(item => item.Id == roomId, cancellationToken);
        if (roomId is not null && room is null)
        {
            return ChangeResult.NotFound("room_not_found");
        }

        if (await context.Rooms.AnyAsync(
            item => item.Id != roomId && item.Code == values.Code, cancellationToken))
        {
            return ChangeResult.Conflict("code_taken");
        }

        if (!await RoomTypeExistsAsync(values.RoomTypeId, cancellationToken))
        {
            return ChangeResult.Invalid("roomTypeId", "unknown");
        }

        var before = room is null ? null : new RoomValues(room.Code, room.Name, room.RoomTypeId, room.IsActive);
        if (room is null)
        {
            room = new Room { Code = values.Code, Name = values.Name };
            context.Rooms.Add(room);
        }

        room.Code = values.Code;
        room.Name = values.Name;
        room.RoomTypeId = values.RoomTypeId;
        room.IsActive = values.IsActive;
        await context.SaveChangesAsync(cancellationToken);
        if (before != values)
        {
            audit.Add(
                before is null ? AuditActions.RoomCreated : AuditActions.RoomChanged,
                actorId, nameof(Room), room.Id, before, values);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(room.Id);
    }

    /// <param name="subjectId">Empty to create a new subject.</param>
    public async Task<ChangeResult> SaveSubjectAsync(
        long actorId, long? subjectId, SubjectValues values, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var subject = await context.Subjects.SingleOrDefaultAsync(item => item.Id == subjectId, cancellationToken);
        if (subjectId is not null && subject is null)
        {
            return ChangeResult.NotFound("subject_not_found");
        }

        if (subject is not null && subject.Kind != values.Kind)
        {
            return ChangeResult.Invalid("kind", "cannot_change");
        }

        if (await context.Subjects.AnyAsync(
            item => item.Id != subjectId && item.Code == values.Code, cancellationToken))
        {
            return ChangeResult.Conflict("code_taken");
        }

        if (!await RoomTypeExistsAsync(values.RoomTypeId, cancellationToken))
        {
            return ChangeResult.Invalid("roomTypeId", "unknown");
        }

        var before = subject is null
            ? null
            : new SubjectValues(
                subject.Code, subject.Name, subject.Kind, subject.RoomNeed, subject.RoomTypeId, subject.IsActive);
        if (subject is null)
        {
            subject = new Subject
            {
                Code = values.Code,
                Name = values.Name,
                Kind = values.Kind,
                RoomNeed = values.RoomNeed,
            };
            context.Subjects.Add(subject);
        }

        subject.Code = values.Code;
        subject.Name = values.Name;
        subject.RoomNeed = values.RoomNeed;
        subject.RoomTypeId = values.RoomTypeId;
        subject.IsActive = values.IsActive;
        await context.SaveChangesAsync(cancellationToken);
        if (before != values)
        {
            audit.Add(
                before is null ? AuditActions.SubjectCreated : AuditActions.SubjectChanged,
                actorId, nameof(Subject), subject.Id, before, values);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ChangeResult.Done(subject.Id);
    }

    private async Task<bool> RoomTypeExistsAsync(long? typeId, CancellationToken cancellationToken) =>
        typeId is null || await context.RoomTypes.AnyAsync(type => type.Id == typeId, cancellationToken);
}
