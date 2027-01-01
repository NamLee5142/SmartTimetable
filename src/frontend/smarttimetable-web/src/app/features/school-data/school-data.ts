import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

/** The frame around the lists of school data. */
@Component({
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  selector: 'app-school-data',
  styles: `
    ul {
      display: flex;
      flex-wrap: wrap;
      gap: 0.25rem;
      margin: 0 0 1.25rem;
      padding: 0;
      list-style: none;
      border-bottom: 1px solid var(--border);
    }

    a {
      display: block;
      padding: 0.5rem 1rem;
      color: inherit;
      text-decoration: none;
      border-bottom: 3px solid transparent;

      &:hover {
        background: var(--accent-soft);
      }

      &.active {
        color: var(--accent);
        font-weight: 600;
        border-color: var(--accent);
      }
    }
  `,
  template: `
    <nav aria-label="Dữ liệu trường">
      <ul>
        @for (tab of tabs; track tab.path) {
          <li>
            <a [routerLink]="tab.path" routerLinkActive="active" ariaCurrentWhenActive="page">{{
              tab.label
            }}</a>
          </li>
        }
      </ul>
    </nav>
    <router-outlet />
  `,
})
export class SchoolData {
  protected readonly tabs = [
    { path: 'subjects', label: 'Môn học' },
    { path: 'rooms', label: 'Phòng' },
    { path: 'teachers', label: 'Giáo viên' },
    { path: 'classes', label: 'Lớp' },
  ];
}
