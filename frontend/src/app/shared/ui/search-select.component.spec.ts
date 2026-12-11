import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormsModule } from '@angular/forms';
import { SearchSelectComponent } from './search-select.component';

@Component({
  imports: [FormsModule, SearchSelectComponent],
  template: `
    <app-search-select label="Customer" [options]="clients"
      [(ngModel)]="selected" [required]="true" />
  `,
})
class CustomerForm {
  selected = 'customer-1';
  readonly clients = Array.from({ length: 10 }, (_, index) => ({
    value: 'customer-' + index,
    label: 'Customer ' + index,
  }));
}

describe('SearchSelectComponent', () => {
  it('keeps the selected record available during filtering and returns the selected ID', async () => {
    const fixture = TestBed.createComponent(CustomerForm);
    fixture.detectChanges();
    await fixture.whenStable();

    const container = fixture.nativeElement as HTMLElement;
    const search = container.querySelector<HTMLInputElement>('input[type="search"]')!;
    const select = container.querySelector<HTMLSelectElement>('select')!;
    search.value = 'Customer 9';
    search.dispatchEvent(new Event('input', { bubbles: true }));
    fixture.detectChanges();

    expect([...select.options].map(option => option.value)).toEqual(['', 'customer-1', 'customer-9']);
    expect(select.value).toBe('customer-1');
    select.value = 'customer-9';
    select.dispatchEvent(new Event('change', { bubbles: true }));
    expect(fixture.componentInstance.selected).toBe('customer-9');
  });
});
