import { AppHarness, manager } from '../../../../testing/app-harness';
import { SchoolYear } from '../school-calendar/school-calendar.api';
import { Room, RoomType, SchoolClass, Subject, Teacher } from './school-data.api';

const computers: RoomType = { id: 3, name: 'Phòng máy' };
const room: Room = { id: 4, code: 'P101', name: 'Phòng 101', roomTypeId: null, isActive: true };

const maths: Subject = {
  id: 1,
  code: 'TOAN',
  name: 'Toán',
  kind: 'ACADEMIC',
  roomNeed: 'STANDARD',
  roomTypeId: null,
  isActive: true,
};
const ceremony: Subject = {
  ...maths,
  id: 2,
  code: 'CC',
  name: 'Chào cờ',
  kind: 'ACTIVITY',
  roomNeed: 'NONE',
};
const history: Subject = { ...maths, id: 3, code: 'SU', name: 'Lịch sử', isActive: false };

const teacher: Teacher = {
  id: 9,
  code: 'GV01',
  fullName: 'Nguyễn Đức Ánh',
  subjectId: 1,
  username: null,
  isActive: true,
  version: 4,
};

const year: SchoolYear = {
  id: 5,
  name: '2026-2027',
  startDate: '2026-09-05',
  endDate: '2027-05-31',
  isActive: true,
  semesters: [{ id: 7, name: 'Học kỳ I', startDate: '2026-09-05', endDate: '2027-01-17' }],
};
const class10A1: SchoolClass = { id: 11, name: '10A1', grade: 10, isActive: true };

describe('School data', () => {
  let app: AppHarness;

  beforeEach(() => (app = new AppHarness()));

  afterEach(() => {
    app.api.verify();
    vi.restoreAllMocks();
  });

  const dialog = () => app.page.querySelector('dialog');
  const options = (id: string) =>
    [...app.field<HTMLSelectElement>(id).options].map((option) => option.text.trim());

  async function openSubjects(url = '/school-data/subjects'): Promise<void> {
    await app.openAs(manager, url);
    await app.answer('/api/subjects', [maths, ceremony]);
    await app.answer('/api/room-types', [computers]);
    await app.shows('Chào cờ');
  }

  async function openTeachers(teachers: Teacher[]): Promise<void> {
    await app.openAs(manager, '/school-data/teachers');
    await app.answer('/api/teachers', teachers);
    await app.answer('/api/subjects', [maths, ceremony, history]);
  }

  it('starts with the subjects', async () => {
    await openSubjects('/school-data');

    expect(app.router.url).toBe('/school-data/subjects');
    await app.shows('Không cần phòng');
  });

  it('adds a subject that needs a special room', async () => {
    await openSubjects();
    app.press('Thêm môn học');
    expect(app.field('roomTypeId')).toBeNull();

    app.fill({ code: 'TIN', name: 'Tin học', roomNeed: 'SPECIAL' });
    await app.problem('/api/subjects', 400, 'validation_failed', { roomTypeId: ['required'] });
    await app.shows('Hãy chọn loại phòng.');

    app.fill({ roomTypeId: '3' });
    expect(await app.answer('/api/subjects', { id: 8 }, 201, 'POST')).toEqual({
      code: 'TIN',
      name: 'Tin học',
      kind: 'ACADEMIC',
      roomNeed: 'SPECIAL',
      roomTypeId: 3,
      isActive: true,
    });
    await app.answer('/api/subjects', [maths, ceremony], 200, 'GET');
    await app.answer('/api/room-types', [computers]);
    await app.shows('Đã lưu môn Tin học.');
    expect(dialog()).toBeNull();
  });

  it('forgets the room type when no special room is needed, and keeps the kind', async () => {
    await app.openAs(manager, '/school-data/subjects');
    await app.answer('/api/subjects', [{ ...ceremony, roomNeed: 'SPECIAL', roomTypeId: 3 }]);
    await app.answer('/api/room-types', [computers]);
    await app.shows('Phòng máy');

    app.press('Sửa môn Chào cờ');
    expect(app.field<HTMLSelectElement>('kind').disabled).toBe(true);
    app.fill({ roomNeed: 'NONE' });
    expect(await app.answer('/api/subjects/2', null, 204, 'PUT')).toMatchObject({
      kind: 'ACTIVITY',
      roomNeed: 'NONE',
      roomTypeId: null,
    });
    await app.answer('/api/subjects', [ceremony]);
    await app.answer('/api/room-types', [computers]);
  });

  it('closes the dialog only when the list is up to date', async () => {
    await openSubjects();
    app.press('Thêm môn học');
    app.fill({ code: 'VAN', name: 'Ngữ văn' });
    // A second press must not create the subject twice
    app.fill({ code: 'VAN' });
    await app.answer('/api/subjects', { id: 8 }, 201, 'POST');

    await app.answer('/api/subjects', [{ ...maths, id: 8, name: 'Ngữ văn' }], 200, 'GET');
    expect(dialog()).not.toBeNull();
    await app.answer('/api/room-types', []);
    await app.shows('Đã lưu môn Ngữ văn.');
    expect(dialog()).toBeNull();
    expect(app.page.querySelector('tbody')!.textContent).toContain('Ngữ văn');
  });

  it('keeps the dialog open when a code is taken', async () => {
    await openSubjects();
    app.press('Sửa môn Toán');

    app.fill({ code: 'CC' });
    await app.problem('/api/subjects/1', 409, 'code_taken');

    await app.shows('Mã này đã được dùng.');
    expect(app.field('code').value).toBe('CC');
  });

  it('asks before typed values are given up', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    await openSubjects();

    app.press('Sửa môn Toán');
    app.press('Hủy');
    expect(confirm).not.toHaveBeenCalled();
    expect(dialog()).toBeNull();

    app.press('Sửa môn Toán');
    app.field('name').value = 'Đại số';
    app.field('name').dispatchEvent(new Event('input'));
    dialog()!.dispatchEvent(new Event('cancel', { cancelable: true }));
    await app.shows('Sửa môn học');
    expect(confirm).toHaveBeenCalledOnce();

    confirm.mockReturnValue(true);
    app.press('Hủy');
    expect(dialog()).toBeNull();
  });

  it('manages rooms and room types', async () => {
    await app.openAs(manager, '/school-data/rooms');
    await app.answer('/api/rooms', [room]);
    await app.answer('/api/room-types', [computers]);
    await app.shows('Phòng học thường');

    app.press('Sửa phòng P101');
    app.fill({ roomTypeId: '3' });
    expect(await app.answer('/api/rooms/4', null, 204)).toEqual({
      code: 'P101',
      name: 'Phòng 101',
      roomTypeId: 3,
      isActive: true,
    });
    await app.answer('/api/rooms', [room]);
    await app.answer('/api/room-types', [computers]);
    await app.shows('Đã lưu phòng Phòng 101.');

    app.press('Đổi tên loại phòng Phòng máy');
    expect(app.field('typeName').value).toBe('Phòng máy');
    app.fill({ typeName: 'Phòng Tin' });
    expect(await app.answer('/api/room-types/3', null, 204, 'PUT')).toEqual({ name: 'Phòng Tin' });
    await app.answer('/api/rooms', [room]);
    await app.answer('/api/room-types', [computers]);
  });

  it('finds teachers without accents and by subject', async () => {
    await openTeachers([teacher, { ...teacher, id: 10, code: 'GV02', fullName: 'Lê Bình' }]);
    await app.shows('2/2 giáo viên');

    for (const [search, count] of [
      ['duc anh', '1/2'],
      ['toan', '2/2'],
      ['gv02', '1/2'],
      ['xyz', '0/2'],
    ]) {
      app.field('search').value = search;
      app.field('search').dispatchEvent(new Event('input'));
      await app.shows(`${count} giáo viên`);
    }
  });

  it('offers only academic subjects in use, and adds a teacher', async () => {
    await openTeachers([]);
    await app.shows('Chưa có giáo viên nào.');

    app.press('Thêm giáo viên');
    expect(options('subjectId')).toEqual(['Chọn môn', 'Toán']);
    app.fill({ code: 'gv03', fullName: 'Trần Hoa', username: ' ' });
    await app.problem('/api/teachers', 400, 'validation_failed', { subjectId: ['required'] });
    await app.shows('Hãy chọn môn dạy.');

    app.fill({ subjectId: '1' });
    expect(await app.answer('/api/teachers', { id: 12 }, 201, 'POST')).toEqual({
      code: 'gv03',
      fullName: 'Trần Hoa',
      subjectId: 1,
      username: null,
      isActive: true,
      version: 0,
    });
    await app.answer('/api/teachers', [teacher], 200, 'GET');
    await app.answer('/api/subjects', [maths]);
  });

  it('explains why the subject of a teacher cannot change', async () => {
    await openTeachers([{ ...teacher, subjectId: 3 }]);
    await app.shows('Lịch sử');

    app.press('Sửa giáo viên GV01');
    expect(options('subjectId')).toEqual(['Chọn môn', 'Toán', 'Lịch sử']);
    expect(app.field<HTMLSelectElement>('subjectId').value).toBe('3');
    app.fill({ subjectId: '1' });
    await app.problem('/api/teachers/9', 400, 'validation_failed', {
      subjectId: ['has_assignments'],
    });
    await app.shows('Hãy ngưng các phân công đó trước khi đổi môn.');
  });

  it('sends the new version when a teacher is saved twice', async () => {
    await openTeachers([teacher]);
    await app.shows('1/1 giáo viên');

    for (const version of [4, 5]) {
      app.press('Sửa giáo viên GV01');
      app.fill({ fullName: `Tên ${version}` });
      expect(await app.answer('/api/teachers/9', null, 204)).toMatchObject({ version });
      await app.answer('/api/teachers', [{ ...teacher, version: version + 1 }]);
      await app.answer('/api/subjects', [maths]);
      await app.shows(`Đã lưu giáo viên Tên ${version}.`);
    }
  });

  it('shows the classes of the chosen year', async () => {
    await app.openAs(manager, '/school-data/classes');
    await app.answer('/api/school-years', [{ ...year, id: 6, isActive: false }, year]);
    await app.answer('/api/school-years/5/classes', [class10A1]);
    await app.shows('10A1');

    const select = app.field<HTMLSelectElement>('year');
    select.value = '6';
    select.dispatchEvent(new Event('change'));
    await app.answer('/api/school-years/6/classes', []);
    await app.shows('Năm học này chưa có lớp nào.');
    expect(app.router.url).toBe('/school-data/classes?year=6');
  });

  it('adds classes one after another in the same grade', async () => {
    await app.openAs(manager, '/school-data/classes?year=5');
    await app.answer('/api/school-years', [year]);
    await app.answer('/api/school-years/5/classes', [class10A1]);
    await app.shows('10A1');

    app.press('Thêm lớp');
    app.fill({ className: '11A1', grade: '11' });
    expect(await app.answer('/api/school-years/5/classes', { id: 12 }, 201, 'POST')).toEqual({
      name: '11A1',
      grade: 11,
      isActive: true,
    });
    await app.answer('/api/school-years/5/classes', [class10A1], 200, 'GET');
    await app.shows('Đã lưu lớp 11A1.');

    app.press('Thêm lớp');
    expect(app.field('className').value).toBe('');
    expect(app.field<HTMLSelectElement>('grade').value).toBe('11');
  });

  it('asks for a school year first', async () => {
    await app.openAs(manager, '/school-data/classes');
    await app.answer('/api/school-years', []);

    await app.shows('Chưa có năm học nào.');
  });
});
