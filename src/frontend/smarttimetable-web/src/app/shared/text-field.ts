import { Component, input } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';

/** A labelled text box. Screen readers announce its hint and error. */
@Component({
  imports: [ReactiveFormsModule],
  selector: 'app-text-field',
  template: `
    <label [for]="name()">{{ label() }}</label>
    <input
      [id]="name()"
      [type]="type()"
      [autocomplete]="autocomplete()"
      [formControl]="control()"
      [attr.aria-invalid]="error() ? true : null"
      [attr.aria-describedby]="error() ? name() + '-error' : hint() ? name() + '-hint' : null"
      autocapitalize="none"
      spellcheck="false"
    />
    @if (error()) {
      <p class="field-error" [id]="name() + '-error'">{{ error() }}</p>
    } @else if (hint()) {
      <p class="field-hint" [id]="name() + '-hint'">{{ hint() }}</p>
    }
  `,
})
export class TextField {
  readonly name = input.required<string>();
  readonly label = input.required<string>();
  readonly control = input.required<FormControl<string>>();
  readonly autocomplete = input('off');
  readonly type = input<'text' | 'password' | 'date' | 'number'>('text');
  readonly hint = input('');
  readonly error = input<string>();
}

/** What was typed into a number field, or nothing when it is empty. */
export function toNumber(text: string): number | null {
  return text ? Number(text) : null;
}
