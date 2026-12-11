import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ModalDialogDirective } from '../../shared/ui/modal-dialog.directive';
import { IconComponent } from '../../shared/ui/icon.component';
import { ApiClient } from '../../core/api/api-client.service';
import { finalize } from 'rxjs';

type TrialBalanceRow = { ledgerCode: string; debit: number; credit: number };
type TrialBalanceResponse = {
  balances: TrialBalanceRow[];
  totalDebit: number;
  totalCredit: number;
};
@Component({
  selector: 'app-m12-page',
  standalone: true,
  imports: [CommonModule, FormsModule, ModalDialogDirective, IconComponent, RouterLink],
  template: `
    <main class="workspace workroom">
      <header class="page-head"><div><h1>Accounting</h1>
        <p class="muted">Double-entry voucher engine, chart of accounts and trial balance.</p></div>
        <button class="primary" type="button" (click)="openJournal()">Manual journal</button></header>
          <p class="notice">Configure effective ledger mappings for the branch and GST registration before posting system vouchers.</p>
      <p class="error" role="alert" *ngIf="error()">{{ error() }}</p><p class="success" role="status" *ngIf="notice()">{{ notice() }}</p>
      <nav class="tabs crystal-tabs"><button [attr.aria-pressed]="tab === 'trial'" type="button" (click)="tab='trial'; loadTrialBalance()">Trial balance</button>
        <button [attr.aria-pressed]="tab === 'vouchers'" type="button" (click)="tab='vouchers'; loadVouchers()">Vouchers</button>
        <button [attr.aria-pressed]="tab === 'ledger'" type="button" (click)="tab='ledger'; loadAccounts()">General ledger</button>
        <button [attr.aria-pressed]="tab === 'statements'" type="button" (click)="tab='statements'; loadStatements()">Statements</button>
        <button [attr.aria-pressed]="tab === 'periods'" type="button" (click)="tab='periods'; loadPeriods()">Periods</button>
        <button [attr.aria-pressed]="tab === 'accounts'" type="button" (click)="tab='accounts'; loadAccounts()">Chart of accounts</button>
        <button [attr.aria-pressed]="tab === 'mappings'" type="button" (click)="tab='mappings'; loadMappings()">Ledger mappings</button></nav>
      <section class="panel" *ngIf="tab === 'trial'">
        <header><h2>Trial balance</h2><button class="secondary" type="button" (click)="loadTrialBalance()">Refresh</button></header>
        <p class="empty" *ngIf="!balances().length">No posted voucher balances exist yet.</p>
        <table *ngIf="balances().length"><thead><tr><th scope="col">Ledger</th><th scope="col" class="numeric">Debit</th><th scope="col" class="numeric">Credit</th></tr></thead>
          <tbody><tr *ngFor="let row of balances()"><td>{{ row.ledgerCode }}</td><td class="numeric">{{ row.debit | currency:'INR':'symbol':'1.2-2' }}</td><td class="numeric">{{ row.credit | currency:'INR':'symbol':'1.2-2' }}</td></tr></tbody>
          <tfoot><tr><th scope="col" class="numeric">Total</th><th scope="col">{{ totalDebit() | currency:'INR':'symbol':'1.2-2' }}</th><th scope="col">{{ totalCredit() | currency:'INR':'symbol':'1.2-2' }}</th></tr></tfoot></table>
      </section>
      <section class="panel" *ngIf="tab === 'vouchers'">
        <header><h2>Posted vouchers</h2><button class="secondary" type="button" (click)="loadVouchers()">Refresh</button></header>
        <p class="empty" *ngIf="!vouchers().length">No posted vouchers.</p>
        <table *ngIf="vouchers().length"><thead><tr><th scope="col">Number</th><th scope="col">Date</th><th scope="col">Type</th><th scope="col">Source</th><th scope="col" class="numeric">Debit</th><th scope="col" class="numeric">Credit</th><th></th></tr></thead>
          <tbody><tr *ngFor="let row of vouchers()"><td>{{ row.number }}</td><td>{{ row.voucherDate | date:'mediumDate' }}</td>
            <td>{{ row.voucherType }}</td><td>{{ row.sourceModule }}</td><td class="numeric">{{ row.totalDebit | currency:'INR':'symbol':'1.2-2' }}</td><td class="numeric">{{ row.totalCredit | currency:'INR':'symbol':'1.2-2' }}</td>
            <td><button class="secondary" type="button" (click)="openVoucherDetail(row.voucherId)">View</button></td></tr></tbody></table>
      </section>
      <section class="panel" *ngIf="tab === 'ledger'">
        <header><h2>General ledger</h2></header>
        <div class="mapping-form">
          <label>Ledger<select [(ngModel)]="ledgerFilter.ledgerCode" name="glCode">
            <option value="">All ledgers</option>
            <option *ngFor="let a of accounts()" [value]="a.code">{{ a.code }} · {{ a.name }}</option>
          </select></label>
          <label>From<input type="date" [(ngModel)]="ledgerFilter.from" name="glFrom"></label>
          <label>To<input type="date" [(ngModel)]="ledgerFilter.to" name="glTo"></label>
          <button class="primary" type="button" (click)="loadLedgerBook()">Load ledger</button>
        </div>
        <div *ngIf="ledgerBook()">
          <p class="notice">Opening balance: {{ ledgerBook().openingBalance | currency:'INR':'symbol':'1.2-2' }} · Closing balance: <strong>{{ ledgerBook().closingBalance | currency:'INR':'symbol':'1.2-2' }}</strong></p>
          <table><thead><tr><th scope="col">Date</th><th scope="col">Voucher</th><th scope="col">Ledger</th><th scope="col">Narration</th><th scope="col" class="numeric">Debit</th><th scope="col" class="numeric">Credit</th><th scope="col" class="numeric">Balance</th></tr></thead>
            <tbody><tr *ngFor="let e of ledgerBook().entries"><td>{{ e.voucherDate | date:'mediumDate' }}</td><td>{{ e.number }}</td><td>{{ e.ledgerCode }}</td><td>{{ e.narration }}</td>
              <td class="numeric">{{ e.debit | currency:'INR':'symbol':'1.2-2' }}</td><td class="numeric">{{ e.credit | currency:'INR':'symbol':'1.2-2' }}</td><td class="numeric">{{ e.runningBalance | currency:'INR':'symbol':'1.2-2' }}</td></tr></tbody></table>
        </div>
      </section>
      <section class="panel" *ngIf="tab === 'statements'">
        <header><h2>Financial statements</h2><button class="secondary" type="button" (click)="loadStatements()">Refresh</button></header>
        <div class="mapping-form">
          <label>From<input type="date" [(ngModel)]="stmtFilter.from" name="plFrom"></label>
          <label>To / As of<input type="date" [(ngModel)]="stmtFilter.to" name="plTo"></label>
          <button class="primary" type="button" (click)="loadStatements()">Generate statements</button>
          <button class="secondary" type="button" [disabled]="exportingVouchers() || !stmtFilter.from || !stmtFilter.to || stmtFilter.from > stmtFilter.to"
            (click)="exportTallyVouchers()">{{ exportingVouchers() ? 'Downloading…' : 'Download Tally voucher XML' }}</button>
        </div>
        <div *ngIf="statements()" class="two">
          <div><h3>Profit & Loss</h3>
            <p class="notice">Income {{ statements().profitAndLoss.totalIncome | currency:'INR':'symbol':'1.2-2' }} · Expenses {{ statements().profitAndLoss.totalExpenses | currency:'INR':'symbol':'1.2-2' }} · Net profit <strong>{{ statements().profitAndLoss.netProfit | currency:'INR':'symbol':'1.2-2' }}</strong></p>
          </div>
          <div><h3>Balance Sheet</h3>
            <p class="notice">Assets {{ statements().balanceSheet.totalAssets | currency:'INR':'symbol':'1.2-2' }} · Liabilities + Equity {{ statements().balanceSheet.totalLiabilitiesAndEquity | currency:'INR':'symbol':'1.2-2' }}</p>
          </div>
        </div>
      </section>
      <section class="panel" *ngIf="tab === 'periods'">
        <header><h2>Financial period control</h2><button class="secondary" type="button" (click)="loadPeriods()">Refresh</button></header>
        <div class="mapping-form">
          <label>Month start (YYYY-MM-01)<input type="date" [(ngModel)]="periodForm.periodStart" name="periodStart"></label>
          <label>Reason<input [(ngModel)]="periodForm.reason" name="periodReason"></label>
          <button class="primary" type="button" (click)="lockPeriod()">Lock month</button>
        </div>
        <table *ngIf="periods().length"><thead><tr><th scope="col">Period</th><th scope="col">Status</th><th scope="col">Reason</th><th></th></tr></thead>
          <tbody><tr *ngFor="let p of periods()"><td>{{ p.periodStart }} – {{ p.periodEnd }}</td><td>{{ p.isLocked ? 'Locked' : 'Open' }}</td><td>{{ p.lockReason || '—' }}</td>
            <td><button *ngIf="p.isLocked" class="link" type="button" (click)="unlockPeriod(p)">Unlock</button></td></tr></tbody></table>
      </section>
      <section class="panel" *ngIf="tab === 'accounts'">
        <header><h2>Configured accounts</h2><button class="secondary" type="button" (click)="loadAccounts()">Refresh</button></header>
        <p class="notice">Tenant ledger accounts are stored in the existing onboarding chart and audited on change. Used accounts cannot be deactivated; mappings require compatible account groups.</p>
        <form class="mapping-form" (ngSubmit)="createAccount()">
          <label>Account code<input [(ngModel)]="ledgerForm.code" name="ledgerCode" required maxlength="64"></label>
          <label>Account name<input [(ngModel)]="ledgerForm.name" name="ledgerName" required maxlength="120"></label>
          <label>Account group<select [(ngModel)]="ledgerForm.group" name="ledgerGroup" required><option *ngFor="let group of accountGroups" [value]="group">{{ group }}</option></select></label>
          <button class="primary" type="submit" [disabled]="saving()">Add ledger account</button>
        </form>
        <table *ngIf="accounts().length"><thead><tr><th scope="col">Code</th><th scope="col">Account</th><th scope="col">Group</th><th scope="col">Status</th><th></th></tr></thead>
          <tbody><tr *ngFor="let row of accounts()"><td>{{ row.code }}</td><td>{{ row.name }}</td><td>{{ row.group }}</td><td>{{ row.isActive ? 'Active' : 'Inactive' }}</td><td><button *ngIf="!row.isSystem" class="link" type="button" (click)="renameAccount(row)">Rename</button> <button *ngIf="row.isActive && !row.isSystem" class="link" type="button" (click)="deactivateAccount(row)">Deactivate</button></td></tr></tbody></table>
      </section>
      <section class="panel" *ngIf="tab === 'mappings'">
        <header><div><h2>Tenant accounting mappings</h2><p class="muted">Mappings are branch/GSTIN scoped, effective dated and audited. Posting remains fail-closed when a required active mapping is absent.</p></div><button class="secondary" type="button" (click)="loadMappings()">Refresh</button></header>
        <form class="mapping-form" (ngSubmit)="createMapping()">
          <label>Branch<select [(ngModel)]="mappingForm.branchId" name="mappingBranch" required><option value="">Choose branch</option><option *ngFor="let branch of mappingData()?.branches" [value]="branch.id">{{ branch.name }} · {{ branch.gstin }}</option></select></label>
          <label>Posting role<select [(ngModel)]="mappingForm.mappingCode" name="mappingCode" required><option *ngFor="let code of mappingData()?.codes" [value]="code">{{ code }}</option></select></label>
          <label>Ledger account<select [(ngModel)]="mappingForm.ledgerCode" name="mappingLedger" required><option value="">Choose active account</option><option *ngFor="let account of mappingData()?.accounts" [value]="account.code">{{ account.code }} · {{ account.name }} ({{ account.group }})</option></select></label>
          <label>Effective from<input [(ngModel)]="mappingForm.effectiveFrom" name="mappingFrom" type="date" required></label>
          <label>Effective to (optional)<input [(ngModel)]="mappingForm.effectiveTo" name="mappingTo" type="date"></label>
          <button class="primary" type="submit" [disabled]="saving()">Save mapping</button>
        </form>
        <p class="empty" *ngIf="!mappingData()?.items?.length">No tenant mappings configured. Invoice and receipt posting will reject missing mappings.</p>
        <div class="table-wrap crystal-table-region" tabindex="0" role="region" aria-label="Results table" *ngIf="mappingData()?.items?.length"><table><thead><tr><th scope="col">Branch / GSTIN</th><th scope="col">Role</th><th scope="col">Ledger</th><th scope="col">Effective range</th><th scope="col">Status</th><th></th></tr></thead>
          <tbody><tr *ngFor="let row of mappingData()?.items"><td>{{ branchName(row.branchId) }}<small>{{ row.gstin }}</small></td><td>{{ row.mappingCode }}</td><td>{{ row.ledgerCode }}</td><td>{{ row.effectiveFrom }} – {{ row.effectiveTo || 'open' }}</td><td>{{ row.isActive ? 'Active' : 'Inactive' }}</td><td><button *ngIf="row.isActive" class="link" type="button" (click)="deactivateMapping(row)">Deactivate</button></td></tr></tbody></table></div>
      </section>
      <dialog appModal class="drawer form-drawer" *ngIf="journalOpen()" aria-label="Manual voucher form" (cancel)="journalOpen.set(false)" (dismiss)="journalOpen.set(false)">
        <header><div><h2>Journal / Contra</h2></div>
          <button class="crystal-icon-button" type="button" (click)="journalOpen.set(false)" aria-label="Close"><app-icon name="close" /></button></header>
        <form class="form" (ngSubmit)="postJournal()">
          <fieldset class="form-grouping adhoc-grid"><legend>Voucher details</legend>
          <label>Voucher type<select [(ngModel)]="form.voucherType" name="type"><option>Journal</option><option>Contra</option></select></label>
          <label>Branch ID<input [(ngModel)]="form.branchId" name="branch" required></label>
          <label>Date<input [(ngModel)]="form.voucherDate" name="date" type="date" required></label>
          <label class="full-field">Narration<input [(ngModel)]="form.narration" name="narration" required></label>
          </fieldset>
          <fieldset class="form-grouping"><legend>Ledger entries</legend>
          <div class="entry" *ngFor="let line of lines; let i=index">
            <div class="entry-head"><strong>Line {{ i+1 }}</strong><button *ngIf="lines.length > 2" class="link" type="button" (click)="lines.splice(i,1)">Remove</button></div>
            <label>Ledger account<select [(ngModel)]="line.ledgerCode" [name]="'ledger-' + i" required>
              <option value="">Choose active ledger</option>
              <option *ngFor="let account of activeAccounts()" [value]="account.code">{{ account.code }} · {{ account.name }}</option>
            </select></label>
            <div class="two"><label>Debit<input [(ngModel)]="line.debit" [name]="'debit-' + i" type="number" min="0" step="0.01"></label>
              <label>Credit<input [(ngModel)]="line.credit" [name]="'credit-' + i" type="number" min="0" step="0.01"></label></div>
            <label>Party ID, if control account<input [(ngModel)]="line.partyId" [name]="'party-' + i"></label>
            <label>Line narration<input [(ngModel)]="line.narration" [name]="'line-note-' + i"></label>
          </div>
          <button class="secondary" type="button" (click)="addLine()">Add line</button>
          </fieldset>
          <p class="notice">Debit total {{ debitTotal() | currency:'INR':'symbol':'1.2-2' }} · Credit total {{ creditTotal() | currency:'INR':'symbol':'1.2-2' }}. Server enforces exact balance, ledger membership, party dimensions and period lock.</p>
          <button class="primary" type="submit" [disabled]="saving()">Post balanced voucher</button>
        </form>
      </dialog>
      <dialog appModal class="drawer" *ngIf="voucherDetail()" aria-label="Voucher detail" (cancel)="voucherDetail.set(null)" (dismiss)="voucherDetail.set(null)">
        <header><div><h2>{{ voucherDetail().voucher.number }}</h2></div>
          <button class="crystal-icon-button" type="button" (click)="voucherDetail.set(null)" aria-label="Close"><app-icon name="close" /></button></header>
        <p class="notice">{{ voucherDetail().voucher.voucherDate | date:'mediumDate' }} · {{ voucherDetail().voucher.voucherType }} · Source: {{ voucherDetail().voucher.sourceModule }}</p>
    @if (voucherDetail().reversedBy; as reversal) {
      <p>Reversed by <a [routerLink]="['/m12/accounting/vouchers', reversal.voucherId]" target="_blank" rel="noopener">{{ reversal.number }}</a>
        on {{ reversal.voucherDate | date:'mediumDate' }}.</p>
    } @else if (voucherDetail().voucher.reversalOfVoucherId; as originalId) {
      <p><a [routerLink]="['/m12/accounting/vouchers', originalId]" target="_blank" rel="noopener">Open original voucher</a></p>
    }
        <table><thead><tr><th scope="col">Ledger</th><th scope="col">Narration</th><th scope="col" class="numeric">Debit</th><th scope="col" class="numeric">Credit</th></tr></thead>
          <tbody><tr *ngFor="let l of voucherDetail().lines"><td>{{ l.ledgerCode }}</td><td>{{ l.narration }}</td><td class="numeric">{{ l.debit | currency:'INR':'symbol':'1.2-2' }}</td><td class="numeric">{{ l.credit | currency:'INR':'symbol':'1.2-2' }}</td></tr></tbody></table>
        <div *ngIf="voucherDetail().voucher.sourceModule === 'Manual' && !voucherDetail().voucher.reversalOfVoucherId && !voucherDetail().reversedBy" style="margin-top:16px">
          <button class="secondary" type="button" [disabled]="saving()" (click)="reverseVoucher(voucherDetail().voucher)">Reverse manual voucher</button>
        </div>
      </dialog>
    </main>
  `,
  styles: [`
    .workspace{color:var(--ink,#292723)}
    .page-head{display:flex;justify-content:space-between;align-items:flex-start}.eyebrow{font-size:var(--font-size-xs);letter-spacing:.12em;color:var(--brand);font-weight:700}
    h1{font-size:var(--font-page-title);margin:var(--space-1) 0}.muted,small{color:var(--text-secondary)}.primary,.secondary{border:0;border-radius:var(--radius-md);padding:var(--space-3) var(--space-3);cursor:pointer}
    .primary{background:var(--copper-action);color:var(--text-inverse)}.secondary{background:var(--surface-hover);color:var(--text-primary)}.notice{background:var(--info-light);padding:var(--space-3);border-radius:var(--radius-md);font-size:var(--font-size-sm);line-height:1.5}
    .error{color:var(--danger)}.success{color:var(--success)}
    .panel{background:var(--surface-raised);border:1px solid var(--border-default);border-radius:var(--radius-lg);padding:var(--space-4)}.panel header{display:flex;justify-content:space-between;align-items:center}
    table{width:100%;border-collapse:collapse}th,td{text-align:left;padding:var(--space-3);border-bottom:1px solid var(--border-default);font-size:var(--font-size-sm)}
    th{color:var(--text-secondary)}.empty{padding:var(--space-4);color:var(--text-secondary)}
    .drawer{position:fixed;right:0;top:0;bottom:0;width:min(700px,96vw);overflow:auto;background:var(--surface-hover);padding:var(--space-6);z-index:11}
    .drawer header{display:flex;justify-content:space-between;border-bottom:1px solid var(--border-default);padding-bottom:16px}.drawer h2{margin:var(--space-1) 0}
    .icon{border:0;background:none;font-size:var(--font-size-3xl);cursor:pointer}.form{display:grid;gap:var(--space-3);padding:var(--space-4) 0}.form label,.mapping-form label{display:grid;gap:var(--space-2);font-size:var(--font-size-sm)}.mapping-form{display:grid;grid-template-columns:repeat(auto-fit,minmax(200px,1fr));gap:var(--space-3);margin:var(--space-4) 0}.mapping-form label{font-size:var(--font-size-sm)}.link{border:0;background:none;color:var(--text-primary);cursor:pointer}
    input,select{font:inherit;padding:var(--space-2) var(--space-3);border:1px solid var(--control-border);border-radius:var(--radius-md)}.entry{padding:var(--space-3);background:var(--surface-raised);border:1px solid var(--border-default);border-radius:var(--radius-md)}
    .entry-head,.two{display:flex;justify-content:space-between;gap:var(--space-3)}.two>*{flex:1}.link{border:0;color:var(--text-primary);background:none}
    @media(max-width:740px){.workspace{}.page-head{align-items:center}.two{flex-direction:column}}
  `],
})
export class M12Page implements OnInit {
  private readonly api = inject(ApiClient);
  private readonly route = inject(ActivatedRoute, { optional: true });
  readonly accounts = signal<any[]>([]);
  readonly ledgerVersion = signal(0);
  readonly mappingData = signal<any | null>(null);
  readonly vouchers = signal<any[]>([]);
  readonly balances = signal<TrialBalanceRow[]>([]);
  private readonly trialBalanceTotals = signal<Pick<TrialBalanceResponse, 'totalDebit' | 'totalCredit'> | null>(null);
  readonly voucherDetail = signal<any | null>(null);
  readonly ledgerBook = signal<any | null>(null);
  readonly statements = signal<any | null>(null);
  readonly periods = signal<any[]>([]);
  readonly journalOpen = signal(false);
  readonly saving = signal(false);
  readonly exportingVouchers = signal(false);
  readonly error = signal('');
  readonly notice = signal('');
  tab = 'trial';
  form: any = {};
  mappingForm: any = {};
  ledgerForm: any = { code: "", name: "", group: "Assets" };
  ledgerFilter = { ledgerCode: '', from: '', to: '' };
  stmtFilter = { from: '', to: '' };
  periodForm = { periodStart: '', reason: '' };
  accountGroups = ["Assets", "Liabilities", "Equity", "Income", "Expenses"];
  lines: any[] = [];

  ngOnInit(): void {
    this.resetForm();
    this.resetMappingForm();
    const voucherId = this.route?.snapshot.paramMap.get('voucherId');
    if (voucherId) {
      this.tab = 'vouchers';
      this.loadVouchers();
      this.openVoucherDetail(voucherId);
    } else {
      this.loadTrialBalance();
    }
  }

  exportTallyVouchers(): void {
    const { from, to } = this.stmtFilter;
    if (!from || !to || from > to || this.exportingVouchers()) return;

    this.error.set('');
    this.notice.set('');
    this.exportingVouchers.set(true);
    const query = new URLSearchParams({ from, to });
    this.api.getBlob(`/m12/statements/tally-export?${query}`).pipe(finalize(() => this.exportingVouchers.set(false))).subscribe({
      next: (file) => {
        const url = URL.createObjectURL(file);
        const link = document.createElement('a');
        link.href = url;
        link.download = `tally-vouchers-${from}-${to}.xml`;
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        this.notice.set('Posted voucher XML downloaded.');
      },
      error: ({ status }) => this.error.set(status === 403 || status === 401
        ? 'Your accounting access does not cover this export.'
        : 'Voucher XML could not be downloaded. Try again.'),
    });
  }
  loadMappings(): void {
    this.error.set('');
    this.api.get<any>('/m12/ledger-mappings').subscribe({
      next: (data) => this.mappingData.set(data),
      error: (error) => this.error.set(error?.error?.detail ?? 'Ledger mappings unavailable; confirm M12 and mapping-view permission.'),
    });
  }
  private resetMappingForm(): void {
    this.mappingForm = { mappingCode: 'Receivables', branchId: '', ledgerCode: '',
      effectiveFrom: new Date().toISOString().slice(0, 10), effectiveTo: '' };
  }
  branchName(branchId: string): string {
    return this.mappingData()?.branches?.find((branch: any) => branch.id === branchId)?.name ?? branchId;
  }
  createMapping(): void {
    if (!this.mappingForm.branchId || !this.mappingForm.mappingCode || !this.mappingForm.ledgerCode || !this.mappingForm.effectiveFrom ||
        (this.mappingForm.effectiveTo && this.mappingForm.effectiveTo < this.mappingForm.effectiveFrom)) {
      this.error.set('Choose a branch, posting role, active account and valid effective dates.'); return;
    }
    this.saving.set(true);
    this.api.post<any, any>('/m12/ledger-mappings', {
      ...this.mappingForm, effectiveTo: this.mappingForm.effectiveTo || null,
    }).subscribe({
      next: () => { this.saving.set(false); this.notice.set('Effective-dated ledger mapping saved and audited.'); this.resetMappingForm(); this.loadMappings(); },
      error: (error) => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Ledger mapping could not be saved.'); },
    });
  }
  deactivateMapping(row: any): void {
    const reason = window.prompt('Reason for deactivating this mapping?');
    if (!reason?.trim()) return;
    this.saving.set(true);
    this.api.post<any, any>(`/m12/ledger-mappings/${row.mappingId}/deactivate`, { version: row.version, reason }).subscribe({
      next: () => { this.saving.set(false); this.notice.set('Mapping deactivated and audit recorded.'); this.loadMappings(); },
      error: (error) => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Mapping could not be deactivated.'); },
    });
  }
  loadAccounts(): void {
    this.api.get<any>('/m12/accounts').subscribe({
      next: (data) => { this.accounts.set(data.items); this.ledgerVersion.set(data.version); },
      error: () => this.error.set('Chart of accounts unavailable.'),
    });
  }
  activeAccounts(): any[] { return this.accounts().filter(account => account.isActive); }
  openJournal(): void {
    this.resetForm();
    this.journalOpen.set(true);
    this.loadAccounts();
  }
  createAccount(): void {
    if (!/^[A-Za-z0-9][A-Za-z0-9_-]{1,63}$/.test(this.ledgerForm.code.trim()) ||
        this.ledgerForm.name.trim().length < 2 || !this.accountGroups.includes(this.ledgerForm.group)) {
      this.error.set('Enter a valid account code, name and group.'); return;
    }
    this.saving.set(true);
    this.api.post<any, any>('/m12/accounts', { ...this.ledgerForm, version: this.ledgerVersion() }).subscribe({
      next: () => { this.saving.set(false); this.notice.set('Tenant ledger account added and audited.'); this.ledgerForm = { code: '', name: '', group: 'Assets' }; this.loadAccounts(); this.loadMappings(); },
      error: (error) => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Ledger account could not be added.'); },
    });
  }
  renameAccount(row: any): void {
    const name = window.prompt('New account name', row.name);
    if (!name?.trim() || name.trim() === row.name) return;
    this.saving.set(true);
    this.api.put<any, any>(`/m12/accounts/${encodeURIComponent(row.code)}`, {
      version: this.ledgerVersion(), name,
    }).subscribe({
      next: () => { this.saving.set(false); this.notice.set('Tenant ledger account renamed and audited.'); this.loadAccounts(); },
      error: (error) => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Ledger account could not be renamed.'); },
    });
  }
  deactivateAccount(row: any): void {
    const reason = window.prompt('Reason for deactivating this account?');
    if (!reason?.trim()) return;
    this.saving.set(true);
    this.api.post<any, any>(`/m12/accounts/${encodeURIComponent(row.code)}/deactivate`, {
      version: this.ledgerVersion(), reason,
    }).subscribe({
      next: () => { this.saving.set(false); this.notice.set('Ledger account deactivated and audited.'); this.loadAccounts(); this.loadMappings(); },
      error: (error) => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Ledger account could not be deactivated.'); },
    });
  }
  loadVouchers(): void {
    this.api.get<any>('/m12/vouchers').subscribe({
      next: (data) => this.vouchers.set(data.items), error: () => this.error.set('Voucher list unavailable.'),
    });
  }
  totalDebit(): number { return this.trialBalanceTotals()?.totalDebit ?? 0; }
  totalCredit(): number { return this.trialBalanceTotals()?.totalCredit ?? 0; }

  loadTrialBalance(): void {
    this.error.set('');
    this.api.get<TrialBalanceResponse>('/m12/trial-balance').subscribe({
      next: (data) => {
        this.balances.set(data.balances);
        this.trialBalanceTotals.set({ totalDebit: data.totalDebit, totalCredit: data.totalCredit });
      },
      error: () => {
        this.balances.set([]);
        this.trialBalanceTotals.set(null);
        this.error.set('Trial balance unavailable.');
      },
    });
  }
  addLine(): void { this.lines.push({ ledgerCode: '', partyId: '', debit: 0, credit: 0, narration: '' }); }
  debitTotal(): number { return this.lines.reduce((sum, line) => sum + Number(line.debit || 0), 0); }
  creditTotal(): number { return this.lines.reduce((sum, line) => sum + Number(line.credit || 0), 0); }
  private resetForm(): void {
    this.form = { voucherType: 'Journal', branchId: '', voucherDate: new Date().toISOString().slice(0, 10), narration: '' };
    this.lines = [
      { ledgerCode: '', partyId: '', debit: 0, credit: 0, narration: '' },
      { ledgerCode: '', partyId: '', debit: 0, credit: 0, narration: '' },
    ];
  }
  postJournal(): void {
    if (this.saving()) return;
    this.saving.set(true);
    this.api.post<any, any>('/m12/vouchers/manual', {
      ...this.form, idempotencyKey: crypto.randomUUID(),
      lines: this.lines.map(x => ({
        ...x, partyId: x.partyId || null,
        branchId: this.form.branchId, siteId: null, salesOrderId: null, tripId: null,
      })),
    }).subscribe({
      next: (voucher) => {
        this.saving.set(false); this.journalOpen.set(false); this.notice.set(`Voucher ${voucher.number} posted.`);
        this.loadTrialBalance(); this.loadVouchers();
      },
      error: (error) => { this.saving.set(false); this.error.set(error?.error?.detail ?? 'Voucher could not be posted.'); },
    });
  }

  openVoucherDetail(voucherId: string): void {
    this.api.get<any>(`/m12/vouchers/${voucherId}`).subscribe({
      next: (data) => this.voucherDetail.set(data),
      error: () => this.error.set('Voucher detail unavailable.'),
    });
  }

  reverseVoucher(voucher: any): void {
    const reason = window.prompt('Reason for reversing this manual voucher?');
    if (!reason?.trim()) return;
    this.saving.set(true);
    this.api.post<any, any>(`/m12/vouchers/${voucher.voucherId}/reverse`, {
      reason: reason.trim(),
    }).subscribe({
      next: (rev) => {
        this.saving.set(false);
        this.notice.set(`Reversal voucher ${rev.number} posted.`);
        this.openVoucherDetail(voucher.voucherId);
        this.loadVouchers();
        this.loadTrialBalance();
      },
      error: (err) => { this.saving.set(false); this.error.set(err?.error?.detail ?? 'Voucher reversal failed.'); },
    });
  }

  loadLedgerBook(): void {
    const params = new URLSearchParams();
    if (this.ledgerFilter.ledgerCode) params.set('ledgerCode', this.ledgerFilter.ledgerCode);
    if (this.ledgerFilter.from) params.set('from', this.ledgerFilter.from);
    if (this.ledgerFilter.to) params.set('to', this.ledgerFilter.to);
    const qs = params.toString() ? `?${params.toString()}` : '';
    this.api.get<any>(`/m12/ledger${qs}`).subscribe({
      next: (data) => this.ledgerBook.set(data),
      error: () => this.error.set('General ledger unavailable.'),
    });
  }

  loadStatements(): void {
    const params = new URLSearchParams();
    if (this.stmtFilter.from) params.set('from', this.stmtFilter.from);
    if (this.stmtFilter.to) params.set('to', this.stmtFilter.to);
    const qs = params.toString() ? `?${params.toString()}` : '';
    this.api.get<any>(`/m12/statements${qs}`).subscribe({
      next: (data) => this.statements.set(data),
      error: () => this.error.set('Financial statements unavailable.'),
    });
  }

  loadPeriods(): void {
    this.api.get<any[]>('/m12/periods').subscribe({
      next: (rows) => this.periods.set(rows),
      error: () => this.error.set('Financial periods unavailable.'),
    });
  }

  lockPeriod(): void {
    if (!this.periodForm.periodStart || !this.periodForm.reason.trim()) {
      this.error.set('Enter a month start date (YYYY-MM-01) and lock reason.');
      return;
    }
    const start = new Date(`${this.periodForm.periodStart}T00:00:00Z`);
    const end = new Date(Date.UTC(start.getUTCFullYear(), start.getUTCMonth() + 1, 0));
    this.saving.set(true);
    this.api.post<any, any>('/m12/periods/lock', {
      periodStart: this.periodForm.periodStart,
      periodEnd: end.toISOString().slice(0, 10),
      isLocked: true,
      lockReason: this.periodForm.reason.trim(),
    }).subscribe({
      next: () => {
        this.saving.set(false);
        this.periodForm = { periodStart: '', reason: '' };
        this.notice.set('Financial period locked.');
        this.loadPeriods();
      },
      error: (err) => { this.saving.set(false); this.error.set(err?.error?.detail ?? 'Period lock failed.'); },
    });
  }

  unlockPeriod(p: any): void {
    const reason = window.prompt('Reason for unlocking this period?');
    if (!reason?.trim()) return;
    this.saving.set(true);
    this.api.post<any, any>('/m12/periods/unlock', {
      periodStart: p.periodStart, reason: reason.trim(),
    }).subscribe({
      next: () => {
        this.saving.set(false);
        this.notice.set('Financial period unlocked.');
        this.loadPeriods();
      },
      error: (err) => { this.saving.set(false); this.error.set(err?.error?.detail ?? 'Period unlock failed.'); },
    });
  }
}
