import { HttpErrorResponse } from '@angular/common/http';

/** Turns an API failure (ProblemDetails / ValidationProblem) into one readable sentence for the UI. */
export function errorMessage(err: unknown): string {
  if (err instanceof HttpErrorResponse) {
    const body: unknown = err.error;
    if (body && typeof body === 'object') {
      const b = body as { detail?: unknown; title?: unknown; errors?: Record<string, string[]> };
      if (b.errors && typeof b.errors === 'object') {
        const all = Object.values(b.errors).flat();
        if (all.length) return all.join(' ');
      }
      if (typeof b.detail === 'string' && b.detail) return b.detail;
    }
    switch (err.status) {
      case 0: return 'Cannot reach the server. Check your connection and try again.';
      case 401: return 'Your session has expired. Please sign in again.';
      case 403: return 'You do not have permission to do this.';
      case 404: return 'Not found. It may have been removed.';
      case 429: return 'Too many attempts. Wait a moment and try again.';
      default: return `The request failed (${err.status}). Try again.`;
    }
  }
  return 'Something went wrong. Try again.';
}

export const isConflict = (err: unknown): boolean => err instanceof HttpErrorResponse && err.status === 409;

export const CONFLICT_MESSAGE = 'Someone else changed this, or it is no longer in a state that allows this. Reload to see the latest version.';

/** 409 from check/approve: findings exist that nobody has acknowledged for this revision (ADR-0006). */
export const isChecksUnacknowledged = (err: unknown): boolean =>
  isConflict(err) && (err as HttpErrorResponse).error?.code === 'checks_unacknowledged';

export const CHECKS_UNACKNOWLEDGED_MESSAGE = 'This translation has automatic check findings that must be acknowledged first. Review them above and acknowledge with a note.';

/** Error text for a save/transition failure; a 409 gets the reload hint plus the server's reason. */
export const conflictAwareMessage = (err: unknown): string =>
  isConflict(err) ? `${CONFLICT_MESSAGE} (${errorMessage(err)})` : errorMessage(err);
