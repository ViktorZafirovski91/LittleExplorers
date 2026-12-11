import { Component, computed, input } from '@angular/core';
import { CheckSummary } from '../models';

export interface ChecksBadge { text: string; icon: string; cls: 'check-error' | 'check-warning' | 'check-ack' }

const plural = (n: number, word: string): string => `${n} ${word}${n === 1 ? '' : 's'}`;

/** Badge content for a translation's check summary; null when there is nothing to flag. Text and icon, never colour alone. */
export function checksBadge(c: CheckSummary | undefined | null): ChecksBadge | null {
  if (!c || (c.errors === 0 && c.warnings === 0)) return null;
  if (c.acknowledged) return { text: 'acknowledged', icon: '✔', cls: 'check-ack' };
  const parts = [c.errors > 0 ? plural(c.errors, 'error') : '', c.warnings > 0 ? plural(c.warnings, 'warning') : ''].filter(Boolean);
  return c.errors > 0 ? { text: parts.join(', '), icon: '✖', cls: 'check-error' } : { text: parts.join(', '), icon: '⚠', cls: 'check-warning' };
}

/** Sort rank: unacknowledged errors, unacknowledged warnings, acknowledged, clean. */
export function checksRank(c: CheckSummary | undefined | null): number {
  const b = checksBadge(c);
  return !b ? 3 : b.cls === 'check-error' ? 0 : b.cls === 'check-warning' ? 1 : 2;
}

@Component({
  selector: 'app-checks-badge',
  standalone: true,
  template: `@if (badge(); as b) {<span class="badge" [class]="'badge ' + b.cls"><span aria-hidden="true">{{ b.icon }}</span> {{ b.text }}</span>}`,
})
export class ChecksBadgeComponent {
  readonly checks = input<CheckSummary | undefined | null>(null);
  readonly badge = computed(() => checksBadge(this.checks()));
}
