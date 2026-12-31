import { HttpErrorResponse } from '@angular/common/http';
import { CONFLICT_MESSAGE, conflictAwareMessage } from './errors';

describe('conflictAwareMessage', () => {
  it('adds the reload hint to a 409 and keeps the server reason', () => {
    const e = new HttpErrorResponse({ status: 409, error: { detail: 'Stale revision.' } });
    expect(conflictAwareMessage(e)).toBe(`${CONFLICT_MESSAGE} (Stale revision.)`);
  });

  it('leaves other failures as the plain message', () => {
    const e = new HttpErrorResponse({ status: 404 });
    expect(conflictAwareMessage(e)).toBe('Not found. It may have been removed.');
  });
});
