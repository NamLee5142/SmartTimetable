import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Session } from '../../core/session';
import { Submission } from '../../core/submission';
import { TextField } from '../../shared/text-field';

@Component({
  imports: [ReactiveFormsModule, TextField],
  selector: 'app-login',
  templateUrl: './login.html',
})
export class Login {
  private readonly router = inject(Router);
  protected readonly session = inject(Session);
  protected readonly submission = new Submission();
  protected readonly form = inject(NonNullableFormBuilder).group({ username: '', password: '' });

  protected async submit(): Promise<void> {
    const { username, password } = this.form.getRawValue();
    if (!username.trim() || !password) {
      this.submission.show('Hãy nhập tên đăng nhập và mật khẩu.');
      return;
    }

    await this.submission.run(async () => {
      await this.session.login(username, password);
      await this.router.navigateByUrl('/');
    });
  }
}
