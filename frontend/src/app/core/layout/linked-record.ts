import { ActivatedRoute } from '@angular/router';

export function linkedRecordId(route: ActivatedRoute | null, queryKey = 'record'): string | null {
  const value = route?.snapshot?.queryParamMap?.get(queryKey) ?? '';
  return /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(value) ? value : null;
}
