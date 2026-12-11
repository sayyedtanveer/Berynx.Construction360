import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ApiClient } from '../../core/api/api-client.service';
import { M14Page } from './m14.page';

describe('M14 expense approval guidance', () => {
  const categories = [
    { categoryId: 'optional', name: 'Supplies', type: 'Indirect', approvalThreshold: null },
    { categoryId: 'threshold', name: 'Freight', type: 'Direct', approvalThreshold: 1250 },
    { categoryId: 'every', name: 'Equipment hire', type: 'Direct', approvalThreshold: 0 },
  ];

  const api = {
    get: vi.fn((path: string) => of(path === '/m14/categories' ? categories : [])),
    post: vi.fn(),
  };

  beforeEach(() => {
    api.post.mockReset();
    api.post.mockReturnValue(of({}));
    TestBed.configureTestingModule({
      imports: [M14Page],
      providers: [{ provide: ApiClient, useValue: api }],
    });
  });

  it('shows the selected category threshold and independent approver requirement', async () => {
    const fixture = TestBed.createComponent(M14Page);
    fixture.detectChanges();
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    const select = host.querySelector<HTMLSelectElement>('#expense-category')!;
    const guidance = host.querySelector<HTMLElement>('#expense-approval-guidance')!;

    select.value = 'optional';
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(guidance.textContent).toContain('no amount-based approval threshold');

    select.value = 'threshold';
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(guidance.textContent).toContain('1,250.00');
    expect(guidance.textContent).toContain('separate authorized user');

    select.value = 'every';
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(guidance.textContent).toContain('0.00');
    expect(guidance.textContent).toContain('separate authorized user');
  });

  it('preserves the distinction between a blank threshold and explicit zero', async () => {
    const fixture = TestBed.createComponent(M14Page);
    fixture.detectChanges();
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    const threshold = host.querySelector<HTMLInputElement>('#expense-category-threshold')!;

    threshold.value = '0';
    threshold.dispatchEvent(new Event('input'));
    fixture.componentInstance.createCategory();
    expect(api.post).toHaveBeenLastCalledWith('/m14/categories', expect.objectContaining({ approvalThreshold: 0 }));

    threshold.value = '';
    threshold.dispatchEvent(new Event('input'));
    fixture.componentInstance.createCategory();
    expect(api.post).toHaveBeenLastCalledWith('/m14/categories', expect.objectContaining({ approvalThreshold: null }));
  });

  it('keeps the expense draft and shows the server guidance after an approval conflict', () => {
    const detail = 'Ask a Company Admin to check the approver assignment in Approval rules.';
    api.post.mockReturnValue(throwError(() => ({ status: 409, error: { detail } })));
    const fixture = TestBed.createComponent(M14Page);
    fixture.detectChanges();
    const component = fixture.componentInstance;
    Object.assign(component.draft, {
      branchId: 'branch', categoryId: 'threshold', amount: 1300, description: 'Delivery freight',
    });

    component.create();
    fixture.detectChanges();

    expect(component.draft.description).toBe('Delivery freight');
    expect(component.saving()).toBe(false);
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain(detail);
  });
});
