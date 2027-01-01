import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Page, pageSize } from '../../shared/pager';

export interface Account {
  id: number;
  username: string;
  displayName: string;
  isActive: boolean;
  /** The person still uses a password chosen by an administrator. */
  mustChangePassword: boolean;
  /** Set after too many wrong passwords. May lie in the past. */
  lockoutUntil: string | null;
  roles: string[];
  version: number;
}

export interface NewAccount {
  username: string;
  displayName: string;
  password: string;
  roles: string[];
}

export interface AuditEntry {
  id: number;
  occurredAt: string;
  actorUsername: string | null;
  action: string;
  entityType: string | null;
  entityId: number | null;
  entityName: string | null;
  /** JSON, or empty when the action has no values. */
  oldValue: string | null;
  newValue: string | null;
  reason: string | null;
}

/** The names of records by their type and id. */
export type RecordNames = Record<string, Record<string, string>>;

export interface AuditPage extends Page<AuditEntry> {
  names: RecordNames;
}

/** Empty texts do not limit the list. */
export interface AuditFilter {
  action: string;
  /** The first moment that is shown. */
  from: string;
  /** The first moment that is no longer shown. */
  until: string;
}

/** Accounts and the audit log. */
@Service()
export class AdministrationApi {
  private readonly http = inject(HttpClient);

  accounts(search: string, page: number): Promise<Page<Account>> {
    return this.page('/api/users', { search }, page);
  }

  account(id: number): Promise<Account> {
    return firstValueFrom(this.http.get<Account>(`/api/users/${id}`));
  }

  async create(account: NewAccount): Promise<void> {
    await firstValueFrom(this.http.post('/api/users', account));
  }

  async change(
    id: number,
    values: Pick<Account, 'displayName' | 'roles' | 'version'>,
  ): Promise<void> {
    await firstValueFrom(this.http.put(`/api/users/${id}`, values));
  }

  async resetPassword(id: number, values: { password: string; version: number }): Promise<void> {
    await firstValueFrom(this.http.post(`/api/users/${id}/reset-password`, values));
  }

  async setActive({ id, version }: Account, isActive: boolean): Promise<void> {
    const action = isActive ? 'activate' : 'deactivate';
    await firstValueFrom(this.http.post(`/api/users/${id}/${action}`, { version }));
  }

  auditLog(filter: AuditFilter, page: number): Promise<AuditPage> {
    return this.page('/api/audit-logs', { ...filter }, page);
  }

  private page<T>(url: string, filter: Record<string, string>, page: number): Promise<T> {
    const limits = Object.entries(filter).filter(([, value]) => value);
    return firstValueFrom(
      this.http.get<T>(url, { params: { ...Object.fromEntries(limits), page, pageSize } }),
    );
  }
}
