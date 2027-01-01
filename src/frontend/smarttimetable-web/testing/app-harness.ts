import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { App } from '../src/app/app';
import { routes } from '../src/app/app.routes';
import { CurrentUser } from '../src/app/core/session';
import { sessionInterceptor } from '../src/app/core/session.interceptor';

export const manager: CurrentUser = {
  id: 2,
  username: 'giaovu',
  displayName: 'Cô Hoa',
  mustChangePassword: false,
  roles: ['ACADEMIC_MANAGER'],
  permissions: ['academic.read', 'academic.manage', 'audit.read', 'timetable.read_published'],
};

export const admin: CurrentUser = {
  id: 1,
  username: 'admin',
  displayName: 'Lê An',
  mustChangePassword: false,
  roles: ['SYSTEM_ADMIN'],
  permissions: ['users.read', 'users.manage', 'system.configure', 'backup.create'],
};

/** The whole application with a simulated API, used the way a person uses it. */
export class AppHarness {
  readonly api: HttpTestingController;
  readonly router: Router;
  readonly page: HTMLElement;
  private readonly fixture: ComponentFixture<App>;

  constructor() {
    // The simulated browser can neither open dialogs nor scroll
    Element.prototype.scrollIntoView ??= () => undefined;
    HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
      this.open = true;
    };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([sessionInterceptor])),
        provideHttpClientTesting(),
        provideRouter(routes, withComponentInputBinding()),
      ],
    });
    this.api = TestBed.inject(HttpTestingController);
    this.router = TestBed.inject(Router);
    this.fixture = TestBed.createComponent(App);
    this.page = this.fixture.nativeElement as HTMLElement;
  }

  /** Waits for the next call to the address, with or without its query, and answers it. */
  async answer(url: string, body: object | null, status = 200, method?: string): Promise<unknown> {
    const call = await vi.waitFor(() => {
      this.fixture.detectChanges();
      return this.api.expectOne(
        (request) =>
          [request.url, request.urlWithParams].includes(url) &&
          (!method || request.method === method),
      );
    });
    call.flush(body, { status, statusText: String(status) });
    return call.request.body;
  }

  problem(url: string, status: number, code: string, errors?: Record<string, string[]>) {
    return this.answer(url, { code, errors }, status);
  }

  shows(text: string): Promise<void> {
    return this.until(() => expect(this.page.textContent).toContain(text));
  }

  /** Waits until the page passes the check. */
  until(check: () => void): Promise<void> {
    return vi.waitFor(() => {
      this.fixture.detectChanges();
      check();
    });
  }

  field<T extends HTMLElement = HTMLInputElement>(id: string): T {
    return this.page.querySelector<T>(`#${id}`)!;
  }

  /** Types into the fields and submits their form. */
  fill(values: Record<string, string>): void {
    let form: HTMLFormElement | null = null;
    for (const [id, value] of Object.entries(values)) {
      const field = this.field(id);
      field.value = value;
      field.dispatchEvent(new Event('input'));
      field.dispatchEvent(new Event('change'));
      form = field.form;
    }
    form!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
  }

  press(label: string): void {
    [...this.page.querySelectorAll('button')]
      .find(
        (button) => (button.getAttribute('aria-label') ?? button.textContent?.trim()) === label,
      )!
      .click();
    this.fixture.detectChanges();
  }

  async openAs(user: CurrentUser, url = '/'): Promise<void> {
    void this.router.navigateByUrl(url);
    await this.answer('/api/auth/me', user);
  }
}
