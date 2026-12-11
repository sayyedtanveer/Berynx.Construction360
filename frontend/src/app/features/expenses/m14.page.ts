import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiClient } from '../../core/api/api-client.service';

interface ExpenseCategory {
  categoryId: string;
  name: string;
  type: string;
  approvalThreshold: number | null;
}

@Component({
  selector: 'app-m14-page',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <main class="workspace workroom">
      <header class="page-head"><div><h1>Expenses</h1>
        <p class="muted">Record direct and indirect expenses with the configured approvals and accounting controls.</p></div>
        <button class="secondary" type="button" (click)="load()">Refresh</button></header>
      <p class="notice">Attachment upload, reimbursements, petty cash, recurring costs, ITC/RCM, TDS and other-income workflows are not yet wired. Use this page only for supported non-RCM expense records.</p>
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p><p class="success" role="status" *ngIf="notice()">{{ notice() }}</p>
      <details class="panel"><summary>Configure expense category</summary>
        <div class="form compact">
          <label>Name<input [(ngModel)]="categoryDraft.name"></label>
          <label>Type<select [(ngModel)]="categoryDraft.type"><option>Direct</option><option>Indirect</option><option>Capital</option><option>Other income</option></select></label>
          <div class="approval-field">
            <label for="expense-category-threshold">Approval threshold (optional)</label>
            <input id="expense-category-threshold" type="number" min="0" step="0.01" [(ngModel)]="categoryDraft.approvalThreshold" aria-describedby="expense-category-threshold-help">
            <span id="expense-category-threshold-help" class="muted">Leave blank to skip amount-based approval for this category. Set zero to require approval for every positive expense.</span>
          </div>
          <label>Expense ledger code<input [(ngModel)]="categoryDraft.expenseLedgerCode"></label>
        </div>
        <button class="secondary" type="button" (click)="createCategory()">Add category</button>
      </details>
      <section class="panel">
        <h2>New expense</h2>
        <fieldset class="form form-grouping"><legend>Expense and payment</legend>
          <label>Date<input type="date" [(ngModel)]="draft.expenseDate"></label>
          <div class="approval-field">
            <label for="expense-category">Category</label>
            <select id="expense-category" [(ngModel)]="draft.categoryId" aria-describedby="expense-approval-guidance"><option value="">Choose category</option>
              <option *ngFor="let category of categories()" [value]="category.categoryId">{{ category.name }} · {{ category.type }}</option>
            </select>
            <span id="expense-approval-guidance" class="muted" aria-live="polite">
              @if (selectedCategory; as category) {
                @if (category.approvalThreshold === null) {
                  This category has no amount-based approval threshold.
                } @else {
                  Expenses above {{ category.approvalThreshold | currency: 'INR' }} require approval from a separate authorized user for the selected branch.
                  A Company Admin can set up the matching rule and approver in Approval rules.
                }
              }
            </span>
          </div>
          <label>Amount<input type="number" min="0.01" step="0.01" [(ngModel)]="draft.amount"></label>
          <label>Paid from ledger<input [(ngModel)]="draft.paidFromLedgerCode" placeholder="Configured ledger code"></label>
          <label class="wide">Description<input [(ngModel)]="draft.description"></label>
          <label>Branch ID<input [(ngModel)]="draft.branchId"></label>
          </fieldset>
        <details class="expense-options"><summary>Supplier, tax and linked records</summary>
        <div class="form">
          <label>Supplier bill number<input [(ngModel)]="draft.supplierBillNumber"></label>
          <label>Supplier GSTIN<input [(ngModel)]="draft.supplierGstin"></label>
          <label>GST amount<input type="number" min="0" step="0.01" [(ngModel)]="draft.gstAmount"></label>
          <label class="check"><input type="checkbox" [(ngModel)]="draft.employeePaid"> Employee paid</label>
          <label class="check"><input type="checkbox" [(ngModel)]="draft.itcEligible"> ITC eligible (posting remains blocked)</label>
          <label>Site ID<input [(ngModel)]="draft.siteId"></label><label>Sales order ID<input [(ngModel)]="draft.salesOrderId"></label>
          <label>Trip ID<input [(ngModel)]="draft.tripId"></label><label>Attachment reference<input [(ngModel)]="draft.attachmentReference"></label>
        </div>
        </details>
        <button class="primary" type="button" [disabled]="saving()" (click)="create()">{{ saving() ? 'Saving…' : 'Save expense' }}</button>
      </section>
      <section class="panel"><h2>Recent expenses</h2>
        <p class="empty" *ngIf="!expenses().length">No expense records found in your permitted branch scope.</p>
        <div class="row" *ngFor="let expense of expenses()">
          <div><strong>{{ expense.description }}</strong><small>{{ expense.name }} · {{ expense.expenseDate | date:'mediumDate' }} · {{ expense.type }}</small>
            <small *ngIf="expense.salesOrderId || expense.tripId">Order {{ expense.salesOrderId || '—' }} · Trip {{ expense.tripId || '—' }}</small></div>
          <div class="right"><strong>{{ expense.amount | currency:'INR':'symbol':'1.2-2' }}</strong><span class="chip">{{ expense.status }}</span>
            <button *ngIf="expense.status === 'Pending approval'" class="secondary" (click)="sync(expense)">Sync approval</button>
            <button *ngIf="expense.status === 'Approved'" class="primary" (click)="post(expense)">Post to books</button>
          </div>
        </div>
      </section>
    </main>
  `,
  styles: [`
    .workspace{color:var(--ink,#292723)}.page-head{display:flex;justify-content:space-between;gap:var(--space-4);align-items:flex-start}
    .eyebrow{font-size:var(--font-size-xs);letter-spacing:.12em;color:var(--brand);font-weight:700}h1{font-size:var(--font-page-title);margin:var(--space-1) 0}.muted,small{color:var(--text-secondary)}small{display:block;margin-top:var(--space-1)}
    .panel{background:var(--surface-raised);border:1px solid var(--border-default);border-radius:var(--radius-lg);padding:var(--space-4);margin:var(--space-3) 0}.notice{background:var(--info-light);border-radius:var(--radius-md);padding:var(--space-3);line-height:1.5;font-size:var(--font-size-sm)}
    .error{color:var(--danger)}.success{color:var(--success)}.form{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:var(--space-3);margin-bottom:var(--space-4)}
    label{font-size:var(--font-size-xs);color:var(--text-primary);display:flex;flex-direction:column;gap:5px}input,select{font:inherit;padding:var(--space-2);border:1px solid var(--control-border);border-radius:var(--radius-md);min-width:0}.wide{grid-column:span 2}
    .approval-field{display:flex;flex-direction:column;gap:5px;font-size:var(--font-size-xs)}
    .check{flex-direction:row;align-items:center}.check input{min-width:auto}.primary,.secondary{border:0;border-radius:var(--radius-md);padding:var(--space-2) var(--space-3);cursor:pointer}
    .primary{background:var(--copper-action);color:var(--text-inverse)}.secondary{background:var(--surface-hover);color:var(--text-primary)}.row{display:flex;justify-content:space-between;align-items:center;gap:var(--space-4);padding:var(--space-3) 0;border-bottom:1px solid var(--border-default)}
    summary{cursor:pointer;padding-block:var(--space-2);font-weight:var(--font-weight-semibold)}.expense-options{margin-block:var(--space-3)}.right{display:flex;gap:var(--space-2);align-items:center;flex-wrap:wrap;justify-content:flex-end}.chip{background:var(--surface-hover);border-radius:var(--radius-md);padding:var(--space-1) var(--space-2);font-size:var(--font-size-xs)}.empty{color:var(--text-secondary);padding:var(--space-3)}
    @media(max-width:760px){.workspace{}.form{grid-template-columns:repeat(2,minmax(0,1fr))}.row{align-items:flex-start}.right{flex-direction:column}}
  `],
})
export class M14Page implements OnInit {
  private readonly api = inject(ApiClient);
  readonly categories = signal<ExpenseCategory[]>([]);
  readonly expenses = signal<any[]>([]);
  readonly error = signal('');
  readonly notice = signal('');
  readonly saving = signal(false);
  draft: any = this.newDraft();
  categoryDraft = { name: '', type: 'Direct', approvalThreshold: null as number | null, expenseLedgerCode: '' };

  ngOnInit(): void { this.load(); }

  load(): void {
    this.api.get<ExpenseCategory[]>('/m14/categories').subscribe({
      next: (data) => this.categories.set(data),
      error: () => this.error.set('Expense categories are unavailable. Configure M14 categories and permissions.'),
    });
    this.api.get<any[]>('/m14/expenses').subscribe({
      next: (data) => this.expenses.set(data),
      error: () => this.error.set('Expense register is unavailable. Check M14 activation and branch scope.'),
    });
  }

  get selectedCategory(): ExpenseCategory | undefined {
    return this.categories().find((category) => category.categoryId === this.draft.categoryId);
  }

  createCategory(): void {
    this.api.post('/m14/categories', this.categoryDraft).subscribe({
      next: () => {
        this.notice.set('Expense category added.');
        this.categoryDraft = { name: '', type: 'Direct', approvalThreshold: null, expenseLedgerCode: '' };
        this.load();
      },
      error: (error) => this.error.set(error?.error?.detail ?? 'Category creation requires M14 category-management permission and a configured ledger.'),
    });
  }

  create(): void {
    if (this.saving()) return;
    if (!this.draft.categoryId || !this.draft.branchId || !this.draft.amount || !this.draft.description) {
      this.error.set('Category, branch, amount and description are required.'); return;
    }
    this.saving.set(true); this.error.set('');
    const body = {
      ...this.draft, amount: Number(this.draft.amount), gstAmount: Number(this.draft.gstAmount || 0),
      branchId: this.draft.branchId, categoryId: this.draft.categoryId,
      supplierBillNumber: this.draft.supplierBillNumber || null,
      supplierGstin: this.draft.supplierGstin || null,
      siteId: this.draft.siteId || null, salesOrderId: this.draft.salesOrderId || null,
      tripId: this.draft.tripId || null, vendorPartyId: null, reverseCharge: false,
      idempotencyKey: crypto.randomUUID(),
    };
    this.api.post<any, any>('/m14/expenses', body).subscribe({
      next: (result) => {
        this.notice.set(`Expense saved as ${result.status}.`);
        this.draft = this.newDraft(); this.saving.set(false); this.load();
      },
      error: (error) => { this.error.set(error?.error?.detail ?? 'Expense could not be saved.'); this.saving.set(false); },
    });
  }

  sync(expense: any): void {
    this.api.post<any, any>(`/m14/expenses/${expense.expenseId}/sync-approval`, {}).subscribe({
      next: () => this.load(), error: () => this.error.set('Approval status could not be synchronized.'),
    });
  }

  post(expense: any): void {
    this.api.post<any, any>(`/m14/expenses/${expense.expenseId}/post`, {}).subscribe({
      next: (result) => { this.notice.set(`Posted as voucher ${result.voucherNumber}.`); this.load(); },
      error: (error) => this.error.set(error?.error?.detail ?? 'Expense posting failed; verify ledger configuration and M12 period status.'),
    });
  }

  private newDraft(): any {
    return {
      branchId: '', categoryId: '', expenseDate: new Date().toISOString().slice(0, 10),
      amount: '', description: '', paidFromLedgerCode: '', employeePaid: false,
      supplierGstin: '', supplierBillNumber: '', gstAmount: 0, itcEligible: false,
      attachmentReference: '', siteId: '', salesOrderId: '', tripId: '',
    };
  }
}
