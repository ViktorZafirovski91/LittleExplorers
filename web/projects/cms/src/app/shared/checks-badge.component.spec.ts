import { TestBed } from '@angular/core/testing';
import { ChecksBadgeComponent, checksBadge, checksRank } from './checks-badge.component';

describe('checks badge', () => {
  it('words the count with text and an icon', () => {
    expect(checksBadge({ errors: 2, warnings: 0, acknowledged: false })).toEqual({ text: '2 errors', icon: '✖', cls: 'check-error' });
    expect(checksBadge({ errors: 1, warnings: 1, acknowledged: false })?.text).toBe('1 error, 1 warning');
    expect(checksBadge({ errors: 0, warnings: 1, acknowledged: false })).toEqual({ text: '1 warning', icon: '⚠', cls: 'check-warning' });
    expect(checksBadge({ errors: 3, warnings: 1, acknowledged: true })?.text).toBe('acknowledged');
  });

  it('shows nothing when there are no findings or no data', () => {
    expect(checksBadge({ errors: 0, warnings: 0, acknowledged: false })).toBeNull();
    expect(checksBadge(undefined)).toBeNull();
  });

  it('ranks flagged first: errors, warnings, acknowledged, clean', () => {
    const ranks = [
      checksRank({ errors: 1, warnings: 0, acknowledged: false }), checksRank({ errors: 0, warnings: 2, acknowledged: false }),
      checksRank({ errors: 1, warnings: 0, acknowledged: true }), checksRank(undefined),
    ];
    expect(ranks).toEqual([0, 1, 2, 3]);
  });

  it('renders the text so the state is not conveyed by colour alone', () => {
    const f = TestBed.createComponent(ChecksBadgeComponent);
    f.componentRef.setInput('checks', { errors: 2, warnings: 0, acknowledged: false });
    f.detectChanges();
    const el = f.nativeElement as HTMLElement;
    expect(el.textContent).toContain('2 errors');
    expect(el.querySelector('[aria-hidden=true]')?.textContent).toBe('✖');
  });
});
