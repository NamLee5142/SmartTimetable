import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { describeRoles, roleNames } from '../../core/roles';
import { Session } from '../../core/session';
import { Submission } from '../../core/submission';
import { formatDateTime } from '../../shared/date-time';
import { EditDialog } from '../../shared/edit-dialog';
import { Page, Pager } from '../../shared/pager';
import { RecordEditor } from '../../shared/record-editor';
import { TextField } from '../../shared/text-field';
import { Account, AdministrationApi } from './administration.api';

@Component({
  imports: [EditDialog, Pager, ReactiveFormsModule, TextField],
  selector: 'app-accounts',
  styles: `
    td button {
      margin-right: 0.75rem;
    }
  `,
  templateUrl: './accounts.html',
})
export class Accounts {
  private readonly api = inject(AdministrationApi);
  private readonly session = inject(Session);
  protected readonly loading = new Submission();
  protected readonly editor = new RecordEditor<Account>();
  protected readonly passwordEditor = new RecordEditor<Account>();
  protected readonly saved = signal('');
  protected readonly accounts = signal<Page<Account> | null>(null);
  protected readonly page = signal(1);
  /** What the list shows now. The box may already hold something else. */
  protected readonly search = signal('');
  protected readonly describeRoles = describeRoles;
  protected readonly roles = Object.entries(roleNames);

  private readonly builder = inject(NonNullableFormBuilder);
  protected readonly searchForm = this.builder.group({ search: '' });
  protected readonly passwordForm = this.builder.group({ password: '' });
  protected readonly form = this.builder.group({
    username: '',
    displayName: '',
    password: '',
    roles: this.builder.group(
      Object.fromEntries(Object.keys(roleNames).map((role) => [role, false])),
    ),
  });

  constructor() {
    this.show('', 1);
  }

  protected isOwn(account: Account | null): boolean {
    return account?.id === this.session.user()?.id;
  }

  protected stateOf(account: Account): string {
    if (!account.isActive) {
      return 'Đã khóa';
    }
    if (account.lockoutUntil && new Date(account.lockoutUntil) > new Date()) {
      return `Tạm khóa đến ${formatDateTime(account.lockoutUntil)} do nhập sai mật khẩu`;
    }
    return account.mustChangePassword ? 'Chưa đổi mật khẩu tạm' : 'Đang dùng';
  }

  protected show(search: string, page: number): void {
    void this.loading.run(() => this.fetch(search.trim(), page));
  }

  protected add(): void {
    this.form.reset();
    this.form.controls.roles.enable();
    this.saved.set('');
    this.editor.open(null);
  }

  protected edit(account: Account): Promise<void> {
    return this.open(account, this.editor, (current) => {
      this.form.reset({
        displayName: current.displayName,
        roles: Object.fromEntries(current.roles.map((role) => [role, true])),
      });
      const roles = this.form.controls.roles;
      if (this.isOwn(current)) {
        roles.disable();
      } else {
        roles.enable();
      }
    });
  }

  protected editPassword(account: Account): Promise<void> {
    return this.open(account, this.passwordEditor, () => this.passwordForm.reset());
  }

  protected async save(): Promise<void> {
    const { username, displayName, password, roles: chosen } = this.form.getRawValue();
    const roles = Object.keys(chosen).filter((role) => chosen[role]);
    const account = this.editor.record();
    await this.editor.save(
      `tài khoản ${account?.username ?? username.trim()}`,
      () =>
        account
          ? this.api.change(account.id, { displayName, roles, version: account.version })
          : this.api.create({ username, displayName, password, roles }),
      async () => {
        await this.reload();
        if (this.isOwn(account)) {
          // The name is also at the top of the page
          await this.session.refresh();
        }
      },
    );
    this.saved.set(this.editor.saved());
  }

  protected async savePassword(): Promise<void> {
    const account = this.passwordEditor.record()!;
    await this.passwordEditor.save(
      `mật khẩu tạm của ${account.username}`,
      () =>
        this.api.resetPassword(account.id, {
          password: this.passwordForm.getRawValue().password,
          version: account.version,
        }),
      () => this.reload(),
    );
    this.saved.set(this.passwordEditor.saved());
  }

  protected async setActive(account: Account, isActive: boolean): Promise<void> {
    const question = `Khóa tài khoản ${account.username}? Người này bị đăng xuất ngay và không đăng nhập được nữa. Bạn có thể mở lại sau.`;
    if (!isActive && !confirm(question)) {
      return;
    }
    this.saved.set('');
    await this.loading.run(async () => {
      await this.api.setActive(await this.api.account(account.id), isActive);
      await this.reload();
      this.saved.set(`Đã ${isActive ? 'mở lại' : 'khóa'} tài khoản ${account.username}.`);
    });
  }

  /**
   * Starts from the current record. The one in the list is outdated as soon as the person
   * signs in or types a wrong password, which is often why somebody asks for help.
   */
  private async open(
    account: Account,
    editor: RecordEditor<Account>,
    fill: (current: Account) => void,
  ): Promise<void> {
    this.saved.set('');
    await this.loading.run(async () => {
      const current = await this.api.account(account.id);
      fill(current);
      editor.open(current);
    });
  }

  private reload(): Promise<void> {
    return this.fetch(this.search(), this.page());
  }

  private async fetch(search: string, page: number): Promise<void> {
    this.accounts.set(await this.api.accounts(search, page));
    this.search.set(search);
    this.page.set(page);
  }
}
