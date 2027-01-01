import { AppHarness, manager } from '../../../../testing/app-harness';
import { Assignment, PinnedLesson } from './teaching-plan.api';
import { classes, mathsOfFirst, rooms, semester, subjects } from './teaching-plan.fixtures';

const url = '/api/semesters/7/pinned-lessons';

const ceremony: Assignment = { ...mathsOfFirst, id: 51, subjectId: 2 };
const assignments: Assignment[] = [
  mathsOfFirst,
  ceremony,
  { ...ceremony, id: 52, classId: 12 },
  { ...mathsOfFirst, id: 53, classId: 12, subjectId: 3 },
];
const pinned: PinnedLesson = {
  id: 61,
  teachingAssignmentId: 51,
  classId: 11,
  subjectId: 2,
  teacherId: 1,
  timeSlotId: 31,
  roomId: null,
  problem: null,
};
const both: PinnedLesson[] = [{ ...pinned, id: 62, teachingAssignmentId: 52, classId: 12 }, pinned];

describe('Pinned lessons', () => {
  let app: AppHarness;

  beforeEach(() => (app = new AppHarness()));

  afterEach(() => {
    app.api.verify();
    vi.restoreAllMocks();
  });

  async function answerAll(lessons: PinnedLesson[], planned = assignments): Promise<void> {
    await app.answer('/api/semesters/7', semester);
    await app.answer('/api/semesters/7/classes', classes);
    await app.answer('/api/subjects', subjects);
    await app.answer('/api/rooms', rooms);
    await app.answer('/api/semesters/7/teaching-assignments', planned);
    await app.answer(url, lessons, 200, 'GET');
  }

  async function open(lessons: PinnedLesson[], planned?: Assignment[]): Promise<void> {
    await app.openAs(manager, '/semesters/7/pinned-lessons');
    await answerAll(lessons, planned);
    await app.shows('Ghim tiết cố định, Học kỳ I');
  }

  const options = (id: string) =>
    [...app.field<HTMLSelectElement>(id).options].map((option) => option.text.trim());

  async function choose(id: string, value: string): Promise<void> {
    app.field<HTMLSelectElement>(id).value = value;
    app.field(id).dispatchEvent(new Event('change', { bubbles: true }));
    await app.shows('Ghim tiết cố định');
  }

  it('shows lessons at the same time together, in the order of the classes', async () => {
    await open(both);

    const rows = app.page.querySelectorAll('tbody tr');
    expect(rows.length).toBe(1);
    expect(rows[0].textContent!.replace(/\s+/g, ' ')).toMatch(
      /Thứ Hai sáng, tiết 1 *Chào cờ *10A1 *Bỏ *10A2 *Bỏ *Bỏ tất cả/,
    );
  });

  it('pins a subject for the whole school and lists the classes left out', async () => {
    await open([]);
    await app.shows('Chưa có tiết nào được ghim.');
    app.press('Ghim cho mọi lớp');
    expect(options('subjectId')).toEqual(['Chọn môn', 'Chào cờ', 'Toán', 'Tin học']);

    app.fill({ subjectId: '2', timeSlotId: '33' });
    expect(
      await app.answer(`${url}/by-subject`, {
        pinned: 1,
        refused: [{ teachingAssignmentId: 51, classId: 11, code: 'class_not_in_session' }],
      }),
    ).toEqual({ subjectId: 2, timeSlotId: 33 });
    await answerAll([both[0]]);

    await app.shows('Đã ghim cho 1 lớp.');
    await app.shows('10A1: Lớp không học buổi này.');
  });

  it('does not claim success when no class could have the lesson', async () => {
    await open([]);
    app.press('Ghim cho mọi lớp');
    app.fill({ subjectId: '2', timeSlotId: '33' });
    await app.answer(`${url}/by-subject`, {
      pinned: 0,
      refused: [{ teachingAssignmentId: 51, classId: 11, code: 'class_busy' }],
    });
    await answerAll([]);

    await app.shows('Không ghim được cho lớp nào.');
    expect(app.page.textContent).not.toContain('Đã lưu');
  });

  it('pins one lesson in a room of the right type', async () => {
    await open([]);
    app.press('Ghim cho một lớp');
    await choose('classId', '11');
    expect(options('timeSlotId')).toEqual([
      'Chọn tiết',
      'Thứ Hai sáng, tiết 1',
      'Thứ Hai sáng, tiết 2',
    ]);
    await choose('teachingAssignmentId', '41');
    // Classes have their own rooms, so there is nothing to choose for maths
    expect(app.field('roomId')).toBeNull();

    await choose('classId', '12');
    expect(app.field('teachingAssignmentId').value).toBe('');
    await choose('teachingAssignmentId', '53');
    expect(options('roomId')).toEqual(['Để phần mềm chọn', 'PM1, Máy 1']);
    app.fill({ timeSlotId: '33', roomId: '5' });
    expect(await app.answer(url, { id: 63 }, 201, 'POST')).toEqual({
      teachingAssignmentId: 53,
      timeSlotId: 33,
      roomId: 5,
    });
    await answerAll([]);
    await app.shows('Đã lưu tiết ghim của lớp 10A2.');
  });

  it('explains why a lesson cannot be pinned', async () => {
    await open([]);
    app.press('Ghim cho một lớp');
    await choose('classId', '11');
    app.fill({ teachingAssignmentId: '41', timeSlotId: '31' });
    await app.problem(url, 400, 'validation_failed', { timeSlotId: ['teacher_busy'] });

    await app.shows('Giáo viên đã có tiết ở lớp khác được ghim ở đây.');
  });

  it('unpins one lesson or all at the same time', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    await open(both);

    app.press('Bỏ ghim lớp 10A2, Chào cờ, Thứ Hai sáng, tiết 1');
    await app.answer('/api/pinned-lessons/62', null, 204, 'DELETE');
    await answerAll(both);

    await app.until(() => expect(app.page.querySelector('tbody button[disabled]')).toBeNull());
    app.press('Bỏ ghim tất cả, Chào cờ, Thứ Hai sáng, tiết 1');
    expect(confirm).toHaveBeenCalledOnce();
    confirm.mockReturnValue(true);
    app.press('Bỏ ghim tất cả, Chào cờ, Thứ Hai sáng, tiết 1');
    await app.answer(`${url}/by-subject`, null, 204, 'DELETE');
    await answerAll([]);
    await app.shows('Chưa có tiết nào được ghim.');
  });

  it('warns about lessons that no longer fit', async () => {
    await open([{ ...pinned, problem: 'teacher_busy' }]);

    await app.shows('Các tiết ghim sau không còn phù hợp.');
    await app.shows('Giáo viên đã có tiết ở lớp khác được ghim ở đây.');
  });

  it('asks for assignments first', async () => {
    await open([], [{ ...mathsOfFirst, isActive: false }]);

    await app.shows('Chưa có phân công nào.');
  });
});
