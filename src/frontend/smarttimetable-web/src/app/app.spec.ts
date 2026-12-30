import { AppHarness, manager } from '../../testing/app-harness';

describe('App', () => {
  let app: AppHarness;

  beforeEach(() => (app = new AppHarness()));

  afterEach(() => app.api.verify());

  async function openSignedOut(url = '/'): Promise<void> {
    void app.router.navigateByUrl(url);
    await app.answer('/api/auth/me', null, 401);
    await app.answer('/api/setup', { required: false });
    await app.shows('Quên mật khẩu?');
  }

  it('asks for the first administrator and signs in with the new account', async () => {
    void app.router.navigateByUrl('/');
    await app.answer('/api/auth/me', null, 401);
    await app.answer('/api/setup', { required: true });
    await app.shows('Thiết lập lần đầu');
    expect(app.router.url).toBe('/setup');

    app.fill({
      displayName: 'Thầy Nam',
      username: 'admin',
      password: 'mat khau dai',
      repeatedPassword: 'mat khau dai',
    });
    expect(await app.answer('/api/setup', null, 204)).toEqual({
      displayName: 'Thầy Nam',
      username: 'admin',
      password: 'mat khau dai',
    });
    expect(await app.answer('/api/auth/login', null, 204)).toEqual({
      username: 'admin',
      password: 'mat khau dai',
    });
    await app.answer('/api/auth/me', { ...manager, displayName: 'Thầy Nam' });
    await app.shows('Xin chào, Thầy Nam');
  });

  it('shows setup errors next to their fields and checks the repeated password', async () => {
    void app.router.navigateByUrl('/setup');
    await app.answer('/api/auth/me', null, 401);
    await app.answer('/api/setup', { required: true });
    await app.shows('Thiết lập lần đầu');

    app.fill({ username: 'a', password: 'mat khau dai', repeatedPassword: 'khac' });
    await app.shows('Hai mật khẩu chưa giống nhau.');

    app.fill({ repeatedPassword: 'mat khau dai' });
    await app.problem('/api/setup', 400, 'validation_failed', { username: ['length'] });
    await app.shows('Tên đăng nhập cần có từ 3 đến 50 ký tự.');
    const field = app.page.querySelector('#username')!;
    expect(field.getAttribute('aria-invalid')).toBe('true');
    expect(field.getAttribute('aria-describedby')).toBe('username-error');
  });

  it('goes to login when setup was completed somewhere else', async () => {
    void app.router.navigateByUrl('/setup');
    await app.answer('/api/auth/me', null, 401);
    await app.answer('/api/setup', { required: true });
    await app.shows('Thiết lập lần đầu');

    app.fill({ username: 'admin', password: 'mat khau dai', repeatedPassword: 'mat khau dai' });
    await app.problem('/api/setup', 409, 'setup_already_completed');
    await app.answer('/api/auth/me', null, 401);
    await app.answer('/api/setup', { required: false });
    await app.shows('Quên mật khẩu?');
  });

  it('sends a person who is not signed in to login, whatever the address', async () => {
    await openSignedOut('/khong-co');
    expect(app.router.url).toBe('/login');
  });

  it('explains a failed login and lets the person try again', async () => {
    await openSignedOut();

    app.fill({ username: 'giaovu', password: '' });
    await app.shows('Hãy nhập tên đăng nhập và mật khẩu.');

    app.fill({ password: 'sai' });
    await app.problem('/api/auth/login', 401, 'login_failed');
    await app.shows('Tên đăng nhập hoặc mật khẩu không đúng.');

    app.fill({ password: 'dung mat khau' });
    await app.answer('/api/auth/login', null, 204);
    await app.answer('/api/auth/me', manager);
    await app.shows('Xin chào, Cô Hoa');
    expect(app.router.url).toBe('/');
  });

  it('requires a new password before anything else', async () => {
    await app.openAs({ ...manager, mustChangePassword: true });
    await app.shows('Bạn đang dùng mật khẩu tạm.');
    expect(app.router.url).toBe('/change-password');

    const passwords = { newPassword: 'mat khau moi', repeatedPassword: 'mat khau moi' };
    app.fill({ currentPassword: 'sai', ...passwords });
    await app.problem('/api/auth/change-password', 400, 'current_password_wrong');
    await app.shows('Mật khẩu hiện tại không đúng.');

    app.fill({ currentPassword: 'mat khau tam', ...passwords });
    expect(await app.answer('/api/auth/change-password', null, 204)).toEqual({
      currentPassword: 'mat khau tam',
      newPassword: 'mat khau moi',
    });
    await app.answer('/api/auth/me', manager);
    await app.shows('Xin chào, Cô Hoa');
  });

  it('shows only the navigation the permissions allow', async () => {
    await app.openAs(manager);
    await app.shows('Vai trò: Giáo vụ');

    const items = [...app.page.querySelectorAll('nav li')].map((item) =>
      item.textContent?.replace('Sắp có', '').trim(),
    );
    expect(items).toEqual([
      'Trang chủ',
      'Năm học và tiết học',
      'Dữ liệu trường',
      'Thời khóa biểu',
      'Nhật ký',
    ]);
  });

  it('keeps a signed-in person away from the login page', async () => {
    await app.openAs(manager, '/login');
    await app.shows('Xin chào, Cô Hoa');
    expect(app.router.url).toBe('/');
  });

  it('shows a message for an unknown address', async () => {
    await app.openAs(manager, '/khong-co');
    await app.shows('Không tìm thấy trang');
  });

  it('signs out only after the API has confirmed it', async () => {
    await app.openAs(manager);
    await app.shows('Xin chào, Cô Hoa');

    app.press('Đăng xuất');
    await app.answer('/api/auth/logout', null, 500);
    await app.shows('Có lỗi xảy ra. Hãy thử lại.');
    expect(app.router.url).toBe('/');

    app.press('Đăng xuất');
    await app.answer('/api/auth/logout', null, 502);
    await app.shows('Không kết nối được với SmartTimetable.');

    app.press('Đăng xuất');
    await app.answer('/api/auth/logout', null, 204);
    await app.shows('Quên mật khẩu?');
    expect(app.page.textContent).not.toContain('Phiên làm việc đã kết thúc');
  });

  it('returns to login when the API has ended the session', async () => {
    await app.openAs(manager, '/change-password');
    await app.shows('Mật khẩu hiện tại');

    app.fill({
      currentPassword: 'a',
      newPassword: 'mat khau moi',
      repeatedPassword: 'mat khau moi',
    });
    await app.answer('/api/auth/change-password', null, 401);
    await app.shows('Phiên làm việc đã kết thúc. Hãy đăng nhập lại.');
    expect(app.router.url).toBe('/login');
  });

  it('offers to try again when the API cannot be reached', async () => {
    void app.router.navigateByUrl('/');
    await app.answer('/api/auth/me', null, 503);
    await app.shows('Không kết nối được');

    app.press('Thử lại');
    await app.answer('/api/auth/me', manager);
    await app.shows('Xin chào, Cô Hoa');
  });
});
