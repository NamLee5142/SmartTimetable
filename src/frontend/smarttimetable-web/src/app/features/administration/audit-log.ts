import { Component, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Submission } from '../../core/submission';
import { formatDateTime, startOfDay } from '../../shared/date-time';
import { Pager } from '../../shared/pager';
import { SelectField } from '../../shared/select-field';
import { TextField } from '../../shared/text-field';
import { AdministrationApi, AuditFilter, AuditPage } from './administration.api';
import { actionNames, describeValues } from './audit-texts';

/** Who did what and when. Nobody can change these records. */
@Component({
  imports: [Pager, ReactiveFormsModule, SelectField, TextField],
  selector: 'app-audit-log',
  styles: `
    td {
      vertical-align: top;
    }

    .time {
      white-space: nowrap;
    }

    ul {
      margin: 0;
      padding-left: 1.1rem;
    }

    summary {
      color: var(--accent);
      cursor: pointer;
    }
  `,
  template: `
    <h1>Nhật ký</h1>
    <p class="muted">
      Ghi lại ai đã làm gì và lúc nào, mới nhất ở trên. Không ai sửa được nhật ký.
    </p>
    @if (loading.message()) {
      <p class="alert" role="alert">{{ loading.message() }}</p>
    }
    <form class="filters" role="search" [formGroup]="form" (ngSubmit)="search()">
      <div>
        <app-select-field
          name="action"
          label="Thao tác"
          empty="Tất cả"
          [options]="actions"
          [control]="form.controls.action"
        />
      </div>
      <div>
        <app-text-field name="from" label="Từ ngày" type="date" [control]="form.controls.from" />
      </div>
      <div>
        <app-text-field name="to" label="Đến hết ngày" type="date" [control]="form.controls.to" />
      </div>
      <button type="submit" class="secondary" [disabled]="loading.busy()">Lọc</button>
    </form>
    @if (log(); as found) {
      @if (found.items.length > 0) {
        <div class="scroll">
          <table class="records">
            <thead>
              <tr>
                <th scope="col">Thời gian</th>
                <th scope="col">Người thực hiện</th>
                <th scope="col">Thao tác</th>
                <th scope="col">Đối tượng</th>
                <th scope="col">Chi tiết</th>
              </tr>
            </thead>
            <tbody>
              @for (row of rows(); track row.id) {
                <tr>
                  <td class="time">{{ row.time }}</td>
                  <td>{{ row.actor }}</td>
                  <td>{{ row.action }}</td>
                  <td>{{ row.entity }}</td>
                  <td>
                    @if (row.lines.length > 3) {
                      <details>
                        <summary>Xem {{ row.lines.length }} mục</summary>
                        <ul>
                          @for (line of row.lines; track $index) {
                            <li>{{ line }}</li>
                          }
                        </ul>
                      </details>
                    } @else {
                      @for (line of row.lines; track $index) {
                        <div>{{ line }}</div>
                      }
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else {
        <p>Không có thao tác nào phù hợp.</p>
      }
      <app-pager
        unit="thao tác"
        [page]="page()"
        [total]="found.total"
        [busy]="loading.busy()"
        (pageChange)="show(filter, $event)"
      />
    }
  `,
})
export class AuditLog {
  private readonly api = inject(AdministrationApi);
  protected readonly loading = new Submission();
  protected readonly log = signal<AuditPage | null>(null);
  protected readonly page = signal(1);
  protected readonly actions = Object.entries(actionNames).map(([value, label]) => ({
    value,
    label,
  }));
  protected readonly form = inject(NonNullableFormBuilder).group({ action: '', from: '', to: '' });
  /** What the list shows now. The form may already hold something else. */
  protected filter: AuditFilter = { action: '', from: '', until: '' };

  protected readonly rows = computed(() =>
    (this.log()?.items ?? []).map((entry) => ({
      id: entry.id,
      time: formatDateTime(entry.occurredAt),
      // A wrong password does not tell who typed it
      actor: entry.actorUsername ?? 'Không xác định',
      action: actionNames[entry.action] ?? entry.action,
      entity: entry.entityName ?? '',
      lines: [
        ...describeValues(entry, this.log()!.names),
        ...(entry.reason ? [`Lý do: ${entry.reason}`] : []),
      ],
    })),
  );

  constructor() {
    this.show(this.filter, 1);
  }

  protected search(): void {
    const { action, from, to } = this.form.getRawValue();
    this.show({ action, from: from && startOfDay(from), until: to && startOfDay(to, 1) }, 1);
  }

  protected show(filter: AuditFilter, page: number): void {
    void this.loading.run(async () => {
      this.log.set(await this.api.auditLog(filter, page));
      this.filter = filter;
      this.page.set(page);
    });
  }
}
