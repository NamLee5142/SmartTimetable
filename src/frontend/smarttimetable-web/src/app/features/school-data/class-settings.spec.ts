import { AppHarness, manager } from '../../../../testing/app-harness';
import { SavedSession, Semester } from '../school-calendar/school-calendar.api';
import { ClassSettings, Room, Teacher } from './school-data.api';

const session = (id: number, dayOfWeek: number, code: SavedSession['session']): SavedSession => ({
  id,
  dayOfWeek,
  session: code,
  periods: [{ id: id + 100, index: 1, start: '07:00:00', end: '07:45:00' }],
});
const semester: Semester = {
  id: 7,
  name: 'Học kỳ I',
  startDate: '2026-09-05',
  endDate: '2027-01-17',
  schoolYearId: 5,
  classesHaveFixedRoom: true,
  timetableVisibility: 'SCHOOL',
  sessions: [session(21, 1, 'MORNING'), session(22, 2, 'MORNING'), session(23, 3, 'AFTERNOON')],
  version: 1,
};

const teacher = (id: number, fullName: string, isActive = true): Teacher => ({
  id,
  code: `GV${id}`,
  fullName,
  subjectId: 1,
  username: null,
  isActive,
  version: 1,
});
const teachers = [
  teacher(1, 'An'),
  teacher(2, 'Bình'),
  teacher(3, 'Chi'),
  teacher(4, 'Dũng', false),
];
const rooms: Room[] = [
  { id: 4, code: 'P101', name: 'Phòng 101', roomTypeId: null, isActive: true },
];

const ready: ClassSettings = {
  classId: 11,
  name: '10A1',
  grade: 10,
  isActive: true,
  homeroomTeacherId: 1,
  homeRoomId: 4,
  allowedSessionIds: [21, 23],
  version: 2,
};
const fresh: ClassSettings = {
  ...ready,
  classId: 12,
  name: '10A2',
  homeroomTeacherId: null,
  homeRoomId: null,
  allowedSessionIds: [],
  version: 0,
};

describe('Class settings', () => {
  let app: AppHarness;

  beforeEach(() => (app = new AppHarness()));

  afterEach(() => app.api.verify());

  async function answerAll(classes: ClassSettings[], values: Partial<Semester> = {}) {
    await app.answer('/api/semesters/7', { ...semester, ...values });
    await app.answer('/api/semesters/7/classes', classes);
    await app.answer('/api/teachers', teachers);
    await app.answer('/api/rooms', rooms);
  }

  async function open(classes: ClassSettings[], values?: Partial<Semester>): Promise<void> {
    await app.openAs(manager, '/semesters/7/classes');
    await answerAll(classes, values);
    await app.shows('Cài đặt lớp, Học kỳ I');
  }

  const options = (id: string) =>
    [...app.field<HTMLSelectElement>(id).options].map((option) => option.text.trim());

  const checked = () =>
    [...app.page.querySelectorAll<HTMLInputElement>('dialog input[type="checkbox"]')].map(
      (box) => box.checked,
    );

  async function choose(id: string, value: string): Promise<void> {
    app.field<HTMLSelectElement>(id).value = value;
    app.field(id).dispatchEvent(new Event('change'));
    await app.shows('Giáo viên chủ nhiệm');
  }

  it('summarizes the settings', async () => {
    await open([ready, fresh]);

    await app.shows('Sáng: Hai. Chiều: Tư.');
    await app.shows('P101');
    await app.shows('Chưa chọn');
  });

  it('starts a new class with the sessions of its grade', async () => {
    await open([ready, fresh]);

    app.press('Cài đặt lớp 10A2');
    // An has a class already, and Dũng has left
    expect(options('homeroomTeacherId')).toEqual(['Chưa chọn', 'Bình (GV2)', 'Chi (GV3)']);
    expect(checked()).toEqual([true, false, true]);
    app.page.querySelectorAll<HTMLInputElement>('dialog input[type="checkbox"]')[1].click();
    app.fill({ homeroomTeacherId: '2' });

    expect(await app.answer('/api/semesters/7/classes/12', null, 204)).toEqual({
      homeroomTeacherId: 2,
      homeRoomId: null,
      allowedSessionIds: [21, 23, 22],
      version: 0,
    });
    await answerAll([ready, fresh]);
    await app.shows('Đã lưu lớp 10A2.');
  });

  it('tells that activities move to a new homeroom teacher', async () => {
    await open([ready]);
    app.press('Cài đặt lớp 10A1');
    expect(app.field<HTMLSelectElement>('homeroomTeacherId').value).toBe('1');
    expect(app.page.textContent).not.toContain('tự chuyển');

    await choose('homeroomTeacherId', '3');
    await app.shows('do An phụ trách sẽ tự chuyển sang giáo viên mới');

    await choose('homeroomTeacherId', '');
    expect(app.page.textContent).not.toContain('tự chuyển');
  });

  it('tells that all activities move when there was no homeroom teacher', async () => {
    await open([{ ...fresh, version: 1 }]);
    app.press('Cài đặt lớp 10A2');

    await choose('homeroomTeacherId', '2');

    await app.shows('Mọi phân công hoạt động của lớp');
  });

  it('sends the new version when a class is saved twice', async () => {
    await open([ready]);

    for (const version of [2, 3]) {
      app.press('Cài đặt lớp 10A1');
      app.fill({ homeRoomId: version === 2 ? '' : '4' });
      expect(await app.answer('/api/semesters/7/classes/11', null, 204)).toMatchObject({ version });
      expect(app.page.querySelector('dialog')).not.toBeNull();
      await answerAll([{ ...ready, version: version + 1 }]);
      await app.shows('Đã lưu lớp 10A1.');
    }
  });

  it('keeps a room that is not shown', async () => {
    await open([ready], { classesHaveFixedRoom: false });
    app.press('Cài đặt lớp 10A1');
    expect(app.field('homeRoomId')).toBeNull();

    app.fill({ homeroomTeacherId: '1' });
    expect(await app.answer('/api/semesters/7/classes/11', null, 204)).toMatchObject({
      homeRoomId: 4,
      version: 2,
    });
    await answerAll([ready]);
  });

  it('points to what has to be set up first', async () => {
    await open([], { sessions: [], classesHaveFixedRoom: null });

    await app.shows('Học kỳ chưa có khung tiết học.');
    await app.shows('Học kỳ chưa chọn các lớp có phòng cố định hay không.');
    await app.shows('Năm học này chưa có lớp nào.');
  });
});
