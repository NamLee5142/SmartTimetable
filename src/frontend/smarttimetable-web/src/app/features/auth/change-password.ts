import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Session } from '../../core/session';
import { Submission } from '../../core/submission';
import { TextField } from '../../shared/text-field';

/** Used by choice, and required after somebody else has set the password. */
@Component({
  imports: [ReactiveFormsModule, RouterLink, TextField],
  selector: 'app-change-password',
  templateUrl: './change-password.html',
})
export class ChangePassword {
  private readonly router = inject(Router);
  protected readonly session = inject(Session);
  protected readonly required = this.session.stage() === 'password-change';
  protected readonly submission = new Submission();
  protected readonly form = inject(NonNullableFormBuilder).group({
    currentPassword: '',
    newPassword: '',
    repeatedPassword: '',
  });

  protected async submit(): Promise<void> {
    const { currentPassword, newPassword, repeatedPassword } = this.form.getRawValue();
    if (newPassword !== repeatedPassword) {
      this.submission.show('Hãy sửa các ô được đánh dấu.', {
        repeatedPassword: 'Hai mật khẩu chưa giống nhau.',
      });
      return;
    }

    await this.submission.run(async () => {
      await this.session.changePassword(currentPassword, newPassword);
      await this.router.navigateByUrl('/');
    });
  }

  protected async logout(): Promise<void> {
    await this.submission.run(async () => {
      await this.session.logout();
      await this.router.navigateByUrl('/login');
    });
  }
}
