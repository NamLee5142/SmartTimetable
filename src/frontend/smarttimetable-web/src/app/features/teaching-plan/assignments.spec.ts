import { AppHarness, manager } from '../../../../testing/app-harness';
import { ClassSettings } from '../school-data/school-data.api';
import { Assignment } from './teaching-plan.api';
import { classes, mathsOfFirst, semester, subjects, teachers } from './teaching-plan.fixtures';

const url = '/api/semesters/7/teaching-assignments';

const ceremonyOfSecond: Assignment = {
  ...mathsOfFirst,
  id: 42,
  classId: 12,
  subjectId: 2,
  teacherId: 2,
  lessonsPerWeek: 1,
  doublePeriodCount: null,
  differsFromHomeroomTeacher: true,
};
const endedOfFirst: Assignment = { ...mathsOfFirst, id: 43, subjectId: 3, isActive: false };

describe('Assignments', () => {
  let app: AppHarness;

  beforeEach(() => (app = new AppHarness()));

  afterEach(() => app.api.verify());

  async function answerAll(assignments: Assignment[], settings: ClassSettings[] = classes) {
    await app.answer('/api/semesters/7', semester);
    await app.answer('/api/semesters/7/classes', settings);
    await app.answer('/api/subjects', subjects);
    await app.answer('/api/teachers', teachers);
    await app.answer(url, assignments, 200, 'GET');
  }

  async function open(assignments: Assignment[], settings?: ClassSettings[]): Promise<void> {
    await app.openAs(manager, '/semesters/7/assignments');
    await answerAll(assignments, settings);
    await app.shows('Phân công giảng dạy, Học kỳ I');
  }

  const rows = () =>
    [...app.page.querySelectorAll('tbody tr')].map((row) =>
      [...row.querySelectorAll('td')].map((cell) => cell.textContent!.trim().replace(/\s+/g, ' ')),
    );
  const options = (id: string) =>
    [...app.field<HTMLSelectElement>(id).options].map((option) => option.text.trim());

  async function choose(id: string, value: string): Promise<void> {
    app.field<HTMLSelectElement>(id).value = value;
    app.field(id).dispatchEvent(new Event('change'));
    await app.shows('Phân công giảng dạy');
  }

  it('shows one class at first, with its lessons and periods', async () => {
    await open([ceremonyOfSecond, mathsOfFirst, endedOfFirst]);

    expect(rows().map((row) => row.slice(0, 6))).toEqual([['10A1', 'Toán', 'An', '4', '1', '–']]);
    await app.shows('10A1: 4 tiết mỗi tuần, các buổi được học có 2 tiết.');
    await app.shows('Số tiết phân công đang nhiều hơn số tiết có thể xếp.');
  });

  it('filters by class, state and text', async () => {
    await open([ceremonyOfSecond, mathsOfFirst, endedOfFirst]);

    await choose('classFilter', '');
    expect(rows().map((row) => row[0])).toEqual(['10A1', '10A2']);
    await choose('shown', 'all');
    expect(rows().length).toBe(3);
    app.field('search').value = 'chao co';
    app.field('search').dispatchEvent(new Event('input'));
    await app.until(() => expect(rows().length).toBe(1));
  });

  it('points to activities that the homeroom teacher does not lead', async () => {
    await open([ceremonyOfSecond, mathsOfFirst]);
    await app.shows('Có 1 hoạt động');

    app.press('Xem để kiểm tra');

    await app.shows('Không phải giáo viên chủ nhiệm');
    expect(rows().length).toBe(1);
  });

  it('offers only teachers of the subject, and everybody for an activity', async () => {
    await open([mathsOfFirst]);
    app.press('Thêm phân công');

    // The class has maths already
    expect(options('subjectId')).toEqual(['Chọn môn', 'Chào cờ', 'Tin học']);
    await choose('subjectId', '3');
    expect(options('teacherId')).toEqual(['Chọn giáo viên', 'Bình (GV2), đang có 0 tiết']);
    await choose('subjectId', '2');
    expect(options('teacherId')).toEqual([
      'Giáo viên chủ nhiệm: An',
      'An (GV1), đang có 4 tiết',
      'Bình (GV2), đang có 0 tiết',
    ]);
    await choose('classId', '12');
    expect(options('teacherId')[0]).toBe('Chọn giáo viên');
  });

  it('forgets choices that no longer fit', async () => {
    await open([mathsOfFirst]);
    app.press('Thêm phân công');
    await choose('classId', '12');
    await choose('subjectId', '1');
    await choose('teacherId', '1');

    await choose('subjectId', '3');
    expect(app.field('teacherId').value).toBe('');
    await choose('subjectId', '1');
    await choose('classId', '11');
    expect(app.field('subjectId').value).toBe('');
  });

  it('leaves the teacher of a new activity to the API', async () => {
    await open([]);
    app.press('Thêm phân công');
    await choose('subjectId', '2');
    app.fill({ lessonsPerWeek: '' });
    await app.problem(url, 400, 'validation_failed', { lessonsPerWeek: ['required'] });
    await app.shows('Hãy nhập số tiết.');
    await app.until(() => expect(document.activeElement).toBe(app.field('lessonsPerWeek')));

    app.fill({ lessonsPerWeek: '1' });
    expect(await app.answer(url, { id: 44 }, 201, 'POST')).toEqual({
      classId: 11,
      subjectId: 2,
      teacherId: null,
      lessonsPerWeek: 1,
      doublePeriodCount: null,
      maxLessonsPerDay: null,
    });
    await answerAll([mathsOfFirst]);
    await app.shows('Đã lưu phân công Chào cờ cho 10A1.');
  });

  it('changes an assignment and warns before it ends', async () => {
    await open([mathsOfFirst]);
    app.press('Sửa phân công Toán, 10A1');
    expect(app.field<HTMLSelectElement>('classId').disabled).toBe(true);
    expect(app.field('teacherId').value).toBe('1');
    expect(app.page.textContent).not.toContain('sẽ được gỡ');

    app.page.querySelector<HTMLInputElement>('dialog input[type="checkbox"]')!.click();
    await app.shows('Các tiết đã ghim của phân công này cũng sẽ được gỡ.');
    app.fill({ maxLessonsPerDay: '2' });
    expect(await app.answer('/api/teaching-assignments/41', null, 204)).toEqual({
      teacherId: 1,
      lessonsPerWeek: 4,
      doublePeriodCount: 1,
      maxLessonsPerDay: 2,
      isActive: false,
      version: 2,
    });
    await answerAll([]);
    await app.shows('Không có phân công nào.');
  });

  it('asks for classes first', async () => {
    await open([], []);

    await app.shows('Năm học này chưa có lớp nào.');
  });
});
