import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Service, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface CurrentUser {
  id: number;
  username: string;
  displayName: string;
  mustChangePassword: boolean;
  roles: string[];
  permissions: string[];
}

export interface SetupDetails {
  username: string;
  displayName: string;
  password: string;
}

/** What the person has to do before the application can be used. */
export type Stage = 'setup' | 'signed-out' | 'password-change' | 'ready';

/** The signed-in person. The cookie itself is not readable here, so the API is asked. */
@Service()
export class Session {
  private readonly http = inject(HttpClient);
  private readonly currentUser = signal<CurrentUser | null>(null);
  private readonly setupRequired = signal(false);
  private readonly endedByServer = signal(false);
  private loading?: Promise<void>;

  readonly user = this.currentUser.asReadonly();
  readonly expired = this.endedByServer.asReadonly();
  readonly stage = computed<Stage>(() => {
    const user = this.currentUser();
    if (user) {
      return user.mustChangePassword ? 'password-change' : 'ready';
    }
    return this.setupRequired() ? 'setup' : 'signed-out';
  });

  /** Hides what a person cannot use. The API makes the real decision for every call. */
  can(permission: string): boolean {
    return this.currentUser()?.permissions.includes(permission) ?? false;
  }

  /** Asks the API once. A failed attempt can be repeated. */
  load(): Promise<void> {
    return (this.loading ??= this.refresh().catch((error: unknown) => {
      this.loading = undefined;
      throw error;
    }));
  }

  async refresh(): Promise<void> {
    try {
      this.currentUser.set(await firstValueFrom(this.http.get<CurrentUser>('/api/auth/me')));
    } catch (error) {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
        throw error;
      }
      const setup = await firstValueFrom(this.http.get<{ required: boolean }>('/api/setup'));
      this.currentUser.set(null);
      this.setupRequired.set(setup.required);
    }
  }

  async setUp(details: SetupDetails): Promise<void> {
    await firstValueFrom(this.http.post('/api/setup', details));
    this.setupRequired.set(false);
  }

  async login(username: string, password: string): Promise<void> {
    await firstValueFrom(this.http.post('/api/auth/login', { username, password }));
    await this.refresh();
    this.endedByServer.set(false);
  }

  async changePassword(currentPassword: string, newPassword: string): Promise<void> {
    await firstValueFrom(
      this.http.post('/api/auth/change-password', { currentPassword, newPassword }),
    );
    await this.refresh();
  }

  async logout(): Promise<void> {
    await firstValueFrom(this.http.post('/api/auth/logout', null));
    this.currentUser.set(null);
  }

  /** The API no longer accepts the session, for example after an administrator ended it. */
  expire(): void {
    this.currentUser.set(null);
    this.endedByServer.set(true);
  }
}
