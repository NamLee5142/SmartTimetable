import { signal } from '@angular/core';
import { ApiError, describeError } from './api-error';

/** Runs the action of a form once at a time and keeps the errors to show. */
export class Submission {
  readonly busy = signal(false);
  readonly message = signal('');
  readonly fields = signal<Record<string, string>>({});

  /** @returns The error, or nothing when the action succeeded or was already running. */
  async run(action: () => Promise<void>): Promise<ApiError | undefined> {
    if (this.busy()) {
      return undefined;
    }
    this.busy.set(true);
    this.show('');
    try {
      await action();
      return undefined;
    } catch (error) {
      const described = describeError(error);
      this.show(described.message, described.fields);
      return described;
    } finally {
      this.busy.set(false);
    }
  }

  show(message: string, fields: Record<string, string> = {}): void {
    this.message.set(message);
    this.fields.set(fields);
  }
}
