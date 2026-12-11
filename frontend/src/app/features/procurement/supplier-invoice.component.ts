import { CommonModule } from '@angular/common';
import { Component, inject, input, output, signal } from '@angular/core';
import { FormsModule, NgForm } from '@angular/forms';
import { ApiClient } from '../../core/api/api-client.service';

interface ReceiptMatch {
  goodsReceiptLineId: string;
  receiptNumber: string;
  productNameSnapshot: string;
  unitCode: string;
  orderedQuantity: number;
  receivedQuantity: number;
  acceptedQuantity: number;
  availableQuantity: number;
  rate: number;
  gstPercent: number;
}

interface InvoiceReference {
  supplierInvoiceId: string;
  supplierInvoiceNumber: string;
  number: string;
  status: string;
  total: number | null;
  version: number;
  canReverse?: boolean;
}

interface MatchEntry {
  source: ReceiptMatch;
  selected: boolean;
  quantity: string;
  rate: string;
  cgst: string;
  sgst: string;
  igst: string;
  itcEligible: boolean | null;
}

@Component({
  selector: 'app-supplier-invoice',
  imports: [CommonModule, FormsModule],
  template: `
    <section class="form-section" aria-label="Supplier invoices">
      <h3>Supplier invoices</h3>
      @if (!invoices().length) { <p>No supplier invoices are recorded.</p> }
      @for (invoice of invoices(); track invoice.supplierInvoiceId) {
        <div class="receipt-match">
          <strong>{{ invoice.supplierInvoiceNumber }}</strong>
          <span>{{ invoice.status }} @if (invoice.status !== 'Pending approval') { · {{ invoice.number }} }</span>
          @if (invoice.total !== null) {
            <span>{{ invoice.total | currency:'INR':'symbol':'1.2-2' }}</span>
          }
          @if (canPost() && invoice.status === 'Pending approval') {
            <button class="crystal-secondary" type="button" [disabled]="busy()" (click)="postApproved(invoice)">Post after approval</button>
          }
          @if (invoice.canReverse && reversing() !== invoice.supplierInvoiceId) {
            <button class="crystal-secondary" type="button" [disabled]="busy()" (click)="selectReversal(invoice)">Reverse invoice</button>
          }
          @if (reversing() === invoice.supplierInvoiceId) {
            <form #reversal="ngForm" class="form-section" (ngSubmit)="reverse(invoice, reversal)">
              <label>Reversal date<input type="date" name="reversalDate" [(ngModel)]="reversalDate" required></label>
              <label>Reason<textarea name="reversalReason" [(ngModel)]="reversalReason" required maxlength="200"></textarea></label>
              <div class="actions">
                <button class="crystal-primary" type="submit" [disabled]="busy() || reversal.invalid">Post reversal</button>
                <button class="crystal-secondary" type="button" [disabled]="busy()" (click)="reversing.set(null)">Cancel</button>
              </div>
            </form>
          }
        </div>
      }
      @if (canPost() && entries() === null) {
        <button class="crystal-secondary" type="button" [disabled]="busy()" (click)="loadMatches()">Match supplier invoice</button>
      }
      @if (message()) { <p role="status">{{ message() }}</p> }
      @if (error()) { <p role="alert">{{ error() }}</p> }
      @if (entries(); as matches) {
        @if (!matches.length) {
          <p>No accepted, unbilled receipt quantities are available.</p>
          <button class="crystal-secondary" type="button" (click)="entries.set(null)">Close match panel</button>
        } @else {
          <form #matchForm="ngForm" class="form-section" (ngSubmit)="submit(matchForm, matches)">
            <label>Supplier document number<input name="documentNumber" [(ngModel)]="documentNumber" required maxlength="80"></label>
            <div class="invoice-fields">
              <label>Invoice date<input name="invoiceDate" [(ngModel)]="invoiceDate" type="date" required></label>
              <label>Due date<input name="dueDate" [(ngModel)]="dueDate" type="date" [min]="invoiceDate" required></label>
              <label>Place of supply state code<input name="placeOfSupply" [(ngModel)]="placeOfSupply" required pattern="[0-9]{2}" inputmode="numeric" maxlength="2"></label>
              <label>Supplier document total (₹)<input name="total" [(ngModel)]="total" required pattern="[0-9]+([.][0-9]{1,2})?" inputmode="decimal"></label>
            </div>
            <label class="include"><input type="checkbox" name="forwardCharge" [(ngModel)]="forwardChargeConfirmed" required>
              I verified that the document uses forward-charge GST.</label>
            @for (line of matches; track line.source.goodsReceiptLineId; let i = $index) {
              <fieldset class="receipt-match">
                <legend>{{ line.source.receiptNumber }} · {{ line.source.productNameSnapshot }}</legend>
                <label class="include"><input type="checkbox" [name]="'include'+i" [(ngModel)]="line.selected"> Match this receipt line</label>
                <small>Ordered {{ line.source.orderedQuantity }} · received {{ line.source.receivedQuantity }} · accepted {{ line.source.acceptedQuantity }} · unbilled {{ line.source.availableQuantity }} {{ line.source.unitCode }}</small>
                <small>PO rate {{ line.source.rate | currency:'INR':'symbol':'1.2-4' }} · PO GST {{ line.source.gstPercent }}%</small>
                @if (line.selected) {
                  <div class="invoice-fields">
                    <label>Invoice quantity<input [name]="'quantity'+i" [(ngModel)]="line.quantity" required pattern="[0-9]+([.][0-9]{1,3})?" inputmode="decimal"></label>
                    <label>Unit rate (₹)<input [name]="'rate'+i" [(ngModel)]="line.rate" required pattern="[0-9]+([.][0-9]{1,4})?" inputmode="decimal"></label>
                    <label>CGST (₹)<input [name]="'cgst'+i" [(ngModel)]="line.cgst" required pattern="[0-9]+([.][0-9]{1,2})?" inputmode="decimal"></label>
                    <label>SGST (₹)<input [name]="'sgst'+i" [(ngModel)]="line.sgst" required pattern="[0-9]+([.][0-9]{1,2})?" inputmode="decimal"></label>
                    <label>IGST (₹)<input [name]="'igst'+i" [(ngModel)]="line.igst" required pattern="[0-9]+([.][0-9]{1,2})?" inputmode="decimal"></label>
                    <label>Input tax credit
                      <select [name]="'itc'+i" [(ngModel)]="line.itcEligible" required>
                        <option [ngValue]="null">Choose eligibility</option>
                        <option [ngValue]="true">Eligible</option>
                        <option [ngValue]="false">Ineligible</option>
                      </select>
                    </label>
                  </div>
                  @if (hasVariance(line)) {
                    <p class="variance">Review the receipt balance or the PO rate difference before posting.</p>
                  }
                }
              </fieldset>
            }
            <label>Reason for any PO variance<textarea name="varianceReason" [(ngModel)]="varianceReason" maxlength="2000"></textarea></label>
            <div class="actions">
              <button class="crystal-primary" type="submit" [disabled]="busy() || matchForm.invalid">Verify and post</button>
              <button class="crystal-secondary" type="button" [disabled]="busy()" (click)="entries.set(null)">Close match panel</button>
            </div>
          </form>
        }
      }
    </section>
  `,
  styles: [`
    .form-section, .receipt-match { display:grid; gap:var(--space-3); min-inline-size:0; }
    .receipt-match { border:1px solid var(--border-default); background:var(--surface-raised); padding:var(--space-3); border-radius:var(--radius-md); }
    .invoice-fields { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(100%,9rem),1fr)); gap:var(--space-3); }
    label { display:grid; gap:var(--space-1); min-inline-size:0; }
    label.include { display:flex; align-items:center; }
    input, select, textarea { min-inline-size:0; }
    .actions { display:flex; gap:var(--space-2); flex-wrap:wrap; }
    .variance, [role="alert"] { color:var(--danger); }
  `],
})
export class SupplierInvoiceComponent {
  private readonly api = inject(ApiClient);
  readonly purchaseOrderId = input.required<string>();
  readonly canPost = input(false);
  readonly invoices = input<InvoiceReference[]>([]);
  readonly updated = output<void>();
  readonly entries = signal<MatchEntry[] | null>(null);
  readonly busy = signal(false);
  readonly message = signal('');
  readonly error = signal('');
  readonly reversing = signal<string | null>(null);
  reversalDate = '';
  reversalReason = '';
  documentNumber = '';
  invoiceDate = '';
  dueDate = '';
  placeOfSupply = '';
  total = '';
  forwardChargeConfirmed = false;
  varianceReason = '';
  private submissionId = '';

  loadMatches(): void {
    this.start();
    this.api.get<ReceiptMatch[]>(this.invoicePath.replace('supplier-invoices', 'supplier-invoice-matches')).subscribe({
      next: rows => {
        this.entries.set(rows.filter(row => row.availableQuantity > 0).map(source => ({
          source, selected: false, quantity: '', rate: String(source.rate),
          cgst: '0', sgst: '0', igst: '0', itcEligible: null,
        })));
        this.submissionId ||= crypto.randomUUID();
        this.busy.set(false);
      },
      error: response => this.failed(response),
    });
  }

  hasVariance(line: MatchEntry): boolean {
    return Number(line.quantity) > line.source.availableQuantity || Number(line.rate) !== line.source.rate;
  }

  submit(form: NgForm, matches: MatchEntry[]): void {
    const selected = matches.filter(line => line.selected);
    if (form.invalid || this.busy()) return;
    if (!selected.length) {
      this.error.set('Select at least one receipt line.');
      return;
    }
    this.start();
    this.api.post<InvoiceReference, unknown>(this.invoicePath, {
      submissionId: this.submissionId, supplierInvoiceNumber: this.documentNumber,
      invoiceDate: this.invoiceDate, dueDate: this.dueDate, placeOfSupplyStateCode: this.placeOfSupply,
      documentTotal: this.total, varianceReason: this.varianceReason,
      forwardChargeConfirmed: this.forwardChargeConfirmed,
      lines: selected.map(line => ({
        goodsReceiptLineId: line.source.goodsReceiptLineId, quantity: line.quantity, rate: line.rate,
        cgst: line.cgst, sgst: line.sgst, igst: line.igst, itcEligible: line.itcEligible,
      })),
    }).subscribe({
      next: invoice => {
        this.submissionId = '';
        this.documentNumber = this.invoiceDate = this.dueDate = this.placeOfSupply = this.total = this.varianceReason = '';
        this.forwardChargeConfirmed = false;
        this.entries.set(null);
        this.finished(invoice);
      },
      error: response => this.failed(response),
    });
  }

  postApproved(invoice: InvoiceReference): void {
    this.start();
    this.api.post<InvoiceReference, object>(`${this.invoicePath}/${invoice.supplierInvoiceId}/post`, {}).subscribe({
      next: value => this.finished(value),
      error: response => this.failed(response),
    });
  }

  private get invoicePath(): string {
    return `/m07/purchase-orders/${this.purchaseOrderId()}/supplier-invoices`;
  }

  selectReversal(invoice: InvoiceReference): void {
    this.reversalDate = '';
    this.reversalReason = '';
    this.reversing.set(invoice.supplierInvoiceId);
  }

  reverse(invoice: InvoiceReference, form: NgForm): void {
    if (form.invalid || this.busy() || !invoice.canReverse) return;
    this.start();
    this.api.post<InvoiceReference, object>(`${this.invoicePath}/${invoice.supplierInvoiceId}/reverse`, {
      version: invoice.version, reversalDate: this.reversalDate, reason: this.reversalReason,
    }).subscribe({
      next: value => { this.reversing.set(null); this.finished(value); },
      error: response => this.failed(response),
    });
  }

  private start(): void {
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
  }

  private finished(invoice: InvoiceReference): void {
    this.busy.set(false);
    const messages: Record<string, string> = {
      'Pending approval': 'Waiting for M02 variance approval.',
      Cancelled: `Reversal posted for ${invoice.number}.`,
    };
    this.message.set(messages[invoice.status] ?? `Posted as ${invoice.number}.`);
    this.updated.emit();
  }

  private failed(response: { error?: { detail?: string; title?: string } }): void {
    this.busy.set(false);
    this.error.set(response.error?.detail || response.error?.title || 'Supplier invoice could not be processed.');
  }
}
