import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { DisputeActivityPage } from './dispute-activity.page';

describe('Dispute activity', () => {
  const disputeId = '0983f92b-1b3e-4ad1-becd-1417c990ac07';
  const url = `/api/v1/m19/disputes/${disputeId}/history`;

  function render() {
    const paramMap = new BehaviorSubject(convertToParamMap({ disputeId }));
    TestBed.configureTestingModule({
      imports: [DisputeActivityPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { paramMap } },
      ],
    });
    const fixture = TestBed.createComponent(DisputeActivityPage);
    fixture.detectChanges();
    return { fixture, http: TestBed.inject(HttpTestingController), element: fixture.nativeElement as HTMLElement, paramMap };
  }

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('requests the exact event history and displays the returned activity', () => {
    const { fixture, http, element } = render();
    expect(element.querySelector('[role="status"]')?.textContent).toContain('Loading dispute activity');
    const request = http.expectOne(url);
    expect(request.request.method).toBe('GET');
    request.flush([{
      eventId: 'event-1',
      eventType: 'DisputeOpened',
      occurredAt: '2026-12-01T10:20:00Z',
    }]);
    fixture.detectChanges();

    expect(element.querySelector('h1')?.textContent).toBe('Dispute activity');
    expect(element.querySelector('ol li')?.textContent).toContain('Dispute opened');
    expect(element.querySelector('time')?.getAttribute('datetime')).toBe('2026-12-01T10:20:00Z');
    http.expectNone('/api/v1/m19/disputes');
  });

  it('clears the previous history when navigation changes and the next dispute is out of scope', () => {
    const { fixture, http, element, paramMap } = render();
    http.expectOne(url).flush([{ eventId: 'event-1', eventType: 'EvidenceLinked', occurredAt: '2026-12-01T10:20:00Z' }]);
    fixture.detectChanges();
    expect(element.textContent).toContain('Evidence linked');

    const nextId = 'adfeb64f-235b-4c8a-93a6-51bb18764c15';
    paramMap.next(convertToParamMap({ disputeId: nextId }));
    fixture.detectChanges();
    expect(element.textContent).not.toContain('Evidence linked');
    http.expectOne(`/api/v1/m19/disputes/${nextId}/history`).flush(null, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();

    expect(element.querySelector('[role="alert"]')?.textContent).toBe('This dispute is unavailable.');
    expect(element.querySelector('ol')).toBeNull();
    expect(element.textContent).not.toContain(disputeId);
  });

  it('offers a retry after a request failure and shows an empty history after recovery', () => {
    const { fixture, http, element } = render();
    http.expectOne(url).flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(element.querySelector('[role="alert"]')?.textContent).toBe('Dispute activity could not be loaded.');
    element.querySelector<HTMLButtonElement>('button')!.click();
    http.expectOne(url).flush([]);
    fixture.detectChanges();
    expect(element.querySelector('[role="alert"]')).toBeNull();
    expect(element.querySelector('[role="status"]')?.textContent).toBe('No activity has been recorded for this dispute.');
  });
});
