import { Component, computed, input, output } from '@angular/core';

export const pageSize = 50;

/** One page of a long list, as the API answers it. */
export interface Page<T> {
  items: T[];
  total: number;
}

/** Shows which part of a long list is on the screen and leads to the other parts. */
@Component({
  selector: 'app-pager',
  styles: `
    nav {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.75rem;
      margin-bottom: 1.5rem;
    }

    p {
      margin: 0;
    }
  `,
  template: `
    <nav aria-label="Chuyển trang">
      <p role="status">{{ range() }}</p>
      @if (total() > size) {
        <button
          type="button"
          class="secondary"
          [disabled]="busy() || page() === 1"
          (click)="pageChange.emit(page() - 1)"
        >
          Trang trước
        </button>
        <button
          type="button"
          class="secondary"
          [disabled]="busy() || page() * size >= total()"
          (click)="pageChange.emit(page() + 1)"
        >
          Trang sau
        </button>
      }
    </nav>
  `,
})
export class Pager {
  /** Counted from 1. */
  readonly page = input.required<number>();
  readonly total = input.required<number>();
  readonly busy = input(false);
  /** What is counted, for example "tài khoản". */
  readonly unit = input.required<string>();
  readonly pageChange = output<number>();

  protected readonly size = pageSize;
  protected readonly range = computed(() => {
    const first = (this.page() - 1) * pageSize + 1;
    const last = Math.min(this.page() * pageSize, this.total());
    return this.total() > pageSize
      ? `${first}–${last} trong ${this.total()} ${this.unit()}`
      : `${this.total()} ${this.unit()}`;
  });
}
