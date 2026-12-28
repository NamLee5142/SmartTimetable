import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Session } from '../core/session';
import { Submission } from '../core/submission';
import { navigation } from './navigation';

/** The frame around every page of the application: name, navigation and account. */
@Component({
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  selector: 'app-shell',
  styleUrl: './shell.scss',
  templateUrl: './shell.html',
})
export class Shell {
  private readonly router = inject(Router);
  protected readonly session = inject(Session);
  protected readonly submission = new Submission();
  protected readonly items = computed(() =>
    navigation.filter((item) => !item.permission || this.session.can(item.permission)),
  );

  protected async logout(): Promise<void> {
    await this.submission.run(async () => {
      await this.session.logout();
      await this.router.navigateByUrl('/login');
    });
  }
}
