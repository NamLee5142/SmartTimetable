import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Submission } from '../../core/submission';
import { formatDate, SchoolCalendarApi, SchoolYear } from './school-calendar.api';

@Component({
  imports: [RouterLink],
  selector: 'app-school-years',
  template: `
    <div class="page-head">
      <h1>Năm học</h1>
      <a class="primary" routerLink="/school-years/new">Thêm năm học</a>
    </div>
    @if (loading.message()) {
      <p class="alert" role="alert">{{ loading.message() }}</p>
    }
    @for (year of years(); track year.id) {
      <section class="panel">
        <div class="page-head">
          <h2>{{ year.name }}</h2>
          <a
            [routerLink]="['/school-years', year.id]"
            [attr.aria-label]="'Sửa năm học ' + year.name"
            >Sửa, thêm học kỳ</a
          >
        </div>
        <p class="muted">
          {{ formatDate(year.startDate) }} – {{ formatDate(year.endDate) }} (dự kiến)
          @if (!year.isActive) {
            · Đã ngưng dùng
          }
        </p>
        <ul>
          @for (semester of year.semesters; track semester.id) {
            <li>
              <a [routerLink]="['/semesters', semester.id]">{{ semester.name }}</a>
              <span class="muted">
                {{ formatDate(semester.startDate) }} – {{ formatDate(semester.endDate) }}
              </span>
            </li>
          } @empty {
            <li>Chưa có học kỳ.</li>
          }
        </ul>
      </section>
    } @empty {
      @if (years()) {
        <p>Chưa có năm học nào. Hãy thêm năm học đầu tiên để bắt đầu.</p>
      }
    }
  `,
})
export class SchoolYears {
  protected readonly loading = new Submission();
  protected readonly years = signal<SchoolYear[] | null>(null);
  protected readonly formatDate = formatDate;

  constructor() {
    const api = inject(SchoolCalendarApi);
    void this.loading.run(async () => this.years.set(await api.years()));
  }
}
