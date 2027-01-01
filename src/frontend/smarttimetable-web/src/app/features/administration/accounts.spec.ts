import { admin, AppHarness } from '../../../../testing/app-harness';
import { Account } from './administration.api';

const teacher: Account = {
  id: 9,
  username: 'gv01',
  displayName: 'Nguyễn Đức Ánh',
  isActive: true,
  mustChangePassword: false,
  lockoutUntil: null,
  roles: ['TEACHER'],
  version: 4,
};
const own: Account = {
  ...teacher,
  id: 1,
  username: 'admin',
  displayName: 'Lê An',
  roles: ['SYSTEM_ADMIN'],
  version: 2,
};
const firstPage = '/api/users?page=1&pageSize=50';

describe('Accounts', () => {
  let app: AppHarness;

  beforeEach(() => (app = new AppHarness()));

  afterEach(() => {
    app.api.verify();
    vi.restoreAllMocks();
  });

  const list = (items: Account[], total = items.length) => ({ items, total });
  const dialog = () => app.page.querySelector('dialog');

  /** The page takes one search at a time. */
  const idle = () =>
    app.until(() => expect(app.page.querySelector('button[type=submit]:disabled')).toBeNull());

  async function open(...accounts: Account[]): Promise<void> {
    await app.openAs(admin, '/users');
    await app.answer(firstPage, list(accounts));
    await app.shows(`${accounts.length} tài khoản`);
  }

  function choose(...roles: string[]): void {
    roles.forEach((role) => app.field(role).click());
  }

  it('shows the state of every account', async () => {
    const soon = new Date(Date.now() + 600_000).toISOString();
    await open(
      own,
      { ...teacher, lockoutUntil: soon },
      { ...teacher, id: 10, lockoutUntil: '2020-01-01T00:00:00Z' },
      { ...teacher, id: 11, mustChangePassword: true },
      { ...teacher, id: 12, isActive: false },
    );

    const states = [...app.page.querySelectorAll('tbody tr')].map((row) =>
      row.children[3].textContent?.trim(),
    );
    expect(states[1]).toMatch(/^Tạm khóa đến \d\d:\d\d .* do nhập sai mật khẩu$/);
    expect([states[0], ...states.slice(2)]).toEqual([
      'Đang dùng',
      'Đang dùng',
      'Chưa đổi mật khẩu tạm',
      'Đã khóa',
    ]);
  });

  it('creates an account with several roles', async () => {
    await open(own);
    app.press('Thêm tài khoản');
    app.fill({ username: 'hoa', displayName: 'Trần Hoa', password: 'mat khau tam' });
    await app.problem('/api/users', 400, 'validation_failed', { roles: ['required'] });
    await app.shows('Hãy chọn ít nhất một vai trò.');

    choose('TEACHER', 'ACADEMIC_MANAGER');
    app.fill({ username: 'hoa' });
    expect(await app.answer('/api/users', { id: 3 }, 201, 'POST')).toEqual({
      username: 'hoa',
      displayName: 'Trần Hoa',
      password: 'mat khau tam',
      roles: ['TEACHER', 'ACADEMIC_MANAGER'],
    });
    await app.answer(firstPage, list([own]));
    await app.shows('Đã lưu tài khoản hoa.');
    expect(dialog()).toBeNull();
  });

  it('keeps the dialog open when the username is taken', async () => {
    await open(own);
    app.press('Thêm tài khoản');
    app.fill({ username: 'admin', displayName: 'A', password: 'mat khau tam' });
    await app.problem('/api/users', 409, 'username_taken');

    await app.shows('Tên đăng nhập này đã được dùng.');
    expect(dialog()).not.toBeNull();
  });

  /** A wrong password changes the version, which is not a change by another person. */
  it('edits the current record instead of the one in the list', async () => {
    await open(own, teacher);
    app.press('Sửa tài khoản gv01');
    await app.answer('/api/users/9', { ...teacher, version: 7 });
    await app.until(() => expect(dialog()).not.toBeNull());
    expect(app.field('username')).toBeNull();
    expect(app.field('TEACHER').checked).toBe(true);

    choose('ACADEMIC_MANAGER');
    app.fill({ displayName: 'Nguyễn Ánh' });
    expect(await app.answer('/api/users/9', null, 204, 'PUT')).toEqual({
      displayName: 'Nguyễn Ánh',
      roles: ['TEACHER', 'ACADEMIC_MANAGER'],
      version: 7,
    });
    await app.answer(firstPage, list([own, teacher]));
    await app.shows('Đã lưu tài khoản gv01.');
  });

  it('lets administrators change only their name', async () => {
    await open(own);
    expect(app.page.textContent).not.toContain('Đặt lại mật khẩu');
    app.press('Sửa tài khoản admin');
    await app.answer('/api/users/1', own);
    await app.shows('Bạn không thể đổi vai trò của chính mình.');
    expect(app.field('TEACHER').disabled).toBe(true);

    app.fill({ displayName: 'Lê Văn An' });
    expect(await app.answer('/api/users/1', null, 204, 'PUT')).toMatchObject({
      roles: ['SYSTEM_ADMIN'],
    });
    await app.answer(firstPage, list([{ ...own, displayName: 'Lê Văn An' }]));
    await app.answer('/api/auth/me', { ...admin, displayName: 'Lê Văn An' });
    await app.until(() =>
      expect(app.page.querySelector('header')!.textContent).toContain('Lê Văn An'),
    );
  });

  it('allows other roles again after the own account was opened', async () => {
    await open(own, teacher);
    app.press('Sửa tài khoản admin');
    await app.answer('/api/users/1', own);
    await app.until(() => expect(dialog()).not.toBeNull());
    app.press('Hủy');
    app.press('Sửa tài khoản gv01');
    await app.answer('/api/users/9', teacher);
    await app.until(() => expect(dialog()).not.toBeNull());

    expect(app.field('TEACHER').disabled).toBe(false);
  });

  it('sets a temporary password', async () => {
    await open(own, teacher);
    app.press('Đặt lại mật khẩu của gv01');
    await app.answer('/api/users/9', { ...teacher, version: 5 });
    await app.until(() => expect(dialog()).not.toBeNull());
    app.fill({ newPassword: 'ngan' });
    await app.problem('/api/users/9/reset-password', 400, 'validation_failed', {
      password: ['length'],
    });
    await app.shows('Mật khẩu cần có từ 8 đến 128 ký tự.');

    app.fill({ newPassword: 'mat khau tam' });
    expect(await app.answer('/api/users/9/reset-password', null, 204)).toEqual({
      password: 'mat khau tam',
      version: 5,
    });
    await app.answer(firstPage, list([own, teacher]));
    await app.shows('Đã lưu mật khẩu tạm của gv01.');
  });

  it('asks before it locks an account, but not before it opens one', async () => {
    const question = vi.spyOn(window, 'confirm').mockReturnValue(false);
    await open(own, teacher, { ...teacher, id: 10, username: 'gv02', isActive: false });
    app.press('Khóa tài khoản gv01');
    app.api.expectNone('/api/users/9');

    question.mockReturnValue(true);
    app.press('Khóa tài khoản gv01');
    await app.answer('/api/users/9', { ...teacher, version: 6 });
    expect(await app.answer('/api/users/9/deactivate', null, 204)).toEqual({ version: 6 });
    await app.answer(firstPage, list([own, teacher]));
    await app.shows('Đã khóa tài khoản gv01.');
    expect(question).toHaveBeenCalledTimes(2);
  });

  it('opens a locked account again', async () => {
    await open(own, { ...teacher, isActive: false });
    app.press('Mở lại tài khoản gv01');
    await app.answer('/api/users/9', teacher);
    await app.answer('/api/users/9/activate', null, 204);
    await app.answer(firstPage, list([own, teacher]));
    await app.shows('Đã mở lại tài khoản gv01.');
  });

  it('searches from the first page and keeps the search while turning pages', async () => {
    await app.openAs(admin, '/users');
    await app.answer(firstPage, list([own], 120));
    await app.shows('1–50 trong 120 tài khoản');
    await idle();
    app.press('Trang sau');
    await app.answer('/api/users?page=2&pageSize=50', list([teacher], 120));
    await app.shows('51–100 trong 120');

    await idle();
    app.fill({ search: ' anh ' });
    await app.answer('/api/users?search=anh&page=1&pageSize=50', list([teacher], 60));
    await app.shows('1–50 trong 60');
    await idle();
    app.press('Trang sau');
    await app.answer('/api/users?search=anh&page=2&pageSize=50', list([teacher], 60));
    await app.shows('51–60 trong 60');
  });

  it('says when nothing is found', async () => {
    await open(own);
    await idle();
    app.fill({ search: 'x' });
    await app.answer('/api/users?search=x&page=1&pageSize=50', list([]));
    await app.shows('Không có tài khoản nào phù hợp.');
  });
});
