import { detail } from '../../testing';
import { captureOutcome, toActivity } from './activity';

describe('activity', () => {
  it('lists only what has a recorded time, oldest first', () => {
    const titles = toActivity(detail()).map((e) => e.title);

    expect(titles).toEqual([
      'Payment created',
      'Capture requested',
      'Provider reported capture success',
      'Release of unused authorization requested',
    ]);
  });

  it('counts a success as money only when the captured amount reflects it', () => {
    const attempt = detail().captureAttempts[0];

    expect(captureOutcome(detail(), attempt).label).toBe('Counted as captured');
    expect(captureOutcome(detail({ captureNeedsReconciliation: true }), attempt).label).toBe(
      'Under review',
    );
    expect(captureOutcome(detail({ amountCaptured: 0 }), attempt).label).toBe(
      'Provider report only',
    );
  });

  it('never presents an unanswered capture as confirmed', () => {
    const events = toActivity(
      detail({
        status: 'Authorized',
        releaseAttempts: [],
        captureAttempts: [
          {
            amount: 120000,
            status: 'Pending',
            startedAt: '2026-12-28T10:01:00Z',
            resolvedAt: null,
          },
        ],
      }),
    );

    expect(events).toHaveLength(2);
    expect(events[1]).toMatchObject({ tone: 'warning', detail: '₹1,200.00 · no result yet' });
  });
});
