import { CommonModule } from '@angular/common';
import { Component, EventEmitter, Input, Output, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { catchError, of } from 'rxjs';
import { IconComponent } from '../../shared/ui/icon.component';
import { ModalDialogDirective } from '../../shared/ui/modal-dialog.directive';
import { ApiClient } from '../../core/api/api-client.service';

export type M03ContextResource = 'customer' | 'site' | 'contact' | 'supplier' | 'product';
export type M03ContextFieldType = 'text' | 'email' | 'number' | 'date' | 'select' | 'checkbox' | 'json';
export interface M03ContextField {
  key: string;
  label: string;
  type?: M03ContextFieldType;
  required?: boolean;
  min?: number;
  options?: string[];
}

const RESOURCE_CONFIG: Record<M03ContextResource, {
  title: string;
  endpoint: string;
  fields: M03ContextField[];
}> = {
  customer: {
    title: 'Customer',
    endpoint: '/m03/parties',
    fields: [
      { key: 'legalName', label: 'Legal name', required: true },
      { key: 'partyType', label: 'Party type', type: 'select', required: true, options: ['Business', 'Individual', 'Institution'] },
      { key: 'gstin', label: 'GSTIN' },
      { key: 'city', label: 'City' },
      { key: 'stateCode', label: 'GST state code' },
      { key: 'creditLimit', label: 'Credit limit', type: 'number', required: true, min: 0 },
      { key: 'creditDays', label: 'Credit days', type: 'number', required: true, min: 0 },
      { key: 'creditPolicy', label: 'Credit policy', type: 'select', required: true, options: ['Warn', 'SoftBlock', 'HardBlock'] },
      { key: 'creditStatus', label: 'Credit status', type: 'select', required: true, options: ['Active', 'OnHold', 'Blocked'] },
    ],
  },
  site: {
    title: 'Customer site',
    endpoint: '/m03/sites',
    fields: [
      { key: 'name', label: 'Site name', required: true },
      { key: 'address', label: 'Address', required: true },
      { key: 'city', label: 'City', required: true },
      { key: 'stateCode', label: 'GST state code', required: true },
    ],
  },
  contact: {
    title: 'Contact',
    endpoint: '/m03/contacts',
    fields: [
      { key: 'name', label: 'Name', required: true },
      { key: 'role', label: 'Role', required: true },
      { key: 'email', label: 'Email', type: 'email' },
      { key: 'mobile', label: 'Mobile (+country code)' },
    ],
  },
  supplier: {
    title: 'Supplier',
    endpoint: '/m03/parties',
    fields: [
      { key: 'legalName', label: 'Legal name', required: true },
      { key: 'partyType', label: 'Party type', type: 'select', required: true, options: ['Business', 'Individual', 'Institution'] },
      { key: 'gstin', label: 'GSTIN' },
      { key: 'city', label: 'City' },
      { key: 'stateCode', label: 'GST state code' },
      { key: 'isMsme', label: 'MSME / Udyam', type: 'checkbox' },
      { key: 'udyamNumber', label: 'Udyam number' },
      { key: 'tdsCategory', label: 'TDS category' },
      { key: 'creditLimit', label: 'Credit limit', type: 'number', required: true, min: 0 },
      { key: 'creditDays', label: 'Credit days', type: 'number', required: true, min: 0 },
      { key: 'creditPolicy', label: 'Credit policy', type: 'select', required: true, options: ['Warn', 'SoftBlock', 'HardBlock'] },
      { key: 'creditStatus', label: 'Credit status', type: 'select', required: true, options: ['Active', 'OnHold', 'Blocked'] },
    ],
  },
  product: {
    title: 'Product',
    endpoint: '/m03/products',
    fields: [
      { key: 'code', label: 'Product code (generated if blank)' },
      { key: 'name', label: 'Product name', required: true },
      { key: 'category', label: 'Category', required: true },
      { key: 'hsnCode', label: 'HSN code', required: true },
      { key: 'baseUnitCode', label: 'Base unit code', required: true },
      { key: 'categoryAttributesJson', label: 'Category attributes (JSON)', type: 'json', required: true },
      { key: 'qualityReference', label: 'Quality reference' },
      { key: 'traceable', label: 'Traceable', type: 'checkbox' },
    ],
  },
};

@Component({
  selector: 'app-m03-create-in-context-drawer',
  standalone: true,
  imports: [CommonModule, FormsModule, IconComponent, ModalDialogDirective],
  template: `
    @if (open) {
      <dialog appModal class="drawer" [attr.aria-label]="'Create ' + config.title"
        (cancel)="$event.preventDefault(); close()" (dismiss)="close()">
        <header>
          <h2>Create {{ config.title }}</h2>
          <button type="button" class="crystal-icon-button" (click)="close()" aria-label="Close"><app-icon name="close" /></button>
        </header>
        <p class="hint">The parent form remains open. The new record will be selected after it is saved.</p>
        @if (error) { <p role="alert" class="error">{{ error }}</p> }
        <form #masterForm="ngForm" (ngSubmit)="masterForm.valid && save()">
          @for (field of config.fields; track field.key) {
            @if (field.type === 'checkbox') {
              <label class="check-field">
                <input type="checkbox" [name]="field.key" [(ngModel)]="values[field.key]" />
                {{ field.label }}
              </label>
            } @else if (field.type === 'select') {
              <label>{{ field.label }}
                <select [name]="field.key" [(ngModel)]="values[field.key]" [required]="!!field.required">
                  <option value="">Select…</option>
                  @for (option of field.options ?? []; track option) { <option [value]="option">{{ option }}</option> }
                </select>
              </label>
            } @else if (field.type === 'json') {
              <label>{{ field.label }}
                <textarea [name]="field.key" [(ngModel)]="values[field.key]" [required]="!!field.required" rows="4"></textarea>
              </label>
            } @else {
              <label>{{ field.label }}
                <input [type]="field.type ?? 'text'" [name]="field.key"
                  [(ngModel)]="values[field.key]" [required]="!!field.required" [min]="field.min ?? null" />
              </label>
            }
          }
          <footer>
            <button type="button" class="secondary" (click)="close()">Cancel</button>
            <button type="submit" [disabled]="saving || masterForm.invalid">{{ saving ? 'Saving…' : 'Save and select' }}</button>
          </footer>
        </form>
      </dialog>
    }
  `,
  styles: `
    :host { display: contents; }
    .drawer {
      background: var(--surface); border: 0; box-sizing: border-box; box-shadow: var(--shadow-xl);
      color: inherit; height: 100dvh; inset: 0 0 0 auto; margin: 0 0 0 auto; max-height: none; max-width: none;
      overflow-y: auto; overscroll-behavior: contain; padding: var(--page-padding);
      position: fixed; width: min(100%, 32rem);
    }
    .drawer::backdrop { background: var(--overlay); }
    header, footer { align-items: center; display: flex; gap: var(--space-3); justify-content: space-between; }
    header { position: sticky; top: 0; background: var(--surface); padding-block: var(--space-2); border-bottom: 1px solid var(--border-default); }
    .hint { color: var(--text-secondary); margin-block: var(--space-3); }
    form { display: grid; gap: var(--space-4); }
    label { display: grid; gap: var(--space-1); }
    .check-field { align-items: center; display: flex; gap: var(--space-2); }
    .error { background: var(--danger-light); border-radius: var(--radius-md); color: var(--danger); padding: var(--space-3); }
    footer { justify-content: end; margin-top: var(--space-2); }
  `,
})
export class M03CreateInContextDrawerComponent {
  private readonly api = inject(ApiClient);

  @Input({ required: true }) resource!: M03ContextResource;
  @Input() open = false;
  @Input() context: Record<string, unknown> = {};
  @Output() readonly created = new EventEmitter<Record<string, unknown>>();
  @Output() readonly closed = new EventEmitter<void>();

  values: Record<string, unknown> = {};
  saving = false;
  error = '';

  get config(): typeof RESOURCE_CONFIG[M03ContextResource] {
    return RESOURCE_CONFIG[this.resource];
  }

  save(): void {
    if (this.saving) return;
    this.error = '';
    const payload = { ...this.context, ...this.values };
    if (this.resource === 'customer' || this.resource === 'supplier') {
      Object.assign(payload, {
        roles: [this.resource === 'customer' ? 'Customer' : 'Supplier'],
        version: 0,
      });
    } else if (this.resource === 'product') {
      payload['qualityReference'] ??= '';
      Object.assign(payload, {
        version: 0,
      });
    } else {
      Object.assign(payload, { version: 0 });
      if (this.resource === 'site') {
        payload['status'] = 'Active';
        payload['accessNotes'] ??= '';
      }
    }

    this.saving = true;
    let failed = false;
    this.api.post<Record<string, unknown>, unknown>(this.config.endpoint, payload).pipe(
      catchError((error: { error?: { detail?: string; title?: string } }) => {
        failed = true;
        this.error = error.error?.detail ?? error.error?.title ??
          'The record could not be saved. Check permissions, validation and network connectivity.';
        this.saving = false;
        return of(null);
      }),
    ).subscribe((response) => {
      this.saving = false;
      if (failed || !response || typeof response !== 'object') return;
      const selected = { ...response };
      // Creation may return only the new party ID and version.
      if (this.resource === 'customer' || this.resource === 'supplier') {
        selected['legalName'] ??= payload['legalName'];
        selected['stateCode'] ??= payload['stateCode'];
      } else if (this.resource === 'contact') {
        selected['name'] ??= payload['name'];
      }
      this.created.emit(selected);
      this.values = {};
      this.close();
    });
  }

  close(): void {
    if (this.saving) return;
    this.values = {};
    this.open = false;
    this.error = '';
    this.closed.emit();
  }
}
