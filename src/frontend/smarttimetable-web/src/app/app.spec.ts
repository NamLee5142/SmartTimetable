import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { App } from './app';
import { routes } from './app.routes';
import { CurrentUser } from './core/session';
import { sessionInterceptor } from './core/session.interceptor';

const manager: CurrentUser = {
  id: 2,
  username: 'giaovu',
  displayName: 'Cô Hoa',
  mustChangePassword: false,
  roles: ['ACADEMIC_MANAGER'],
  permissions: ['academic.read', 'audit.read', 'timetable.read_published'],
};

describe('App', () => {
  let api: HttpTestingController;
  let router: Router;
  let fixture: ComponentFixture<App>;
  let page: HTMLElement;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([sessionInterceptor])),
        provideHttpClientTesting(),
        provideRouter(routes),
      ],
    });
    api = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    fixture = TestBed.createComponent(App);
    page = fixture.nativeElement as HTMLElement;
  });

  afterEach(() => api.verify());

  /** Waits for the next call to the address and answers it. */
  async function answer(url: string, body: object | null, status = 200): Promise<unknown> {
    const call = await vi.waitFor(() => api.expectOne(url));
    call.flush(body, { status, statusText: String(status) });
    return call.request.body;
  }

  const problem = (url: string, status: number, code: string, errors?: Record<string, string[]>) =>
    answer(url, { code, errors }, status);

  const shows = (text: string) =>
    vi.waitFor(() => {
      fixture.detectChanges();
      expect(page.textContent).toContain(text);
    });

  function fill(values: Record<string, string>): void {
    for (const [name, value] of Object.entries(values)) {
      const field = page.querySelector<HTMLInputElement>(`#${name}`)!;
      field.value = value;
      field.dispatchEvent(new Event('input'));
    }
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
  }

  function press(label: string): void {
    [...page.querySelectorAll('button')]
      .find((button) => button.textContent?.trim() === label)!
      .click();
  }

  async function openSignedOut(url = '/'): Promise<void> {
    void router.navigateByUrl(url);
    await answer('/api/auth/me', null, 401);
    await answer('/api/setup', { required: false });
    await shows('Quên mật khẩu?');
  }

  async function openAs(user: CurrentUser, url = '/'): Promise<void> {
    void router.navigateByUrl(url);
    await answer('/api/auth/me', user);
  }

  it('asks for the first administrator and signs in with the new account', async () => {
    void router.navigateByUrl('/');
    await answer('/api/auth/me', null, 401);
    await answer('/api/setup', { required: true });
    await shows('Thiết lập lần đầu');
    expect(router.url).toBe('/setup');

    fill({
      displayName: 'Thầy Nam',
      username: 'admin',
      password: 'mat khau dai',
      repeatedPassword: 'mat khau dai',
    });
    expect(await answer('/api/setup', null, 204)).toEqual({
      displayName: 'Thầy Nam',
      username: 'admin',
      password: 'mat khau dai',
    });
    expect(await answer('/api/auth/login', null, 204)).toEqual({
      username: 'admin',
      password: 'mat khau dai',
    });
    await answer('/api/auth/me', { ...manager, displayName: 'Thầy Nam' });
    await shows('Xin chào, Thầy Nam');
  });

  it('shows setup errors next to their fields and checks the repeated password', async () => {
    void router.navigateByUrl('/setup');
    await answer('/api/auth/me', null, 401);
    await answer('/api/setup', { required: true });
    await shows('Thiết lập lần đầu');

    fill({ username: 'a', password: 'mat khau dai', repeatedPassword: 'khac' });
    await shows('Hai mật khẩu chưa giống nhau.');

    fill({ repeatedPassword: 'mat khau dai' });
    await problem('/api/setup', 400, 'validation_failed', { username: ['length'] });
    await shows('Tên đăng nhập cần có từ 3 đến 50 ký tự.');
    const field = page.querySelector('#username')!;
    expect(field.getAttribute('aria-invalid')).toBe('true');
    expect(field.getAttribute('aria-describedby')).toBe('username-error');
  });

  it('goes to login when setup was completed somewhere else', async () => {
    void router.navigateByUrl('/setup');
    await answer('/api/auth/me', null, 401);
    await answer('/api/setup', { required: true });
    await shows('Thiết lập lần đầu');

    fill({ username: 'admin', password: 'mat khau dai', repeatedPassword: 'mat khau dai' });
    await problem('/api/setup', 409, 'setup_already_completed');
    await answer('/api/auth/me', null, 401);
    await answer('/api/setup', { required: false });
    await shows('Quên mật khẩu?');
  });

  it('sends a person who is not signed in to login, whatever the address', async () => {
    await openSignedOut('/khong-co');
    expect(router.url).toBe('/login');
  });

  it('explains a failed login and lets the person try again', async () => {
    await openSignedOut();

    fill({ username: 'giaovu', password: '' });
    await shows('Hãy nhập tên đăng nhập và mật khẩu.');

    fill({ password: 'sai' });
    await problem('/api/auth/login', 401, 'login_failed');
    await shows('Tên đăng nhập hoặc mật khẩu không đúng.');

    fill({ password: 'dung mat khau' });
    await answer('/api/auth/login', null, 204);
    await answer('/api/auth/me', manager);
    await shows('Xin chào, Cô Hoa');
    expect(router.url).toBe('/');
  });

  it('requires a new password before anything else', async () => {
    await openAs({ ...manager, mustChangePassword: true });
    await shows('Bạn đang dùng mật khẩu tạm.');
    expect(router.url).toBe('/change-password');

    const passwords = { newPassword: 'mat khau moi', repeatedPassword: 'mat khau moi' };
    fill({ currentPassword: 'sai', ...passwords });
    await problem('/api/auth/change-password', 400, 'current_password_wrong');
    await shows('Mật khẩu hiện tại không đúng.');

    fill({ currentPassword: 'mat khau tam', ...passwords });
    expect(await answer('/api/auth/change-password', null, 204)).toEqual({
      currentPassword: 'mat khau tam',
      newPassword: 'mat khau moi',
    });
    await answer('/api/auth/me', manager);
    await shows('Xin chào, Cô Hoa');
  });

  it('shows only the navigation the permissions allow', async () => {
    await openAs(manager);
    await shows('Vai trò: Giáo vụ');

    const items = [...page.querySelectorAll('nav li')].map((item) =>
      item.textContent?.replace('Sắp có', '').trim(),
    );
    expect(items).toEqual(['Trang chủ', 'Dữ liệu trường', 'Thời khóa biểu', 'Nhật ký']);
  });

  it('keeps a signed-in person away from the login page', async () => {
    await openAs(manager, '/login');
    await shows('Xin chào, Cô Hoa');
    expect(router.url).toBe('/');
  });

  it('shows a message for an unknown address', async () => {
    await openAs(manager, '/khong-co');
    await shows('Không tìm thấy trang');
  });

  it('signs out only after the API has confirmed it', async () => {
    await openAs(manager);
    await shows('Xin chào, Cô Hoa');

    press('Đăng xuất');
    await answer('/api/auth/logout', null, 500);
    await shows('Có lỗi xảy ra. Hãy thử lại.');
    expect(router.url).toBe('/');

    press('Đăng xuất');
    await answer('/api/auth/logout', null, 502);
    await shows('Không kết nối được với SmartTimetable.');

    press('Đăng xuất');
    await answer('/api/auth/logout', null, 204);
    await shows('Quên mật khẩu?');
    expect(page.textContent).not.toContain('Phiên làm việc đã kết thúc');
  });

  it('returns to login when the API has ended the session', async () => {
    await openAs(manager, '/change-password');
    await shows('Mật khẩu hiện tại');

    fill({ currentPassword: 'a', newPassword: 'mat khau moi', repeatedPassword: 'mat khau moi' });
    await answer('/api/auth/change-password', null, 401);
    await shows('Phiên làm việc đã kết thúc. Hãy đăng nhập lại.');
    expect(router.url).toBe('/login');
  });

  it('offers to try again when the API cannot be reached', async () => {
    void router.navigateByUrl('/');
    await answer('/api/auth/me', null, 503);
    await shows('Không kết nối được');

    press('Thử lại');
    await answer('/api/auth/me', manager);
    await shows('Xin chào, Cô Hoa');
  });
});
