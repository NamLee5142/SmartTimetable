import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Session } from '../../core/session';
import { Submission } from '../../core/submission';
import { TextField } from '../../shared/text-field';

/** Creates the first administrator of a new installation. */
@Component({
  imports: [ReactiveFormsModule, TextField],
  selector: 'app-setup',
  templateUrl: './setup.html',
})
export class Setup {
  private readonly router = inject(Router);
  private readonly session = inject(Session);
  protected readonly submission = new Submission();
  protected readonly form = inject(NonNullableFormBuilder).group({
    displayName: '',
    username: '',
    password: '',
    repeatedPassword: '',
  });

  protected async submit(): Promise<void> {
    const { repeatedPassword, ...details } = this.form.getRawValue();
    if (details.password !== repeatedPassword) {
      this.submission.show('Hãy sửa các ô được đánh dấu.', {
        repeatedPassword: 'Hai mật khẩu chưa giống nhau.',
      });
      return;
    }

    const error = await this.submission.run(async () => {
      await this.session.setUp(details);
      await this.session.login(details.username, details.password);
      await this.router.navigateByUrl('/');
    });
    if (error && this.session.stage() !== 'setup') {
      // The account exists, only the login after it failed
      await this.router.navigateByUrl('/login');
    } else if (error?.code === 'setup_already_completed') {
      await this.submission.run(async () => {
        await this.session.refresh();
        await this.router.navigateByUrl('/');
      });
    }
  }
}
