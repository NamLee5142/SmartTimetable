import { Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';

/** Shown when the application cannot ask the API who is signed in. */
@Component({
  selector: 'app-unavailable',
  template: `
    <main class="card">
      <p class="brand">SmartTimetable</p>
      <h1>Không kết nối được</h1>
      <p>Trang này chưa liên lạc được với SmartTimetable. Hãy kiểm tra máy chủ rồi thử lại.</p>
      <button type="button" class="primary" [disabled]="busy()" (click)="retry()">Thử lại</button>
    </main>
  `,
})
export class Unavailable {
  private readonly router = inject(Router);
  protected readonly busy = signal(false);

  protected async retry(): Promise<void> {
    this.busy.set(true);
    try {
      await this.router.navigateByUrl('/');
    } finally {
      this.busy.set(false);
    }
  }
}
