import { signal } from '@angular/core';
import { Submission } from '../core/submission';

/** The dialog of a list: which record it shows, and what happened when it was saved. */
export class RecordEditor<T> {
  readonly submission = new Submission();
  readonly isOpen = signal(false);
  /** Empty while a new record is typed. */
  readonly record = signal<T | null>(null);
  readonly saved = signal('');

  open(record: T | null): void {
    this.submission.show('');
    this.saved.set('');
    this.record.set(record);
    this.isOpen.set(true);
  }

  close(): void {
    this.isOpen.set(false);
  }

  /**
   * Stays open when the record could not be saved, and until the list is up to date. Otherwise somebody
   * could open an outdated record and be told that another person had changed it.
   */
  async save(
    name: string,
    store: () => Promise<void>,
    reload: () => Promise<unknown>,
  ): Promise<void> {
    await this.submission.run(async () => {
      await store();
      await reload();
      this.close();
      this.saved.set(`Đã lưu ${name}.`);
    });
  }
}
