import { HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { finalize, shareReplay, tap } from 'rxjs';
import { moduleDisplayName } from '../layout/navigation-catalogue';
import { OperationFeedbackService } from './operation-feedback.service';
import { HttpErrorService } from './http-error.service';

const exclusion = /^(?:auth(?:\/|$)|public\/|m02\/(?:auth\/|logout$|mfa\/setup$)|m05\/public\/|m17\/public\/|m19\/reminders\/refresh$|m02\/notifications\/[^/]+\/read$)|\/(?:preview|number-preview|preview-import|import-preview|calculate|health)(?:\/|$)|^openings\/excel$/;

const descriptions: [RegExp, string][] = [
  [/^platform\/tenants\/[^/]+\/subscription$/, 'Plan and module access'],
  [/^platform\/tenants$/, 'Tenant'],
  [/^platform\/plans(?:\/|$)/, 'Plan'],
  [/^m07\/.*\/supplier-invoices(?:\/|$)/, 'Supplier invoice'],
  [/^m07\/supplier-payments(?:\/|$)/, 'Supplier payment'],
  [/^m07\/settings\/supplier-withholding$/, 'Supplier withholding rule'],
  [/^m07\/.*goods-receipts(?:\/|$)/, 'Goods receipt'],
  [/^m07\/purchase-orders(?:\/|$)/, 'Purchase order'],
  [/^m10\/settings$/, 'Invoice settings'],
  [/^m10\/invoices(?:\/|$)/, 'Sales invoice'],
  [/^m11\/receipts(?:\/|$)/, 'Receipt'],
  [/^m11\/notes(?:\/|$)/, 'Debit or credit note'],
  [/^m12\/vouchers(?:\/|$)/, 'Voucher'],
  [/^m08\/pours(?:\/|$)/, 'Delivery schedule'],
  [/^m08\/trips(?:\/|$)/, 'Delivery trip'],
  [/^m06\/orders(?:\/|$)/, 'Sales order'],
  [/^m05\/quotations(?:\/|$)/, 'Quotation'],
  [/^m04\/enquiries(?:\/|$)/, 'Enquiry'],
  [/^m02\/roles(?:\/|$)/, 'Role'],
  [/^m02\/users(?:\/|$)/, 'User access'],
];

function feedbackOutcome(path: string, method: string, event: HttpResponse<unknown>) {
  const body = event.body && typeof event.body === 'object' ? event.body as Record<string, unknown> : {};
  const status = typeof body['status'] === 'string' ? body['status'].toLowerCase() : '';
  if (body['unchanged'] === true) return { message: 'No changes to save. The current settings are already in effect.', kind: 'info' as const };
  if (body['duplicate'] === true) return { message: 'This change was already recorded.', kind: 'info' as const };
  if (status === 'pending approval' || status === 'approval required')
    return { message: 'Saved and awaiting approval.', kind: 'info' as const };
  if (event.status === 202)
    return { message: 'Request accepted. Processing is pending.', kind: 'info' as const };
  if (status === 'failed' || status === 'rejected' || body['success'] === false)
    return { message: 'The request returned a failure status. Review the details before retrying.', kind: 'info' as const };
  if (status.startsWith('pending'))
    return { message: 'Request recorded. Review the pending status for the next step.', kind: 'info' as const };

  const entity = descriptions.find(([pattern]) => pattern.test(path))?.[1];
  const action = path.split('/').at(-1);
  const licence = /^platform\/tenants\/[^/]+\/subscription\//.test(path);
  const licenceResult: Record<string, string> = {
    activate: 'Subscription activated.', reactivate: 'Subscription reactivated.',
    renew: 'Subscription renewed.', suspend: 'Subscription suspended.', cancel: 'Subscription cancelled.',
  };
  if (licence && action && Object.hasOwn(licenceResult, action)) return { message: licenceResult[action] };
  if (action === 'whatsapp-share') return { message: 'WhatsApp link is ready to share.' };
  if (action === 'resend' && path.includes('invitation')) return { message: 'Invitation queued for delivery.' };
  if (action === 'copy' && path.includes('invitation')) return { message: 'Activation link is ready.' };
  if (action === 'apply-advance' && entity === 'Supplier payment') return { message: 'Supplier advance applied.' };
  if (method === 'DELETE') return { message: entity ? `${entity} removed.` : 'Record removed.' };
  if (status === 'posted' && entity) return { message: `${entity} posted.` };
  if (status === 'reversed' && entity === 'Supplier payment') return { message: 'Supplier payment reversed.' };
  if (status === 'cancelled' && entity) return { message: `${entity} cancelled.` };
  if (action === 'issue' && entity) return { message: `${entity} issued.` };
  const area = path.split('/')[0];
  return { message: entity ? `${entity} saved.` : `Changes saved${/^m\d{2}$/.test(area) ? ' in ' + moduleDisplayName(area) : ''}.` };
}

export const operationFeedbackInterceptor: HttpInterceptorFn = (request, next) => {
  const path = request.url.split(/[?#]/, 1)[0].match(/(?:^|\/)api\/v1\/(.+?)\/?$/)?.[1];
  if (!path || !['POST', 'PUT', 'PATCH', 'DELETE'].includes(request.method) || exclusion.test(path))
    return next(request);

  const feedback = inject(OperationFeedbackService);
  const errors = inject(HttpErrorService);
  // An identical JSON request shares only the current transport response. Files,
  // completed operations and requests under a different session stay independent.
  const serialized = request.serializeBody();
  const key = typeof serialized === 'string' || serialized === null
    ? JSON.stringify([request.method, request.urlWithParams, request.headers.get('Authorization'), serialized])
    : null;
  const existing = key === null ? undefined : feedback.requests.get(key);
  if (existing) return existing;

  if (!feedback.progress()) errors.clear();
  const id = feedback.start('Saving changes…');
  const finish = () => {
    feedback.finish(id);
    if (key !== null && feedback.requests.get(key) === result) feedback.requests.delete(key);
  };
  const result = next(request).pipe(
    tap(event => {
      if (event instanceof HttpResponse) {
        finish();
        const outcome = feedbackOutcome(path, request.method, event);
        feedback.report(outcome.message, outcome.kind);
      }
    }),
    finalize(finish),
    shareReplay({ bufferSize: 1, refCount: true }),
  );
  if (key !== null) feedback.requests.set(key, result);
  return result;
};
