import { Component, input } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';

export interface Option {
  value: string;
  label: string;
}

/** A labelled list of choices. Screen readers announce its hint and error. */
@Component({
  imports: [ReactiveFormsModule],
  selector: 'app-select-field',
  template: `
    <label [for]="name()">{{ label() }}</label>
    <select
      [id]="name()"
      [formControl]="control()"
      [attr.aria-invalid]="error() ? true : null"
      [attr.aria-describedby]="error() ? name() + '-error' : hint() ? name() + '-hint' : null"
    >
      @if (empty()) {
        <option value="">{{ empty() }}</option>
      }
      @for (option of options(); track option.value) {
        <option [value]="option.value">{{ option.label }}</option>
      }
    </select>
    @if (error()) {
      <p class="field-error" [id]="name() + '-error'">{{ error() }}</p>
    } @else if (hint()) {
      <p class="field-hint" [id]="name() + '-hint'">{{ hint() }}</p>
    }
  `,
})
export class SelectField {
  readonly name = input.required<string>();
  readonly label = input.required<string>();
  readonly control = input.required<FormControl<string>>();
  readonly options = input.required<readonly Option[]>();
  /** The text of the choice without a value. Left out when something has to be chosen. */
  readonly empty = input('');
  readonly hint = input('');
  readonly error = input<string>();
}
