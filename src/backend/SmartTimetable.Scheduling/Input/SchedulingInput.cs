using SmartTimetable.Domain.Academic;

namespace SmartTimetable.Scheduling.Input;

/// <summary>Everything one scheduling run needs. It never refers to data outside itself.</summary>
public sealed record SchedulingInput(
    bool ClassesHaveFixedRooms,
    IReadOnlyList<SlotInput> Slots,
    IReadOnlyList<RoomInput> Rooms,
    IReadOnlyList<SubjectInput> Subjects,
    IReadOnlyList<TeacherInput> Teachers,
    IReadOnlyList<ClassInput> Classes,
    IReadOnlyList<AssignmentInput> Assignments,
    IReadOnlyList<PinnedLessonInput> PinnedLessons);

/// <param name="DayOfWeek">1 is Monday, 7 is Sunday.</param>
public readonly record struct DaySession(int DayOfWeek, Session Session);

public sealed record SlotInput(long Id, DaySession DaySession, int PeriodIndex);

/// <param name="RoomTypeId">Empty for a standard classroom.</param>
public sealed record RoomInput(long Id, string Name, long? RoomTypeId);

/// <param name="RoomTypeId">Set only when <paramref name="RoomNeed"/> is special.</param>
public sealed record SubjectInput(long Id, string Name, SubjectKind Kind, RoomNeed RoomNeed, long? RoomTypeId);

/// <param name="SubjectId">The only academic subject this teacher teaches.</param>
public sealed record TeacherInput(long Id, string Name, long SubjectId);

public sealed record ClassInput(
    long Id,
    string Name,
    long HomeroomTeacherId,
    long? HomeRoomId,
    IReadOnlyList<DaySession> AllowedSessions);

/// <param name="DoublePeriodCount">Required pairs of consecutive lessons. Empty means no rule.</param>
/// <param name="MaxLessonsPerDay">Empty means no rule.</param>
public sealed record AssignmentInput(
    long Id,
    long ClassId,
    long SubjectId,
    long TeacherId,
    int LessonsPerWeek,
    int? DoublePeriodCount,
    int? MaxLessonsPerDay);

public sealed record PinnedLessonInput(long AssignmentId, long SlotId, long? RoomId);
