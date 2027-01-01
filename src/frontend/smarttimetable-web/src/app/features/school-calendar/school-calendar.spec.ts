import { AppHarness, manager } from '../../../../testing/app-harness';
import { SchoolYear, Semester } from './school-calendar.api';

const year: SchoolYear = {
  id: 5,
  name: '2026-2027',
  startDate: '2026-09-05',
  endDate: '2027-05-31',
  isActive: true,
  semesters: [{ id: 7, name: 'Học kỳ I', startDate: '2026-09-05', endDate: '2027-01-17' }],
};

const semester: Semester = {
  ...year.semesters[0],
  schoolYearId: 5,
  classesHaveFixedRoom: null,
  timetableVisibility: 'SCHOOL',
  sessions: [
    {
      id: 1,
      dayOfWeek: 1,
      session: 'MORNING',
      periods: [{ id: 31, index: 1, start: '07:00:00', end: '07:45:00' }],
    },
  ],
  version: 3,
};

describe('School calendar', () => {
  let app: AppHarness;

  beforeEach(() => (app = new AppHarness()));

  afterEach(() => {
    app.api.verify();
    vi.restoreAllMocks();
  });

  async function openSemester(): Promise<void> {
    await app.openAs(manager, '/semesters/7');
    await app.answer('/api/semesters/7', semester);
    await app.shows('Khung tiết học trong tuần');
  }

  /** Both forms wait for the new version after one of them was saved. */
  const unlocked = () =>
    app.until(() => expect(app.page.querySelector('button.primary[disabled]')).toBeNull());

  const time = (label: string) =>
    app.page.querySelector<HTMLInputElement>(`input[aria-label="${label}"]`)!;

  function type(label: string, value: string): void {
    time(label).value = value;
    time(label).dispatchEvent(new Event('change'));
  }

  it('lists years with their semesters', async () => {
    await app.openAs(manager, '/school-years');
    await app.answer('/api/school-years', [year]);

    await app.shows('05/09/2026 – 31/05/2027 (dự kiến)');
    await app.shows('Học kỳ I');
  });

  it('keeps people without permission away', async () => {
    await app.openAs({ ...manager, permissions: [] }, '/school-years');

    await app.shows('Xin chào');
    expect(app.router.url).toBe('/');
  });

  it('creates a year and shows errors next to the fields', async () => {
    await app.openAs(manager, '/school-years/new');
    await app.shows('Ngày kết thúc (dự kiến)');

    app.fill({ yearName: '2026-2027', yearStart: '2026-09-05', yearEnd: '' });
    await app.problem('/api/school-years', 400, 'validation_failed', { endDate: ['required'] });
    await app.shows('Hãy chọn ngày kết thúc dự kiến.');

    app.fill({ yearEnd: '2027-05-31' });
    expect(await app.answer('/api/school-years', year, 201, 'POST')).toEqual({
      name: '2026-2027',
      startDate: '2026-09-05',
      endDate: '2027-05-31',
      isActive: true,
    });
    await app.answer('/api/school-years', [year], 200, 'GET');
    await app.shows('Thêm học kỳ');
    expect(app.router.url).toBe('/school-years/5');
  });

  it('renames a year', async () => {
    await app.openAs(manager, '/school-years/5');
    await app.answer('/api/school-years', [year]);
    await app.shows('Thêm học kỳ');

    app.fill({ yearName: '2026-27' });
    expect(await app.answer('/api/school-years/5', null, 204, 'PUT')).toEqual({
      name: '2026-27',
      startDate: '2026-09-05',
      endDate: '2027-05-31',
      isActive: true,
    });
    await app.shows('Đã lưu.');
    await app.shows('Năm học 2026-27');
  });

  it('adds a semester with the settings of the latest one', async () => {
    await app.openAs(manager, '/school-years/5');
    await app.answer('/api/school-years', [year]);
    await app.shows('Chép cấu hình từ');

    app.fill({
      semesterName: 'Học kỳ II',
      semesterStart: '2027-01-18',
      semesterEnd: '2027-05-31',
    });
    expect(await app.answer('/api/school-years/5/semesters', { ...semester, id: 8 }, 201)).toEqual({
      name: 'Học kỳ II',
      startDate: '2027-01-18',
      endDate: '2027-05-31',
      copyFromSemesterId: 7,
    });
    await app.answer('/api/semesters/8', { ...semester, id: 8, name: 'Học kỳ II' });
    await app.shows('Khung tiết học trong tuần');
  });

  it('plans a week, starting new days with the times of another', async () => {
    await openSemester();

    app.press('Thêm tiết, Thứ Hai, buổi sáng');
    time('Thứ Ba, buổi sáng').click();
    await app.shows('Lưu khung tiết học');
    type('Tiết 1 bắt đầu, Thứ Ba, buổi sáng', '07:15');
    app.press('Lưu khung tiết học');

    const second = { start: '07:50:00', end: '08:35:00' };
    expect(await app.answer('/api/semesters/7/time-slots', null, 204)).toEqual({
      version: 3,
      sessions: [
        {
          dayOfWeek: 1,
          session: 'MORNING',
          periods: [{ start: '07:00:00', end: '07:45:00' }, second],
        },
        {
          dayOfWeek: 2,
          session: 'MORNING',
          periods: [{ start: '07:15:00', end: '07:45:00' }, second],
        },
      ],
    });
    const last = { ...second, id: 32, index: 2 };
    const saved: Semester = {
      ...semester,
      sessions: [
        {
          id: 1,
          dayOfWeek: 1,
          session: 'MORNING',
          periods: [semester.sessions[0].periods[0], last],
        },
        {
          id: 2,
          dayOfWeek: 2,
          session: 'MORNING',
          periods: [{ id: 33, index: 1, start: '07:15:00', end: '07:45:00' }, last],
        },
      ],
      version: 4,
    };
    await app.answer('/api/semesters/7', saved);
    await app.shows('Đã lưu khung tiết học.');
    await unlocked();

    // The next change has to use the new version
    app.press('Chép giờ sang các ngày khác, Thứ Ba, buổi sáng');
    expect(time('Tiết 1 bắt đầu, Thứ Hai, buổi sáng').value).toBe('07:15');
    app.press('Lưu khung tiết học');
    expect(await app.answer('/api/semesters/7/time-slots', null, 204)).toMatchObject({
      version: 4,
    });
    await app.answer('/api/semesters/7', { ...semester, version: 5 });
  });

  it('marks a wrong period', async () => {
    await openSemester();

    app.press('Thêm tiết, Thứ Hai, buổi sáng');
    type('Tiết 2 bắt đầu, Thứ Hai, buổi sáng', '07:30');
    app.press('Lưu khung tiết học');
    await app.problem('/api/semesters/7/time-slots', 400, 'validation_failed', {
      'sessions[0].periods[1]': ['overlap'],
    });

    await app.shows('Thứ Hai, tiết 2: Giờ bị chồng với tiết trước đó.');
    expect(time('Tiết 2 bắt đầu, Thứ Hai, buổi sáng').getAttribute('aria-invalid')).toBe('true');
    expect(time('Tiết 1 bắt đầu, Thứ Hai, buổi sáng').getAttribute('aria-invalid')).toBeNull();
  });

  it('warns before a session is given up', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    await openSemester();

    time('Thứ Hai, buổi sáng').click();
    app.press('Lưu khung tiết học');
    expect(confirm).toHaveBeenCalledOnce();

    confirm.mockReturnValue(true);
    app.press('Lưu khung tiết học');
    expect(await app.answer('/api/semesters/7/time-slots', null, 204)).toEqual({
      version: 3,
      sessions: [],
    });
    await app.answer('/api/semesters/7', { ...semester, sessions: [], version: 4 });
  });

  it('saves the settings without losing an unsaved week', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    await openSemester();
    type('Tiết 1 bắt đầu, Thứ Hai, buổi sáng', '06:50');

    app.page.querySelector<HTMLInputElement>('input[value="yes"]')!.click();
    app.fill({ name: 'HK1' });
    expect(await app.answer('/api/semesters/7', null, 204, 'PUT')).toEqual({
      name: 'HK1',
      startDate: '2026-09-05',
      endDate: '2027-01-17',
      classesHaveFixedRoom: true,
      timetableVisibility: 'SCHOOL',
      version: 3,
    });
    await app.answer(
      '/api/semesters/7',
      { ...semester, name: 'HK1', classesHaveFixedRoom: true, version: 4 },
      200,
      'GET',
    );
    await app.shows('Đã lưu thông tin học kỳ.');
    expect(time('Tiết 1 bắt đầu, Thứ Hai, buổi sáng').value).toBe('06:50');

    expect(await app.router.navigateByUrl('/')).toBe(false);
    confirm.mockReturnValue(true);
    expect(await app.router.navigateByUrl('/')).toBe(true);
  });

  it('saves nothing until the new version has arrived', async () => {
    await openSemester();
    app.press('Lưu khung tiết học');
    // While the week is on its way, and while the new version is
    app.fill({ name: 'HK1' });
    await app.answer('/api/semesters/7/time-slots', null, 204);
    await app.shows('Đã lưu khung tiết học.');
    app.press('Lưu khung tiết học');
    app.fill({ name: 'HK1' });
    app.api.expectNone((request) => request.method === 'PUT');

    await app.answer('/api/semesters/7', { ...semester, version: 4 });
    await unlocked();
    app.fill({ name: 'HK1' });
    expect(await app.answer('/api/semesters/7', null, 204, 'PUT')).toMatchObject({
      name: 'HK1',
      version: 4,
    });
    await app.answer('/api/semesters/7', { ...semester, name: 'HK1', version: 5 }, 200, 'GET');
  });

  it('offers to load the new version again when that failed', async () => {
    await openSemester();
    app.press('Lưu khung tiết học');
    await app.answer('/api/semesters/7/time-slots', null, 204);
    await app.answer('/api/semesters/7', null, 503);
    await app.shows('Không kết nối được với SmartTimetable.');

    app.press('Tải lại dữ liệu');
    await app.answer('/api/semesters/7', { ...semester, version: 4 });
    await unlocked();
    expect(app.page.textContent).not.toContain('Không kết nối được');
  });

  it('shows changes of other people, and warns when they meet unsaved ones', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    await openSemester();
    app.press('Lưu khung tiết học');
    await app.answer('/api/semesters/7/time-slots', null, 204);
    await app.answer('/api/semesters/7', { ...semester, endDate: '2027-01-10', version: 5 });
    await unlocked();
    expect(app.field('endDate').value).toBe('2027-01-10');
    expect(app.page.textContent).not.toContain('Người khác');

    app.field('name').value = 'HK1';
    app.field('name').dispatchEvent(new Event('input'));
    app.press('Lưu khung tiết học');
    await app.answer('/api/semesters/7/time-slots', null, 204);
    await app.answer('/api/semesters/7', { ...semester, name: 'Kỳ I', version: 7 });
    await app.shows('Người khác vừa thay đổi thông tin học kỳ.');
    expect(app.field('name').value).toBe('HK1');
  });
});
