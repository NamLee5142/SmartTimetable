using SmartTimetable.Domain.Academic;
using SmartTimetable.Scheduling.Input;

namespace SmartTimetable.SchedulingTests.Data;

/// <summary>
/// Creates an imaginary high school. The same class count and seed always give the same school.
/// The numbers are test assumptions, not rules of the product.
/// </summary>
internal static class SchoolGenerator
{
    public const int DaysPerWeek = 5;
    public const int PeriodsPerSession = 5;

    /// <summary>Leaves room for the two homeroom activities below a load of 17 lessons.</summary>
    private const int TargetTeacherLoad = 15;

    /// <summary>Special rooms are planned to be at most this full.</summary>
    private const double SpecialRoomUse = 0.8;

    private const long ComputerRoomType = 1;
    private const long FlagCeremony = 1;
    private const long ClassMeeting = 2;

    private static readonly Course[] CommonCourses =
    [
        new(10, "Ngữ văn", 3, RoomNeed.Standard, DoublePeriods: 1),
        new(11, "Toán", 3, RoomNeed.Standard, DoublePeriods: 1),
        new(12, "Tiếng Anh", 3, RoomNeed.Standard),
        new(13, "Lịch sử", 1, RoomNeed.Standard),
        new(14, "Giáo dục thể chất", 2, RoomNeed.None),
        new(15, "Giáo dục quốc phòng", 1, RoomNeed.None),
        new(16, "Tin học", 2, RoomNeed.Special),
    ];

    private static readonly Course[] ScienceCourses =
    [
        new(20, "Vật lí", 2, RoomNeed.Standard),
        new(21, "Hóa học", 2, RoomNeed.Standard),
        new(22, "Sinh học", 2, RoomNeed.Standard),
    ];

    private static readonly Course[] SocialCourses =
    [
        new(30, "Địa lí", 2, RoomNeed.Standard),
        new(31, "Giáo dục kinh tế và pháp luật", 2, RoomNeed.Standard),
        new(32, "Công nghệ", 2, RoomNeed.Standard),
    ];

    public static SchedulingInput Create(int classCount, int seed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(classCount, 2);

        var random = new Random(seed);
        var slots = CreateSlots();
        var teachers = new List<TeacherInput>();
        var lessons = AssignTeachers(classCount, random, teachers);
        var homeroomTeachers = ChooseHomeroomTeachers(classCount, lessons);
        var classes = CreateClasses(classCount, homeroomTeachers);

        var assignments = new List<AssignmentInput>();
        var pinned = new List<PinnedLessonInput>();
        foreach (var item in classes)
        {
            var session = item.AllowedSessions[0].Session;
            AddPinnedActivity(item, FlagCeremony, new DaySession(1, session), period: 1);
            AddPinnedActivity(item, ClassMeeting, new DaySession(DaysPerWeek, session), PeriodsPerSession);

            foreach (var lesson in lessons.Where(lesson => lesson.ClassId == item.Id))
            {
                assignments.Add(new AssignmentInput(
                    assignments.Count + 1,
                    item.Id,
                    lesson.Course.Id,
                    lesson.TeacherId,
                    lesson.Course.LessonsPerWeek,
                    lesson.Course.DoublePeriods,
                    MaxLessonsPerDay: lesson.Course.DoublePeriods is null ? 1 : 2));
            }
        }

        return new SchedulingInput(
            ClassesHaveFixedRooms: true,
            slots,
            CreateRooms(classCount),
            CreateSubjects(),
            teachers,
            classes,
            assignments,
            pinned);

        void AddPinnedActivity(ClassInput item, long subjectId, DaySession daySession, int period)
        {
            var assignmentId = assignments.Count + 1;
            assignments.Add(new AssignmentInput(
                assignmentId, item.Id, subjectId, item.HomeroomTeacherId, 1, null, null));
            var slot = slots.Single(slot => slot.DaySession == daySession && slot.PeriodIndex == period);
            pinned.Add(new PinnedLessonInput(assignmentId, slot.Id, RoomId: null));
        }
    }

    private static List<SlotInput> CreateSlots()
    {
        var slots = new List<SlotInput>();
        for (var day = 1; day <= DaysPerWeek; day++)
        {
            foreach (var session in Enum.GetValues<Session>())
            {
                for (var period = 1; period <= PeriodsPerSession; period++)
                {
                    slots.Add(new SlotInput(slots.Count + 1, new DaySession(day, session), period));
                }
            }
        }

        return slots;
    }

    private static List<SubjectInput> CreateSubjects() =>
    [
        new(FlagCeremony, "Chào cờ", SubjectKind.Activity, RoomNeed.None, null),
        new(ClassMeeting, "Sinh hoạt lớp", SubjectKind.Activity, RoomNeed.Standard, null),
        .. CommonCourses.Concat(ScienceCourses).Concat(SocialCourses).Select(course => new SubjectInput(
            course.Id,
            course.Name,
            SubjectKind.Academic,
            course.RoomNeed,
            course.RoomNeed == RoomNeed.Special ? ComputerRoomType : null)),
    ];

    /// <summary>Gives every class its courses and spreads each course evenly over enough teachers.</summary>
    private static List<Lesson> AssignTeachers(int classCount, Random random, List<TeacherInput> teachers)
    {
        var lessons = new List<Lesson>();
        foreach (var course in CommonCourses.Concat(ScienceCourses).Concat(SocialCourses))
        {
            var classIds = Enumerable.Range(1, classCount)
                .Where(classId => CoursesOf(classId).Contains(course))
                .Select(classId => (long)classId)
                .ToArray();
            random.Shuffle(classIds);

            var teacherCount = Math.Max(
                1, (int)Math.Ceiling(classIds.Length * course.LessonsPerWeek / (double)TargetTeacherLoad));
            var firstId = teachers.Count + 1;
            for (var number = 1; number <= teacherCount; number++)
            {
                teachers.Add(new TeacherInput(teachers.Count + 1, $"GV {course.Name} {number}", course.Id));
            }

            for (var index = 0; index < classIds.Length; index++)
            {
                lessons.Add(new Lesson(classIds[index], course, firstId + (index % teacherCount)));
            }
        }

        return lessons;
    }

    private static IEnumerable<Course> CoursesOf(int classId) =>
        CommonCourses.Concat(classId % 4 < 2 ? ScienceCourses : SocialCourses);

    /// <summary>Finds a different teacher for every class among the teachers of that class.</summary>
    private static Dictionary<long, long> ChooseHomeroomTeachers(int classCount, List<Lesson> lessons)
    {
        var teachersOfClass = lessons.ToLookup(lesson => lesson.ClassId, lesson => lesson.TeacherId);
        var classOfTeacher = new Dictionary<long, long>();
        for (var classId = 1L; classId <= classCount; classId++)
        {
            if (!TryPlace(classId, []))
            {
                throw new InvalidOperationException($"No homeroom teacher is left for class {classId}.");
            }
        }

        return classOfTeacher.ToDictionary(pair => pair.Value, pair => pair.Key);

        bool TryPlace(long classId, HashSet<long> visited)
        {
            foreach (var teacherId in teachersOfClass[classId])
            {
                if (visited.Add(teacherId)
                    && (!classOfTeacher.TryGetValue(teacherId, out var other) || TryPlace(other, visited)))
                {
                    classOfTeacher[teacherId] = classId;
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Odd classes study in the morning, even classes in the afternoon; each pair shares a room.</summary>
    private static List<ClassInput> CreateClasses(int classCount, Dictionary<long, long> homeroomTeachers) =>
        Enumerable.Range(1, classCount)
            .Select(id => new ClassInput(
                id,
                $"{10 + (id % 3)}A{id}",
                homeroomTeachers[id],
                HomeRoomId: (id + 1) / 2,
                [
                    .. Enumerable.Range(1, DaysPerWeek).Select(day =>
                        new DaySession(day, id % 2 == 1 ? Session.Morning : Session.Afternoon)),
                ]))
            .ToList();

    private static List<RoomInput> CreateRooms(int classCount)
    {
        var standardRooms = (classCount + 1) / 2;
        var specialLessons = standardRooms * CommonCourses
            .Where(course => course.RoomNeed == RoomNeed.Special)
            .Sum(course => course.LessonsPerWeek);
        var specialRooms = (int)Math.Ceiling(
            specialLessons / (DaysPerWeek * PeriodsPerSession * SpecialRoomUse));

        return
        [
            .. Enumerable.Range(1, standardRooms).Select(id => new RoomInput(id, $"P{id:00}", null)),
            .. Enumerable.Range(1, specialRooms).Select(number =>
                new RoomInput(standardRooms + number, $"Phòng máy {number}", ComputerRoomType)),
        ];
    }

    private sealed record Course(
        long Id,
        string Name,
        int LessonsPerWeek,
        RoomNeed RoomNeed,
        int? DoublePeriods = null);

    private sealed record Lesson(long ClassId, Course Course, long TeacherId);
}
