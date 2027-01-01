import { admin, AppHarness, manager } from '../../../../testing/app-harness';
import { startOfDay } from '../../shared/date-time';
import { AuditEntry, RecordNames } from './administration.api';
import { describeValues } from './audit-texts';

const entry: AuditEntry = {
  id: 1,
  occurredAt: '2027-01-01T02:05:00Z',
  actorUsername: 'giaovu',
  action: 'TEACHING_ASSIGNMENT_CHANGED',
  entityType: 'TeachingAssignment',
  entityId: 5,
  entityName: 'Toán 10A1 (Học kỳ I, 2026-2027)',
  oldValue: null,
  newValue: null,
  reason: null,
};
const names: RecordNames = {
  Teacher: { 1: 'GV01 Nguyễn An', 2: 'GV02 Lê Bình' },
  Subject: { 3: 'Toán', 4: 'Tin học' },
  Semester: { 7: 'Học kỳ I, 2026-2027' },
  TimeSlot: { 20: '1 MORNING 3' },
};
const assignment = {
  semesterId: 7,
  classId: 11,
  subjectId: 3,
  teacherId: 1,
  lessonsPerWeek: 4,
  doublePeriodCount: null,
  maxLessonsPerDay: 2,
  isActive: true,
};
const firstPage = '/api/audit-logs?page=1&pageSize=50';

describe('Audit values', () => {
  const describeChange = (
    entityType: string,
    before: unknown,
    after: unknown,
    action = entry.action,
  ) =>
    describeValues(
      {
        ...entry,
        action,
        entityType,
        oldValue: before === null ? null : JSON.stringify(before),
        newValue: after === null ? null : JSON.stringify(after),
      },
      names,
    );

  it('shows only what changed, with names instead of ids', () => {
    expect(
      describeChange('TeachingAssignment', assignment, {
        ...assignment,
        teacherId: 2,
        doublePeriodCount: 1,
        isActive: false,
      }),
    ).toEqual([
      'Giáo viên: GV01 Nguyễn An → GV02 Lê Bình',
      'Số cặp tiết đôi: trống → 1',
      'Trạng thái: Đang dùng → Ngưng dùng',
    ]);
  });

  it('leaves out empty values of a new record', () => {
    expect(describeChange('TeachingAssignment', null, assignment)).toEqual([
      'Giáo viên: GV01 Nguyễn An',
      'Số tiết mỗi tuần: 4',
      'Số tiết tối đa mỗi ngày: 2',
      'Trạng thái: Đang dùng',
    ]);
  });

  it('shows roles and single names', () => {
    expect(describeChange('User', ['TEACHER'], ['ACADEMIC_MANAGER', 'TEACHER'])).toEqual([
      'Vai trò: Giáo viên → Giáo vụ, Giáo viên',
    ]);
    expect(describeChange('RoomType', 'Máy', 'Phòng máy')).toEqual(['Tên: Máy → Phòng máy']);
  });

  it('says that a personal name changed without the name', () => {
    const teacher = { code: 'GV01', subjectId: 3, username: null, isActive: true };
    expect(
      describeChange(
        'Teacher',
        { ...teacher, nameChanged: false },
        { ...teacher, username: 'an', nameChanged: true },
      ),
    ).toEqual(['Họ và tên: đã sửa', 'Tên đăng nhập: trống → an']);
  });

  it('shows the sessions of a week that changed', () => {
    const monday = { dayOfWeek: 1, session: 'MORNING', periods: '07:00-07:45' };
    const tuesday = { ...monday, dayOfWeek: 2, session: 'AFTERNOON' };
    expect(
      describeChange(
        'Semester',
        [monday, tuesday],
        [{ ...monday, periods: '07:00-07:45, 07:50-08:35' }],
      ),
    ).toEqual([
      'Thứ Hai sáng: 07:00-07:45 → 07:00-07:45, 07:50-08:35',
      'Thứ Ba chiều: 07:00-07:45 → trống',
    ]);
  });

  it('shows a new semester with its week', () => {
    const lines = describeChange('Semester', null, {
      schoolYear: '2026-2027',
      semester: {
        name: 'Học kỳ II',
        startDate: '2027-01-18',
        endDate: '2027-05-31',
        classesHaveFixedRoom: null,
        timetableVisibility: 'SCHOOL',
      },
      week: [{ dayOfWeek: 1, session: 'MORNING', periods: '07:00-07:45' }],
      copiedFromSemesterId: 7,
    });

    expect(lines).toContain('Ngày bắt đầu: 18/01/2027');
    expect(lines).toContain('Thứ Hai sáng: 07:00-07:45');
    expect(lines).toContain('Chép cài đặt từ: Học kỳ I, 2026-2027');
    expect(lines.join()).not.toContain('trống');
  });

  it('shows the parameters of a rule', () => {
    const slot = { dayOfWeek: 1, session: 'MORNING', period: 5 };
    const rule = { semesterId: 7, code: 'S02', type: 'HARD', weight: null, isActive: true };
    expect(
      describeChange(
        'SchoolRule',
        {
          ...rule,
          parameters: JSON.stringify({ subjectSlots: [{ subjectId: 3, slots: [slot] }] }),
        },
        { ...rule, type: 'SOFT', weight: 60, parameters: JSON.stringify({ subjectIds: [3, 4] }) },
      ),
    ).toEqual([
      'Mức độ: Bắt buộc → Ưu tiên',
      'Trọng số: trống → 60',
      'Toán: Thứ Hai sáng, tiết 5 → trống',
      'Các môn: trống → Toán, Tin học',
    ]);
  });

  it('shows pinned periods, also when a period no longer exists', () => {
    expect(describeChange('TeachingAssignment', { timeSlotId: 20, roomId: null }, null)).toEqual([
      'Tiết: Thứ Hai sáng, tiết 3',
    ]);
    expect(describeChange('TeachingAssignment', null, { timeSlotId: 99, roomId: 8 })).toEqual([
      'Tiết: Tiết đã bị bỏ khỏi khung tiết học',
      'Phòng: số 8',
    ]);
  });
});

describe('Audit log', () => {
  let app: AppHarness;

  beforeEach(() => (app = new AppHarness()));
  afterEach(() => app.api.verify());

  /** The page takes one search at a time. */
  const idle = () =>
    app.until(() => expect(app.page.querySelector('button[type=submit]:disabled')).toBeNull());

  it('shows who did what, and hides long details', async () => {
    await app.openAs(manager, '/audit-logs');
    await app.answer(firstPage, {
      items: [
        { ...entry, newValue: JSON.stringify(assignment) },
        { ...entry, id: 2, action: 'LOGIN_FAILED', actorUsername: null, entityName: 'gv01' },
      ],
      total: 2,
      names,
    });
    await app.shows('2 thao tác');

    expect(app.page.querySelector('tbody')!.textContent).toContain('Toán 10A1');
    expect(app.page.querySelectorAll('details')).toHaveLength(1);
    await app.shows('Không xác định');
  });

  it('filters by action and whole days, and keeps the filter while turning pages', async () => {
    await app.openAs(manager, '/audit-logs');
    await app.answer(firstPage, { items: [entry], total: 60, names });
    await app.shows('1–50 trong 60 thao tác');
    await idle();
    app.fill({ action: 'LESSON_PINNED', from: '2027-01-30', to: '2027-01-31' });
    const query = `action=LESSON_PINNED&from=${startOfDay('2027-01-30')}&until=${startOfDay('2027-02-01')}`;
    await app.answer(`/api/audit-logs?${query}&page=1&pageSize=50`, {
      items: [entry],
      total: 70,
      names,
    });
    await app.shows('1–50 trong 70');

    await idle();
    app.press('Trang sau');
    await app.answer(`/api/audit-logs?${query}&page=2&pageSize=50`, {
      items: [],
      total: 50,
      names,
    });
    await app.shows('Không có thao tác nào phù hợp.');
  });

  it('is closed to administrators', async () => {
    await app.openAs(admin, '/audit-logs');
    await app.until(() => expect(app.router.url).not.toBe('/audit-logs'));
  });
});
