import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { ApiClient } from '../../core/api/api-client.service';
import { firstValidationMessage } from '../../core/http/api-error.interceptor';
import { GuidedWorkflowComponent } from '../../shared/ui/guided-workflow.component';
import { IconComponent } from '../../shared/ui/icon.component';
import { ModalDialogDirective } from '../../shared/ui/modal-dialog.directive';

interface Payment {
  supplierPaymentId: string;
  supplierPartyId: string;
  supplierName: string;
  branchId: string;
  number: string;
  paymentDate: string;
  paymentMode: string;
  referenceNumber: string;
  grossAmount: number;
  tdsAmount: number;
  netBankAmount: number;
  unallocatedAdvance: number;
  status: string;
  version: number;
  journalId: string;
}

interface Bill {
  supplierInvoiceId: string;
  supplierInvoiceNumber: string;
  outstanding: number;
}

interface PaymentPreview {
  tdsAmount: number;
  netBankAmount: number;
  category: string;
  authorizationReference: string;
}

interface WithholdingRule {
  category: string;
  effectiveFrom: string;
  effectiveTo: string | null;
  basis: string;
  threshold: number;
  ratePercent: number;
  authorizationReference: string;
}

interface Page<T> { rows: T[]; total: number; page: number; pageSize: number; }

@Component({
  selector: 'app-supplier-payments',
  imports: [CurrencyPipe, DatePipe, FormsModule, GuidedWorkflowComponent, IconComponent, ModalDialogDirective],
  templateUrl: './supplier-payments.component.html',
  styleUrl: './supplier-payments.component.scss',
})
export class SupplierPaymentsComponent implements OnInit {
  private readonly api = inject(ApiClient);
  private readonly root = '/m07/supplier-payments';
  private readonly rulePath = '/m07/settings/supplier-withholding';
  readonly canView = input(false);
  readonly canPost = input(false);
  readonly canReverse = input(false);
  readonly canConfigure = input(false);
  readonly close = output();
  protected readonly mode = signal<'register' | 'payment' | 'apply' | 'reverse' | 'withholding' | 'voucher'>('register');
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly notice = signal('');
  protected readonly register = signal<Page<Payment> | null>(null);
  protected readonly options = signal<{ branches: { id: string; name: string }[]; suppliers: { partyId: string; name: string }[] } | null>(null);
  protected readonly bills = signal<Bill[]>([]);
  protected readonly preview = signal<PaymentPreview | null>(null);
  protected readonly rules = signal<{ version: number; rules: WithholdingRule[] } | null>(null);
  protected readonly selected = signal<Payment | null>(null);
  protected readonly today = new Date(Date.now() + 330 * 60_000).toISOString().slice(0, 10);
  protected draft = this.newPayment();
  protected allocation: Record<string, number | null> = {};
  protected advance = { submissionId: '', supplierInvoiceId: '', amount: 0, applicationDate: this.today };
  protected reversal = { reversalDate: this.today, reason: '' };
  protected rule = this.newRule();

  ngOnInit(): void {
    if (this.canView()) void this.openRegister();
    else if (this.canPost()) void this.openPayment();
    else if (this.canConfigure()) void this.openWithholding();
  }

  protected dismiss(event?: Event): void {
    event?.preventDefault();
    if (!this.busy()) this.close.emit();
  }

  protected async openRegister(page = 1): Promise<void> {
    this.mode.set('register');
    await this.run(async () => this.register.set(await firstValueFrom(this.api.get<Page<Payment>>(`${this.root}?page=${page}`))));
  }

  protected async openPayment(): Promise<void> {
    this.mode.set('payment');
    this.draft = this.newPayment();
    this.clearBills();
    if (!this.options()) await this.run(async () => {
      this.options.set(await firstValueFrom(this.api.get<NonNullable<ReturnType<typeof this.options>>>(`${this.root}/options`)));
    });
  }

  protected clearBills(): void {
    this.clearPaymentPreview();
    this.bills.set([]);
    this.allocation = {};
  }

  protected clearPaymentPreview(): void {
    this.preview.set(null);
    this.draft.confirmedPaid = false;
  }

  protected async loadBills(): Promise<void> {
    const payment = this.selected();
    const supplier = this.mode() === 'apply' ? payment?.supplierPartyId : this.draft.supplierPartyId;
    const branch = this.mode() === 'apply' ? payment?.branchId : this.draft.branchId;
    if (!supplier || !branch) return;
    await this.run(async () => {
      const records = await firstValueFrom(this.api.get<Page<Bill>>(`/m07/payables?supplierId=${supplier}&branchId=${branch}&pageSize=100`));
      this.bills.set(records.rows);
      if (records.total > records.rows.length) this.notice.set('Showing the first 100 open bills by due date.');
    });
  }

  protected async previewPayment(): Promise<void> {
    this.clearPaymentPreview();
    await this.run(async () => {
      const { supplierPartyId, branchId, paymentDate, grossAmount } = this.draft;
      this.preview.set(await firstValueFrom(this.api.post<PaymentPreview, object>(`${this.root}/preview`,
        { supplierPartyId, branchId, paymentDate, grossAmount })));
    });
  }

  protected async postPayment(): Promise<void> {
    const preview = this.preview();
    if (!preview || !this.draft.confirmedPaid) return;
    const allocations = Object.entries(this.allocation).filter(([, amount]) => (amount ?? 0) > 0)
      .map(([supplierInvoiceId, amount]) => ({ supplierInvoiceId, amount }));
    await this.run(async () => {
      const posted = await firstValueFrom(this.api.post<Payment, object>(this.root,
        { ...this.draft, expectedNetAmount: preview.netBankAmount, allocations }));
      this.notice.set(`Payment ${posted.number} recorded.`);
      this.draft = this.newPayment();
      this.clearBills();
      await this.refreshRegister();
    });
  }

  protected openApplication(payment: Payment): void {
    this.selected.set(payment);
    this.mode.set('apply');
    this.advance = { submissionId: crypto.randomUUID(), supplierInvoiceId: '', amount: 0, applicationDate: this.today };
    this.clearBills();
    void this.loadBills();
  }

  protected async applyAdvance(): Promise<void> {
    const payment = this.selected();
    if (!payment) return;
    await this.run(async () => {
      await firstValueFrom(this.api.post(`${this.root}/${payment.supplierPaymentId}/apply-advance`, { ...this.advance, version: payment.version }));
      this.notice.set('Advance applied to the supplier bill.');
      await this.refreshRegister();
    });
  }

  protected openReversal(payment: Payment): void {
    this.selected.set(payment);
    this.reversal = { reversalDate: this.today, reason: '' };
    this.mode.set('reverse');
  }

  protected async reversePayment(): Promise<void> {
    const payment = this.selected();
    if (!payment) return;
    await this.run(async () => {
      await firstValueFrom(this.api.post(`${this.root}/${payment.supplierPaymentId}/reverse`, { ...this.reversal, version: payment.version }));
      this.notice.set('Payment reversed. Linked bill balances have been restored.');
      await this.refreshRegister();
    });
  }

  protected openVoucher(payment: Payment): void {
    this.selected.set(payment);
    this.mode.set('voucher');
  }

  protected printVoucher(): void { window.print(); }

  protected async openWithholding(): Promise<void> {
    this.mode.set('withholding');
    await this.run(async () => this.rules.set(await firstValueFrom(this.api.get<NonNullable<ReturnType<typeof this.rules>>>(this.rulePath))));
  }

  protected async addRule(): Promise<void> {
    const current = this.rules();
    if (!current) return;
    const rule = { ...this.rule, effectiveTo: this.rule.effectiveTo || null };
    if (rule.basis === 'Exempt') { rule.threshold = 0; rule.ratePercent = 0; }
    await this.run(async () => {
      const saved = await firstValueFrom(this.api.post<{ version: number; rule: WithholdingRule }, object>(this.rulePath,
        { version: current.version, rule }));
      this.rules.set({ version: saved.version, rules: [...current.rules, saved.rule] });
      this.rule = this.newRule();
      this.notice.set('Authorized withholding rule saved.');
    });
  }

  private async refreshRegister(): Promise<void> {
    if (!this.canView()) return;
    this.mode.set('register');
    this.register.set(null);
    try { this.register.set(await firstValueFrom(this.api.get<Page<Payment>>(this.root))); }
    catch { this.error.set('The transaction was saved. Reload the register to see the current balance.'); }
  }

  private async run(action: () => Promise<unknown>): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.notice.set('');
    this.error.set('');
    try { await action(); }
    catch (result) {
      const problem = (result as { error?: { detail?: string; title?: string; errors?: Record<string, string[]> } })?.error;
      this.error.set(firstValidationMessage(problem ?? null) ?? problem?.detail ?? problem?.title ?? 'The request could not be completed.');
    } finally { this.busy.set(false); }
  }

  private newPayment() {
    return { submissionId: crypto.randomUUID(), supplierPartyId: '', branchId: '', paymentDate: this.today,
      paymentMode: 'Bank', reference: '', grossAmount: 0, confirmedPaid: false };
  }

  private newRule(): WithholdingRule {
    return { category: '', effectiveFrom: this.today, effectiveTo: null, basis: 'Exempt', threshold: 0, ratePercent: 0, authorizationReference: '' };
  }
}
