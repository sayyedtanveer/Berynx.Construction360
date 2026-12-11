import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ModalDialogDirective } from '../../shared/ui/modal-dialog.directive';
import { IconComponent } from '../../shared/ui/icon.component';
import { ApiClient } from '../../core/api/api-client.service';
import { firstValidationMessage } from '../../core/http/api-error.interceptor';

interface RefundRequest {
  version: number;
  amount: number;
  refundMethod: 'Bank transfer' | 'Cash';
  refundDate: string;
  reason: string;
  idempotencyKey: string;
}

interface RefundDraft {
  receiptId: string;
  receiptNumber: string;
  receiptDate: string;
  version: number;
  available: number;
  amount: number | null;
  refundMethod: RefundRequest['refundMethod'];
  refundDate: string;
  reason: string;
  idempotencyKey: string;
  attempt: RefundRequest | null;
}

@Component({
  selector: 'app-m11-page',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, ModalDialogDirective, IconComponent],
  template: `
    <main class="workspace workroom">
      <header class="page-head"><div><h1>Receipts & collections</h1>
        <p class="muted">Draft receipts, cheque clearance, credit/debit notes, advance refunds and customer statements.</p></div>
        <div class="actions-head"><button class="secondary" type="button" (click)="openNoteDrawer()">Create note</button>
          <button class="primary" type="button" (click)="openDraft()">Record receipt</button></div></header>
      <p class="notice">Receipts, cheques, notes and advance refunds post to Accounting. Cancelling a posted receipt requires a reason and releases its invoice allocations.</p>
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p><p class="success" role="status" *ngIf="notice()">{{ notice() }}</p>
      <nav class="tabs crystal-tabs">
        <button [attr.aria-pressed]="tab === 'receipts'" type="button" (click)="tab='receipts'; load()">Receipts</button>
        <button [attr.aria-pressed]="tab === 'notes'" type="button" (click)="tab='notes'; loadNotes()">Credit & debit notes</button>
        <button [attr.aria-pressed]="tab === 'statement'" type="button" (click)="tab='statement'; loadStatementOptions()">Customer statement</button>
      </nav>
      <section class="panel" *ngIf="tab === 'receipts'">
        <header><h2>Receipts</h2><button class="secondary" type="button" (click)="load()">Refresh</button></header>
        <p class="empty" *ngIf="!items().length">No receipt drafts or posted receipts are available.</p>
        <div class="table-wrap crystal-table-region" tabindex="0" role="region" aria-label="Results table" *ngIf="items().length"><table><thead><tr><th scope="col">Date</th><th scope="col">Number / Customer</th><th scope="col">Method / reference</th><th scope="col" class="numeric">Amount</th><th scope="col" class="numeric">Allocated</th><th scope="col" class="numeric">Advance</th><th scope="col">Status</th><th scope="col">Action</th></tr></thead>
          <tbody><tr *ngFor="let row of items()"><td>{{ row.receiptDate | date:'mediumDate' }}</td>
            <td><a [routerLink]="['/m11/receipts', row.receiptId]">{{ row.number || 'Receipt draft' }}</a><small>{{ row.customerPartyId }}</small></td>
            <td>{{ row.paymentMethod }}<small>{{ row.referenceNumber || '—' }}<span *ngIf="row.chequeStatus"> · {{ row.chequeStatus }}</span></small></td>
            <td class="numeric">{{ row.amount | currency:'INR':'symbol':'1.2-2' }}</td><td class="numeric">{{ row.allocatedAmount | currency:'INR':'symbol':'1.2-2' }}</td>
            <td class="numeric">{{ row.advanceAmount | currency:'INR':'symbol':'1.2-2' }}<small *ngIf="row.advanceRefundedAmount">Refunded {{ row.advanceRefundedAmount | currency:'INR':'symbol':'1.2-2' }}</small></td>
            <td><span class="chip">{{ row.status }}</span></td>
            <td class="row-actions">
              <button *ngIf="row.status === 'Posted' && !row.isReconciled" type="button" (click)="openSettlement(row, 'reconcile')">Reconcile</button>
              <button *ngIf="row.status === 'Posted' && row.writtenOffAmount == null" type="button" (click)="openSettlement(row, 'write-off')">Write-off</button>
              <small *ngIf="row.isReconciled">Reconciled {{ row.bankDate }}</small>
              <small *ngIf="row.writeOffVoucherId">Write-off voucher {{ row.writeOffVoucherId }}</small>
              <button *ngIf="row.status === 'Draft' && !isCheque(row)" class="secondary compact" type="button" [disabled]="saving()" (click)="postReceipt(row)">Post</button>
              <button *ngIf="row.status === 'Draft' && isCheque(row) && (row.chequeStatus === 'Held' || row.chequeStatus === 'Received' || !row.chequeStatus)" class="secondary compact" type="button" [disabled]="saving()" (click)="chequeAction(row, 'Deposit')">Deposit</button>
              <button *ngIf="row.status === 'Draft' && isCheque(row) && row.chequeStatus === 'Deposited'" class="secondary compact" type="button" [disabled]="saving()" (click)="chequeAction(row, 'Clear')">Clear & post</button>
              <button *ngIf="row.status !== 'Cancelled' && isCheque(row)" class="secondary compact" type="button" [disabled]="saving()" (click)="chequeAction(row, 'Bounce')">Bounce</button>
              <button *ngIf="row.status === 'Posted' && row.advanceAmount > (row.advanceRefundedAmount || 0)" class="secondary compact" type="button" [disabled]="saving()" (click)="refundAdvance(row)">Refund advance</button>
              <button *ngIf="row.status === 'Draft' || row.status === 'Posted'" class="danger compact" type="button" [disabled]="saving()" (click)="cancelReceipt(row)">{{ row.status === 'Posted' ? 'Cancel / unallocate' : 'Cancel' }}</button>
            </td></tr></tbody></table></div>
      </section>
      <dialog appModal class="drawer" *ngIf="refundDraft as draft" aria-labelledby="refund-heading"
        (cancel)="closeRefund($event)" (dismiss)="closeRefund()">
        <header><h2 id="refund-heading">Refund advance</h2>
          <button class="crystal-icon-button" type="button" aria-label="Close refund" [disabled]="saving()" (click)="closeRefund()"><app-icon name="close" /></button>
        </header>
        <p>{{ draft.receiptNumber }} · Available advance {{ draft.available | currency:'INR':'symbol':'1.2-2' }}</p>
        <p class="error" role="alert" *ngIf="refundError()">{{ refundError() }}</p>
        <form class="form" #refundForm="ngForm" (ngSubmit)="submitRefund()">
          <label>Refund amount<input name="refundAmount" type="number" min="0.01" step="0.01" [max]="draft.available"
            [(ngModel)]="draft.amount" [disabled]="saving() || !!draft.attempt" required></label>
          <label>Payout method<select name="refundMethod" [(ngModel)]="draft.refundMethod" [disabled]="saving() || !!draft.attempt">
            <option>Bank transfer</option><option>Cash</option>
          </select></label>
          <label>Refund date<input name="refundDate" type="date" [min]="draft.receiptDate" [max]="refundBusinessDate"
            [(ngModel)]="draft.refundDate" [disabled]="saving() || !!draft.attempt" required></label>
          <label>Reason<textarea name="refundReason" [maxlength]="1000 - ('Advance refund for receipt ' + draft.receiptNumber + ': ').length"
            [(ngModel)]="draft.reason" [disabled]="saving() || !!draft.attempt" required></textarea></label>
          <button class="primary" type="submit" [disabled]="saving() || (!draft.attempt && refundForm.invalid)">
            {{ saving() ? 'Posting refund…' : draft.attempt ? 'Retry same refund' : 'Post advance refund' }}
          </button>
        </form>
      </dialog>
      <form class="panel form" *ngIf="settlement as action" #settlementForm="ngForm" (ngSubmit)="submitSettlement()">
        <h2>{{ action.mode === 'reconcile' ? 'Reconcile receipt' : 'Request or post approved write-off' }} {{ action.row.number }}</h2>
        <ng-container *ngIf="action.mode === 'reconcile'">
          <label>Bank date<input type="date" name="bankDate" [(ngModel)]="action.bankDate" required></label>
          <label>Bank reference<input name="bankReference" [(ngModel)]="action.bankReference" maxlength="100" required></label>
        </ng-container>
        <ng-container *ngIf="action.mode === 'write-off'">
          <label>Open invoice<select name="invoice" [(ngModel)]="action.invoiceId" required><option value="">Select invoice</option>
            <option *ngFor="let bill of settlementInvoices()" [value]="bill.invoiceId">{{ bill.number }} ({{ bill.outstanding | currency:'INR' }})</option></select></label>
          <label>Amount<input type="number" name="amount" min="0.01" step="0.01" [(ngModel)]="action.amount" required></label>
          <label>Reason<input name="reason" maxlength="1000" [(ngModel)]="action.reason" required></label>
        </ng-container>
        <button type="submit" [disabled]="saving() || settlementForm.invalid">Submit</button>
        <button type="button" [disabled]="saving()" (click)="settlement=null">Close</button>
      </form>
      <section class="panel" *ngIf="tab === 'notes'">
        <header><h2>Credit & debit notes</h2><button class="secondary" type="button" (click)="loadNotes()">Refresh</button></header>
        <p class="empty" *ngIf="!notesList().length">No credit or debit notes recorded yet.</p>
        <div class="table-wrap crystal-table-region" tabindex="0" role="region" aria-label="Results table" *ngIf="notesList().length"><table><thead><tr><th scope="col">Date</th><th scope="col">Number</th><th scope="col">Type</th><th scope="col">Reason</th><th scope="col" class="numeric">Taxable</th><th scope="col" class="numeric">Total</th><th scope="col">Status</th><th scope="col">Action</th></tr></thead>
          <tbody><tr *ngFor="let note of notesList()"><td>{{ note.noteDate | date:'mediumDate' }}</td>
            <td><a [routerLink]="['/m11/notes', note.noteId]">{{ note.number || 'Note draft' }}</a></td>
            <td>{{ note.noteType === 'CreditNote' ? 'Credit note' : note.noteType === 'DebitNote' ? 'Debit note' : note.noteType }}</td>
            <td>{{ note.reasonCategory }}<small>{{ note.reason }}</small></td>
            <td class="numeric">{{ note.taxableAmount | currency:'INR':'symbol':'1.2-2' }}</td>
            <td class="numeric">{{ note.totalAmount | currency:'INR':'symbol':'1.2-2' }}</td>
            <td><span class="chip">{{ note.status }}</span></td>
            <td class="row-actions">
              <button *ngIf="note.status === 'Draft'" class="secondary compact" type="button" [disabled]="saving()" (click)="postNote(note)">Post</button>
              <button *ngIf="note.status !== 'Cancelled'" class="danger compact" type="button" [disabled]="saving()" (click)="cancelNote(note)">Cancel</button>
            </td></tr></tbody></table></div>
      </section>
      <section class="panel" *ngIf="tab === 'statement'">
        <header><h2>Customer statement</h2></header>
        <p class="muted">Balances use verified invoice, receipt and note postings.</p>
        <div class="stmt-filters">
          <label>Customer<select [(ngModel)]="stmtFilter.customerPartyId" (ngModelChange)="statement.set(null)" name="stmtCust" [disabled]="statementLoading()">
            <option value="">Choose customer</option>
            <option *ngFor="let c of statementOptions().customers" [value]="c.partyId">{{ c.name }}</option>
          </select></label>
          <label>Branch<select [(ngModel)]="stmtFilter.branchId" (ngModelChange)="statement.set(null)" name="stmtBranch" [disabled]="statementLoading()">
            <option value="">All permitted branches</option>
            <option *ngFor="let branch of statementOptions().branches" [value]="branch.id">{{ branch.name }}</option>
          </select></label>
          <label>From<input type="date" [(ngModel)]="stmtFilter.from" (ngModelChange)="statement.set(null)" name="stmtFrom" [disabled]="statementLoading()"></label>
          <label>To<input type="date" [(ngModel)]="stmtFilter.to" (ngModelChange)="statement.set(null)" name="stmtTo" [disabled]="statementLoading()"></label>
          <button class="primary" type="button" [disabled]="statementLoading() || !stmtFilter.customerPartyId" (click)="loadStatement()">Load statement</button>
        </div>
        <p *ngIf="statementLoading()" role="status">Loading customer statement…</p>
        @if (statement(); as data) {
          <h3>{{ data.customerName }}</h3>
          <dl class="stmt-summary" aria-label="Statement balances">
            <div><dt>Opening balance</dt><dd>{{ data.openingBalance | currency:'INR' }}</dd></div>
            <div><dt>Period debit</dt><dd>{{ data.totalDebit | currency:'INR' }}</dd></div>
            <div><dt>Period credit</dt><dd>{{ data.totalCredit | currency:'INR' }}</dd></div>
            <div><dt>Closing balance</dt><dd>{{ data.closingBalance | currency:'INR' }}</dd></div>
          </dl>
          @if (data.entries.length) {
            <div class="stmt-body crystal-table-region" tabindex="0" role="region" aria-label="Customer statement movements">
              <table role="table">
                <thead role="rowgroup"><tr role="row"><th scope="col">Date</th><th scope="col">Movement</th><th scope="col">Number</th>
                  <th scope="col" class="numeric">Debit</th><th scope="col" class="numeric">Credit</th></tr></thead>
                <tbody role="rowgroup">
                  @for (entry of data.entries; track entry.voucherId ?? entry.id) {
                    <tr role="row"><td role="cell">{{ entry.date | date:'mediumDate' }}</td><td role="cell">{{ entry.kind }}</td>
                      <th role="rowheader" scope="row">{{ entry.number }}</th>
                      <td role="cell" class="numeric"><span class="stmt-mobile-label" aria-hidden="true">Debit</span>{{ entry.debit | currency:'INR' }}</td>
                      <td role="cell" class="numeric"><span class="stmt-mobile-label" aria-hidden="true">Credit</span>{{ entry.credit | currency:'INR' }}</td></tr>
                  }
                </tbody>
              </table>
            </div>
          } @else { <p>No posted movements in this period.</p> }
          <h3>Open invoice ageing</h3>
          <p>As of {{ data.ageingAsOf | date:'mediumDate' }}. Ageing reflects current open invoices.</p>
          @if (data.ageing?.length) {
            <dl class="stmt-summary">
              @for (group of data.ageing; track group.bucket) {
                <div><dt>{{ group.bucket }}</dt><dd>{{ group.outstanding | currency:'INR' }}</dd></div>
              }
            </dl>
          } @else { <p>No open invoice balances.</p> }
        }
      </section>
      <dialog appModal class="drawer form-drawer" *ngIf="draftOpen()" aria-label="Receipt draft form" (cancel)="draftOpen.set(false)" (dismiss)="draftOpen.set(false)">
        <header><div><h2>Record receipt</h2></div>
          <button class="crystal-icon-button" type="button" (click)="draftOpen.set(false)" aria-label="Close"><app-icon name="close" /></button></header>
        <form class="form" (ngSubmit)="saveDraft()">
          <fieldset class="form-grouping adhoc-grid"><legend>Receipt details</legend>
          <label>Customer<select [(ngModel)]="form.customerPartyId" name="customer" required (ngModelChange)="loadOpenInvoices()">
            <option value="">Choose customer</option>
            <option *ngFor="let customer of customers()" [value]="customer.partyId">{{ customer.tradeName || customer.legalName }}{{ customer.gstin ? ' · ' + customer.gstin : '' }}</option>
          </select></label>
          <label>Branch<select [(ngModel)]="form.branchId" name="branch" required (ngModelChange)="loadOpenInvoices()">
            <option value="">Choose branch</option>
            <option *ngFor="let branch of branches()" [value]="branch.id">{{ branch.name }}{{ branch.gstin ? ' · ' + branch.gstin : '' }}</option>
          </select></label>
          <label>Receipt date<input [(ngModel)]="form.receiptDate" name="date" type="date" required></label>
          <label>Payment method<select [(ngModel)]="form.paymentMethod" name="method">
            <option>Cash</option><option>Bank transfer</option><option>UPI</option><option>Cheque</option><option>Post-dated cheque</option><option>Adjustment</option>
          </select></label>
          <label>Reference number<input [(ngModel)]="form.referenceNumber" name="reference"></label>
          <label>Amount<input [(ngModel)]="form.amount" name="amount" type="number" min="0.01" step="0.01" required></label>
          <div class="two full-field"><label>TDS deducted<input [(ngModel)]="form.tdsAmount" name="tds" type="number" min="0" step="0.01"></label>
            <label>Bank charges<input [(ngModel)]="form.bankCharges" name="charges" type="number" min="0" step="0.01"></label></div>
          </fieldset>
          <fieldset class="form-grouping"><legend>Invoice allocation</legend>
          <div class="section-head"><h3>Posted invoices</h3><button class="secondary compact" type="button" (click)="autoAllocate()">Auto-allocate oldest first</button></div>
          <p class="empty" *ngIf="!openInvoices().length">No posted invoice balance is available for this customer.</p>
          <div class="invoice" *ngFor="let invoice of openInvoices()">
            <div><strong>{{ invoice.number }}</strong><small>{{ invoice.invoiceDate | date:'mediumDate' }} · outstanding {{ invoice.outstanding | currency:'INR':'symbol':'1.2-2' }}</small></div>
            <input type="number" min="0" step="0.01" [max]="invoice.outstanding" [(ngModel)]="allocations[invoice.invoiceId]" [name]="'allocation-' + invoice.invoiceId" aria-label="Allocation amount">
          </div>
          <p class="notice">Allocated {{ allocatedTotal() | currency:'INR':'symbol':'1.2-2' }} · advance {{ advanceAmount() | currency:'INR':'symbol':'1.2-2' }}</p>
          </fieldset>
          <label>Notes<textarea [(ngModel)]="form.notes" name="notes"></textarea></label>
          <button class="primary" type="submit" [disabled]="saving() || optionsLoading() || !customers().length || !branches().length">Save draft receipt</button>
        </form>
      </dialog>
      <dialog appModal class="drawer form-drawer" *ngIf="noteOpen()" aria-label="Credit or debit note form" (cancel)="noteOpen.set(false)" (dismiss)="noteOpen.set(false)">
        <header><div><h2>Create note draft</h2></div>
          <button class="crystal-icon-button" type="button" (click)="noteOpen.set(false)" aria-label="Close"><app-icon name="close" /></button></header>
        <form class="form" (ngSubmit)="saveNoteDraft()">
          <label>Note type<select [(ngModel)]="noteForm.noteType" name="noteType">
            <option value="CreditNote">Credit note</option><option value="DebitNote">Debit note</option>
          </select></label>
          <label>Customer<select [(ngModel)]="noteForm.customerPartyId" name="noteCustomer" required (ngModelChange)="loadNoteInvoices()">
            <option value="">Choose customer</option>
            <option *ngFor="let customer of customers()" [value]="customer.partyId">{{ customer.tradeName || customer.legalName }}</option>
          </select></label>
          <label>Branch<select [(ngModel)]="noteForm.branchId" name="noteBranch" required (ngModelChange)="loadNoteInvoices()">
            <option value="">Choose branch</option>
            <option *ngFor="let branch of branches()" [value]="branch.id">{{ branch.name }}</option>
          </select></label>
          <label>Linked posted invoice (required for credit note unless Other)<select [(ngModel)]="noteForm.invoiceId" name="noteInvoice">
            <option value="">None / standalone</option>
            <option *ngFor="let inv of openInvoices()" [value]="inv.invoiceId">{{ inv.number }} · {{ inv.totalAmount | currency:'INR':'symbol':'1.2-2' }}</option>
          </select></label>
          <label>Note date<input type="date" [(ngModel)]="noteForm.noteDate" name="noteDate" required></label>
          <label>Reason category<select [(ngModel)]="noteForm.reasonCategory" name="reasonCategory">
            <option value="SalesReturn">SalesReturn</option><option value="RateDifference">RateDifference</option>
            <option value="ShortSupply">ShortSupply</option><option value="DiscountRebate">DiscountRebate</option>
            <option value="BillingError">BillingError</option><option value="WaitingCharge">WaitingCharge</option>
            <option value="BounceCharge">BounceCharge</option><option value="Other">Other</option>
          </select></label>
          <label>Reason<textarea [(ngModel)]="noteForm.reason" name="noteReason" maxlength="1000" required></textarea></label>
          <div class="two"><label>Taxable amount<input type="number" min="0.01" step="0.01" [(ngModel)]="noteForm.taxableAmount" name="noteTaxable" required></label>
            <label>GST %<input type="number" min="0" step="0.01" [(ngModel)]="noteForm.taxPercent" name="noteTaxPercent"></label></div>
          <label>Tax treatment<select [(ngModel)]="noteForm.taxTreatmentOverride" name="noteTaxTreatment">
            <option value="CGST+SGST">CGST+SGST</option><option value="IGST">IGST</option><option value="Exempt">Exempt</option>
          </select></label>
          <button class="primary" type="submit" [disabled]="saving()">Save note draft</button>
        </form>
      </dialog>
    </main>
  `,
  styles: [`
    .workspace{color:var(--ink,#292723)}
    .page-head{display:flex;justify-content:space-between;align-items:flex-start}.eyebrow{font-size:var(--font-size-xs);letter-spacing:.12em;color:var(--brand);font-weight:700}
    h1{font-size:var(--font-page-title);margin:var(--space-1) 0}.muted,small{color:var(--text-secondary)}small{display:block;margin-top:var(--space-1)}
    .primary,.secondary,.danger{border:0;border-radius:var(--radius-md);padding:var(--space-3) var(--space-3);cursor:pointer}.primary{background:var(--copper-action);color:var(--text-inverse)}.secondary{background:var(--surface-hover);color:var(--text-primary)}.danger{background:var(--danger-light);color:var(--danger)}
    .actions-head,.row-actions{display:flex;gap:var(--space-2);flex-wrap:wrap}
    .stmt-filters{display:grid;grid-template-columns:repeat(auto-fit,minmax(180px,1fr));gap:var(--space-3);align-items:end;margin:var(--space-3) 0}
    .stmt-filters label{display:grid;gap:var(--space-2);font-size:var(--font-size-sm)}
    .stmt-summary{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,8.5rem),1fr));gap:var(--space-2);margin:var(--space-3) 0}
    .stmt-summary div{padding:var(--space-3);border:1px solid var(--border-default);border-radius:var(--radius-md);background:var(--surface-hover)}
    .stmt-summary dt,.stmt-mobile-label{color:var(--text-secondary);font-size:var(--font-size-sm)}
    .stmt-summary dd{margin:var(--space-1) 0 0;font-variant-numeric:tabular-nums;overflow-wrap:anywhere}
    .stmt-mobile-label{display:none}
    @media(max-width:600px){
      .stmt-body thead{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%)}
      .stmt-body tbody{display:block}
      .stmt-body tbody tr{display:grid;height:auto;grid-template-columns:repeat(2,minmax(0,1fr));gap:var(--space-2);padding:var(--space-3);border-bottom:1px solid var(--border-default)}
      .stmt-body tbody th{grid-column:1/-1;grid-row:1}
      .stmt-body tbody :is(th,td){padding:0;border:0;overflow-wrap:anywhere}
      .stmt-body .numeric{text-align:left}
      .stmt-mobile-label{display:block}
    }
    .notice{background:var(--info-light);padding:var(--space-3);border-radius:var(--radius-md);font-size:var(--font-size-sm);line-height:1.5}.error{color:var(--danger)}.success{color:var(--success)}
    .panel{margin-top:var(--space-4);background:var(--surface-raised);border:1px solid var(--border-default);border-radius:var(--radius-lg);padding:var(--space-4)}.panel header,.section-head{display:flex;justify-content:space-between;align-items:center}
    .empty{padding:var(--space-4);color:var(--text-secondary)}.table-wrap{overflow:auto}table{width:100%;border-collapse:collapse}th,td{text-align:left;padding:var(--space-3);border-bottom:1px solid var(--border-default);font-size:var(--font-size-sm)}
    .chip{background:var(--surface-hover);border-radius:var(--radius-md);padding:var(--space-1) var(--space-2);font-size:var(--font-size-xs)}
    .drawer{position:fixed;right:0;top:0;bottom:0;width:min(620px,95vw);overflow:auto;background:var(--surface-hover);padding:var(--space-6);z-index:11}
    .drawer header{display:flex;justify-content:space-between;border-bottom:1px solid var(--border-default);padding-bottom:16px}.drawer h2{margin:var(--space-1) 0}
    .icon{border:0;background:none;font-size:var(--font-size-3xl);cursor:pointer}.form{display:grid;gap:var(--space-3);padding:var(--space-4) 0}.form label{display:grid;gap:var(--space-2);font-size:var(--font-size-sm)}
    input,select,textarea{font:inherit;padding:var(--space-2) var(--space-3);border:1px solid var(--control-border);border-radius:var(--radius-md)}.two{display:flex;gap:var(--space-3)}.two>*{flex:1}
    .invoice{display:flex;justify-content:space-between;align-items:center;gap:var(--space-3);padding:var(--space-3);background:var(--surface-raised);border:1px solid var(--border-default);border-radius:var(--radius-md)}
    .invoice input{width:140px}.compact{padding:var(--space-2) var(--space-3);font-size:var(--font-size-xs)}
    @media(max-width:740px){.workspace{}.page-head{align-items:center}.two{flex-direction:column}}
  `],
})
export class M11Page implements OnInit {
  private readonly api = inject(ApiClient);
  readonly items = signal<any[]>([]);
  readonly customers = signal<any[]>([]);
  readonly branches = signal<any[]>([]);
  readonly openInvoices = signal<any[]>([]);
  readonly optionsLoading = signal(false);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly error = signal('');
  readonly notice = signal('');
  readonly draftOpen = signal(false);
  readonly noteOpen = signal(false);
  readonly notesList = signal<any[]>([]);
  readonly statement = signal<any | null>(null);
  readonly statementLoading = signal(false);
  readonly statementOptions = signal<{ branches: { id: string; name: string }[]; customers: { partyId: string; name: string }[] }>({ branches: [], customers: [] });
  tab: 'receipts' | 'notes' | 'statement' = 'receipts';
  allocations: Record<string, number> = {};
  idempotencyKey = '';
  form: any = {};
  noteForm: any = {};
  noteIdempotencyKey = '';
  refundDraft: RefundDraft | null = null;
  readonly refundError = signal('');
  readonly refundBusinessDate = new Date(Date.now() + 330 * 60_000).toISOString().slice(0, 10);
  stmtFilter = { customerPartyId: '', branchId: '', from: '', to: '' };

  ngOnInit(): void { this.load(); }
  load(): void {
    this.loading.set(true);
    this.api.get<any[]>('/m11/receipts').subscribe({
      next: (rows) => { this.items.set(rows); this.loading.set(false); },
      error: () => { this.error.set('Receipts unavailable. Check M11 activation and your role.'); this.loading.set(false); },
    });
  }

  openDraft(): void {
    this.idempotencyKey = crypto.randomUUID();
    this.form = {
      customerPartyId: '', branchId: '', receiptDate: new Date().toISOString().slice(0, 10),
      paymentMethod: 'Bank transfer', referenceNumber: '', amount: 0,
      tdsAmount: 0, bankCharges: 0, notes: '',
    };
    this.allocations = {};
    this.openInvoices.set([]);
    this.draftOpen.set(true);
    this.loadReceiptOptions();
  }

  loadReceiptOptions(): void {
    this.optionsLoading.set(true);
    this.api.get<any>('/m11/receipt-options').subscribe({
      next: (data) => {
        this.customers.set(data.customers);
        this.branches.set(data.branches);
        if (data.branches.length === 1) this.form.branchId = data.branches[0].id;
        this.optionsLoading.set(false);
      },
      error: (error) => {
        this.optionsLoading.set(false);
        this.error.set(error?.error?.detail ?? 'Receipt customers and branches are unavailable for your current M11 scope.');
      },
    });
  }

  loadOpenInvoices(): void {
    if (!this.form.customerPartyId || !this.form.branchId) {
      this.openInvoices.set([]);
      return;
    }
    this.api.get<any>(`/m11/customers/${this.form.customerPartyId}/open-invoices?branchId=${encodeURIComponent(this.form.branchId)}`).subscribe({
      next: (data) => this.openInvoices.set(data.items),
      error: () => this.error.set('Posted invoice balances are unavailable.'),
    });
  }

  allocatedTotal(): number { return Object.values(this.allocations).reduce((sum, value) => sum + Number(value || 0), 0); }
  advanceAmount(): number { return Math.max(0, Number(this.form.amount || 0) - this.allocatedTotal()); }

  autoAllocate(): void {
    let remaining = Number(this.form.amount || 0);
    for (const invoice of this.openInvoices()) {
      const applied = Math.min(remaining, invoice.outstanding);
      this.allocations[invoice.invoiceId] = applied;
      remaining -= applied;
    }
  }

  settlement: {row: any; mode: 'reconcile' | 'write-off'; invoiceId: string; amount: number | null;
    reason: string; bankReference: string; bankDate: string} | null = null;
  readonly settlementInvoices = signal<{invoiceId: string; number: string; outstanding: number}[]>([]);

  openSettlement(row: any, mode: 'reconcile' | 'write-off'): void {
    if (this.saving()) return;
    const action = this.settlement = {row, mode, invoiceId: '', amount: null, reason: '', bankReference: '', bankDate: ''};
    this.settlementInvoices.set([]);
    if (mode === 'write-off') {
      this.api.get<{items: {invoiceId: string; number: string; outstanding: number}[]}>(
        `/m11/customers/${row.customerPartyId}/open-invoices?branchId=${row.branchId}`).subscribe({
          next: result => { if (this.settlement === action) this.settlementInvoices.set(result.items); },
          error: () => { if (this.settlement === action) this.error.set('Unable to load open invoices.'); }
        });
    }
  }

  submitSettlement(): void {
    const action = this.settlement;
    if (!action || this.saving()) return;
    this.saving.set(true);
    const body = action.mode === 'reconcile'
      ? {version: action.row.version, bankDate: action.bankDate, bankReference: action.bankReference}
      : {version: action.row.version, invoiceId: action.invoiceId, amount: action.amount, reason: action.reason};
    this.api.post<{approvalId?: string; writeOffVoucherId?: string}, typeof body>(
      `/m11/receipts/${action.row.receiptId}/${action.mode}`, body).subscribe({
      next: result => {
        this.saving.set(false);
        if (result.approvalId) {
          this.notice.set(`Approval ${result.approvalId} is pending. Submit the same details after final approval to post.`);
          return;
        }
        this.settlement = null;
        this.notice.set(result.writeOffVoucherId ? `Posted write-off voucher ${result.writeOffVoucherId}.` : 'Receipt reconciled.');
        this.load();
      },
      error: error => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Unable to complete this action.'); }
    });
  }

  postReceipt(receipt: any): void {
    if (this.saving()) return;
    this.saving.set(true);
    this.api.post<any, any>(`/m11/receipts/${receipt.receiptId}/post`, {
      version: receipt.version, reason: 'Posted after receipt evidence review',
    }).subscribe({
      next: (result) => { this.saving.set(false); this.notice.set(`Receipt ${result.number} posted to accounting.`); this.load(); },
      error: (error) => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Receipt could not be posted.'); },
    });
  }
  saveDraft(): void {
    const selected = Object.entries(this.allocations)
      .filter(([, amount]) => Number(amount) > 0)
      .map(([invoiceId, amount]) => ({ invoiceId, amount: Number(amount) }));
    this.saving.set(true);
    this.api.post<any, any>('/m11/receipts/drafts', {
      ...this.form, allocations: selected, idempotencyKey: this.idempotencyKey,
    }).subscribe({
      next: (receipt) => {
        this.saving.set(false); this.draftOpen.set(false);
        this.notice.set(`Receipt draft saved. Advance ${receipt.advanceAmount}. Posting will recheck mappings, period controls and settlement eligibility.`);
        this.load();
      },
      error: (error) => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Receipt draft could not be saved.'); },
    });
  }

  isCheque(row: any): boolean {
    return row.paymentMethod === 'Cheque' || row.paymentMethod === 'Post-dated cheque';
  }

  cancelReceipt(row: any): void {
    const reason = window.prompt('Reason for cancelling this receipt?');
    if (!reason?.trim()) return;
    this.saving.set(true);
    this.api.post<any, any>(`/m11/receipts/${row.receiptId}/cancel`, {
      version: row.version, reason: reason.trim(),
    }).subscribe({
      next: () => {
        this.saving.set(false);
        this.notice.set('Receipt cancelled and allocations released.');
        this.load();
      },
      error: (err) => { this.saving.set(false); this.error.set(err?.error?.detail ?? 'Receipt cancellation failed.'); },
    });
  }

  chequeAction(row: any, action: 'Deposit' | 'Clear' | 'Bounce'): void {
    const reason = action === 'Bounce' ? window.prompt('Bounce reason?') : 'Cheque action';
    if (action === 'Bounce' && !reason?.trim()) return;
    this.saving.set(true);
    this.api.post<any, any>(`/m11/receipts/${row.receiptId}/cheque-action`, {
      version: row.version, action, reason: reason?.trim() || null, bounceChargeAmount: 0,
    }).subscribe({
      next: (res) => {
        this.saving.set(false);
        this.notice.set(`Cheque ${res.chequeStatus?.toLowerCase() ?? action.toLowerCase()}.`);
        this.load();
      },
      error: (err) => { this.saving.set(false); this.error.set(err?.error?.detail ?? 'Cheque action failed.'); },
    });
  }

  refundAdvance(row: any): void {
    if (this.saving()) return;
    this.error.set('');
    this.refundError.set('');
    this.notice.set('');
    this.refundDraft = {
      receiptId: row.receiptId, receiptNumber: row.number, receiptDate: row.receiptDate, version: row.version,
      available: Number((row.advanceAmount - (row.advanceRefundedAmount ?? 0)).toFixed(2)),
      amount: null, refundMethod: 'Bank transfer', refundDate: this.refundBusinessDate, reason: '',
      idempotencyKey: crypto.randomUUID(), attempt: null,
    };
  }

  closeRefund(event?: Event): void {
    event?.preventDefault();
    if (this.saving()) return;
    const checkReceipt = this.refundDraft?.attempt != null;
    this.refundDraft = null;
    if (checkReceipt) this.load();
  }

  submitRefund(): void {
    const draft = this.refundDraft;
    if (!draft || this.saving()) return;
    if (!draft.attempt) {
      const { version, amount, refundMethod, refundDate, idempotencyKey } = draft;
      const reason = draft.reason.trim();
      if (amount == null || amount <= 0 || amount > draft.available || Number(amount.toFixed(2)) !== amount ||
          !reason || !refundDate || refundDate < draft.receiptDate || refundDate > this.refundBusinessDate) {
        this.refundError.set('Enter an amount within the available advance, a valid refund date and a reason.');
        return;
      }
      draft.attempt = { version, amount, refundMethod, refundDate, reason, idempotencyKey };
    }
    this.refundError.set('');
    this.saving.set(true);
    this.api.post<{ voucherNumber: string; idempotent?: boolean }, RefundRequest>(
      `/m11/receipts/${draft.receiptId}/refund-advance`, draft.attempt).subscribe({
      next: result => {
        this.saving.set(false);
        this.refundDraft = null;
        this.notice.set(result.idempotent
          ? `Refund was already posted as voucher ${result.voucherNumber}.`
          : `Advance refund posted as voucher ${result.voucherNumber}.`);
        this.load();
      },
      error: err => {
        this.saving.set(false);
        const problem = firstValidationMessage(err?.error) ?? err?.error?.detail;
        if (err.status === 400) {
          draft.attempt = null;
          this.refundError.set(problem ?? 'Check the refund details and try again.');
        } else {
          this.refundError.set(problem ?? 'The refund result could not be confirmed. Retry the same refund before starting another.');
        }
      },
    });
  }

  loadNotes(): void {
    this.api.get<any[]>('/m11/notes').subscribe({
      next: (rows) => this.notesList.set(rows),
      error: () => this.error.set('Credit and debit notes unavailable.'),
    });
  }

  openNoteDrawer(): void {
    this.noteIdempotencyKey = crypto.randomUUID();
    this.noteForm = {
      noteType: 'CreditNote', customerPartyId: '', branchId: '', invoiceId: '',
      noteDate: new Date().toISOString().slice(0, 10), reasonCategory: 'RateDifference',
      reason: '', taxableAmount: 0, taxPercent: 18, taxTreatmentOverride: 'CGST+SGST',
    };
    this.openInvoices.set([]);
    this.noteOpen.set(true);
    this.loadReceiptOptions();
  }

  loadNoteInvoices(): void {
    if (!this.noteForm.customerPartyId || !this.noteForm.branchId) {
      this.openInvoices.set([]);
      return;
    }
    this.api.get<any>(`/m11/customers/${this.noteForm.customerPartyId}/open-invoices?branchId=${encodeURIComponent(this.noteForm.branchId)}`).subscribe({
      next: (data) => this.openInvoices.set(data.items),
      error: () => {},
    });
  }

  saveNoteDraft(): void {
    this.saving.set(true);
    this.api.post<any, any>('/m11/notes/drafts', {
      ...this.noteForm,
      invoiceId: this.noteForm.invoiceId || null,
      idempotencyKey: this.noteIdempotencyKey,
    }).subscribe({
      next: () => {
        this.saving.set(false);
        this.noteOpen.set(false);
        this.notice.set('Note draft created.');
        this.tab = 'notes';
        this.loadNotes();
      },
      error: (err) => { this.saving.set(false); this.error.set(err?.error?.detail ?? 'Could not save note draft.'); },
    });
  }

  postNote(note: any): void {
    this.saving.set(true);
    this.api.post<any, any>(`/m11/notes/${note.noteId}/post`, {
      version: note.version, reason: 'Posted after review',
    }).subscribe({
      next: (res) => {
        this.saving.set(false);
        this.notice.set(`${note.noteType} ${res.number} posted to accounting.`);
        this.loadNotes();
      },
      error: (err) => { this.saving.set(false); this.error.set(err?.error?.detail ?? 'Note posting failed.'); },
    });
  }

  cancelNote(note: any): void {
    const reason = window.prompt('Reason for cancelling note?');
    if (!reason?.trim()) return;
    this.saving.set(true);
    this.api.post<any, any>(`/m11/notes/${note.noteId}/cancel`, {
      version: note.version, reason: reason.trim(),
    }).subscribe({
      next: () => {
        this.saving.set(false);
        this.notice.set('Note cancelled.');
        this.loadNotes();
      },
      error: (err) => { this.saving.set(false); this.error.set(err?.error?.detail ?? 'Note cancellation failed.'); },
    });
  }

  loadStatement(): void {
    if (this.statementLoading()) return;
    if (!this.stmtFilter.customerPartyId) {
      this.error.set('Choose a customer to load their statement.');
      return;
    }
    const params = new URLSearchParams();
    if (this.stmtFilter.from && this.stmtFilter.to && this.stmtFilter.from > this.stmtFilter.to) {
      this.error.set('The statement start date must be on or before the end date.');
      return;
    }
    if (this.stmtFilter.branchId) params.set('branchId', this.stmtFilter.branchId);
    if (this.stmtFilter.from) params.set('from', this.stmtFilter.from);
    if (this.stmtFilter.to) params.set('to', this.stmtFilter.to);
    const qs = params.toString() ? `?${params.toString()}` : '';
    this.statement.set(null);
    this.error.set('');
    this.statementLoading.set(true);
    this.api.get<any>(`/m11/customers/${this.stmtFilter.customerPartyId}/statement${qs}`).subscribe({
      next: data => { this.statement.set(data); this.statementLoading.set(false); },
      error: error => { this.error.set(error?.error?.detail ?? 'Customer statement unavailable.'); this.statementLoading.set(false); },
    });
  }

  loadStatementOptions(): void {
    this.error.set('');
    this.api.get<ReturnType<typeof this.statementOptions>>('/m11/customer-statement-options').subscribe({
      next: data => this.statementOptions.set(data),
      error: () => this.error.set('Statement customers and branches are unavailable for your current scope.'),
    });
  }
}
