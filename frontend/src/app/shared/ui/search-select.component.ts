import { Component, computed, forwardRef, input, signal } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

export interface SearchOption {
  value: string;
  label: string;
}

@Component({
  selector: 'app-search-select',
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => SearchSelectComponent), multi: true }],
  template: `
    @if (options().length > 8) {
      <label class="search">
        <span class="sr-only">Filter {{ label() }} options</span>
        <input type="search" [placeholder]="'Filter ' + label().toLowerCase() + ' options'"
          [disabled]="disabled()" [value]="query()" (input)="filter($event)" />
      </label>
    }
    <label>
      {{ label() }}
      <select [disabled]="disabled()" [required]="required()" [attr.aria-invalid]="invalid() ? 'true' : null"
        (change)="choose($event)" (blur)="markTouched()">
        <option value="" [selected]="!value()">{{ placeholder() }}</option>
        @for (option of visible(); track option.value) {
          <option [value]="option.value" [selected]="option.value === value()">{{ option.label }}</option>
        }
      </select>
    </label>
    @if (query()) {
      <small aria-live="polite">{{ matchCount() }} matching options</small>
    }
  `,
  styles: `
    :host, label { display: grid; gap: var(--space-1); min-inline-size: 0; }
    .search input { min-block-size: var(--height-button-sm); }
    :host(.ng-invalid.ng-touched) select { border-color: var(--danger); }
  `,
})
export class SearchSelectComponent implements ControlValueAccessor {
  readonly label = input.required<string>();
  readonly options = input.required<readonly SearchOption[]>();
  readonly placeholder = input('Select an option');
  readonly required = input(false);
  protected readonly query = signal('');
  protected readonly disabled = signal(false);
  protected readonly value = signal('');
  protected readonly invalid = signal(false);
  private readonly matches = computed(() => {
    const term = this.query().trim().toLocaleLowerCase();
    return this.options().filter(item => item.label.toLocaleLowerCase().includes(term));
  });
  protected readonly matchCount = computed(() => this.matches().length);
  protected readonly visible = computed(() => {
    const matches = this.matches();
    const selected = this.options().find(option => option.value === this.value());
    return selected && !matches.includes(selected) ? [selected, ...matches] : matches;
  });
  private onChange: (value: string) => void = () => {};
  private onTouched: () => void = () => {};

  writeValue(value: string | null): void { this.value.set(value ?? ''); this.invalid.set(false); }
  registerOnChange(callback: (value: string) => void): void { this.onChange = callback; }
  registerOnTouched(callback: () => void): void { this.onTouched = callback; }
  setDisabledState(disabled: boolean): void { this.disabled.set(disabled); }

  protected filter(event: Event): void { this.query.set((event.target as HTMLInputElement).value); }

  protected choose(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.value.set(value);
    this.invalid.set(this.required() && !value);
    this.onChange(value);
  }

  protected markTouched(): void {
    this.invalid.set(this.required() && !this.value());
    this.onTouched();
  }
}
