import { Component, input } from '@angular/core';
import { IsActiveMatchOptions, RouterLink, RouterLinkActive } from '@angular/router';

export interface Tab {
  path: string;
  label: string;
}

/** Links between pages that belong together. */
@Component({
  imports: [RouterLink, RouterLinkActive],
  selector: 'app-tabs',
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
    <nav [attr.aria-label]="label()">
      <ul>
        @for (tab of tabs(); track tab.path) {
          <li>
            <a
              [routerLink]="tab.path"
              routerLinkActive="active"
              ariaCurrentWhenActive="page"
              [routerLinkActiveOptions]="samePath"
              >{{ tab.label }}</a
            >
          </li>
        }
      </ul>
    </nav>
  `,
})
export class Tabs {
  readonly label = input.required<string>();
  readonly tabs = input.required<readonly Tab[]>();

  protected readonly samePath: IsActiveMatchOptions = {
    paths: 'exact',
    queryParams: 'ignored',
    matrixParams: 'ignored',
    fragment: 'ignored',
  };
}
