import {
  afterNextRender,
  Component,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  Injector,
  input,
  output,
  viewChild,
} from '@angular/core';
import { FormGroupDirective } from '@angular/forms';
import { Submission } from '../core/submission';

/**
 * A form on top of the page. Put [formGroup] and (ngSubmit) on this element and the fields inside.
 * It is open for as long as it exists.
 */
@Component({
  selector: 'app-edit-dialog',
  styles: `
    dialog {
      width: min(32rem, 100% - 2rem);
      padding: 1.25rem 1.5rem 0;
      /* Fields that get the focus stay above the buttons */
      scroll-padding-bottom: 8rem;
      color: inherit;
      border: 1px solid var(--border);
      border-radius: 0.5rem;
    }

    dialog::backdrop {
      background: rgb(28 36 48 / 45%);
    }

    form {
      margin-bottom: 0;
    }

    .actions {
      display: flex;
      gap: 0.75rem;
      position: sticky;
      bottom: 0;
      padding-block: 0.75rem 1.25rem;
      background: var(--surface);
      border-top: 1px solid var(--border);
    }
  `,
  template: `
    <dialog #dialog aria-labelledby="dialog-title" (cancel)="$event.preventDefault(); cancel()">
      <h2 id="dialog-title">{{ title() }}</h2>
      <form>
        @if (submission().message()) {
          <p class="alert" role="alert">{{ submission().message() }}</p>
        }
        <ng-content />
        <div class="actions">
          <button type="submit" class="primary" [disabled]="submission().busy()">Lưu</button>
          <button type="button" class="secondary" (click)="cancel()">Hủy</button>
        </div>
      </form>
    </dialog>
  `,
})
export class EditDialog {
  readonly title = input.required<string>();
  readonly submission = input.required<Submission>();
  readonly closed = output();

  private readonly form = inject(FormGroupDirective);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  constructor() {
    // Closing by removing the element does not return the focus by itself
    const opener = document.activeElement;
    afterNextRender(() => this.dialog().nativeElement.showModal());
    const injector = inject(Injector);
    effect(() => {
      if (Object.keys(this.submission().fields()).length > 0) {
        afterNextRender(() => this.showFirstError(), { injector });
      }
    });
    inject(DestroyRef).onDestroy(() => {
      if (opener instanceof HTMLElement) {
        opener.focus();
      }
    });
  }

  /** In a long form the wrong field may be out of sight. */
  private showFirstError(): void {
    const dialog = this.dialog().nativeElement;
    dialog.querySelector<HTMLElement>('[aria-invalid]')?.focus();
    dialog.querySelector('.field-error')?.scrollIntoView({ block: 'nearest' });
  }

  protected cancel(): void {
    if (!this.form.dirty || confirm('Bạn có thay đổi chưa lưu. Bỏ các thay đổi này?')) {
      this.closed.emit();
    }
  }
}
