import { Injectable, InjectionToken, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, finalize, from, map, shareReplay, switchMap, tap, throwError, catchError, of } from 'rxjs';
import { Capabilities, TokenResponse } from '../models';
import { ApiClient } from './api-client';

export const STORAGE_KEY = 'cms.session';
export const TAB_KEY = 'cms.tab';

/**
 * Tab ownership (ADR-0010 S2). sessionStorage is COPIED when a tab is duplicated, so the copy would hold the same
 * single-use refresh token and the second refresh would look like token theft (family revoked, both tabs signed out).
 * Each tab holds a lifetime Web Lock named after its tab id; a starting tab whose stored id is already locked by a
 * live tab is a duplicate and starts signed out. Resolves true when this tab owns the stored session.
 */
export type ClaimTab = (name: string) => boolean | Promise<boolean>;
export const CLAIM_TAB = new InjectionToken<ClaimTab>('CLAIM_TAB', {
  providedIn: 'root',
  factory: () => (name: string) => {
    const locks = (navigator as Navigator & { locks?: LockManager }).locks;
    if (!locks) return Promise.resolve(true); // old browser: no coordination possible
    return new Promise<boolean>((resolve) => {
      void locks.request(`cms-tab-${name}`, { ifAvailable: true }, (lock) => {
        resolve(lock !== null);
        return lock ? new Promise<void>(() => undefined) : undefined; // held until the tab closes
      }).catch(() => resolve(true));
    });
  },
});
const newTabId = () => (crypto.randomUUID ? crypto.randomUUID() : `${Date.now()}-${Math.random()}`);
export function capabilitiesOf(roles: readonly string[]): Capabilities {
  const has = (...names: string[]) => names.some((n) => roles.includes(n));
  return {
    write: has('Author', 'Reviewer', 'Admin'),
    review: has('Reviewer', 'Admin'),
    publish: has('Publisher', 'Admin'),
    admin: has('Admin'),
  };
}

export const NO_ACCESS: Capabilities = { write: false, review: false, publish: false, admin: false };

interface Stored {
  email: string;
  accessToken: string;
  refreshToken: string;
  caps: Capabilities;
}

const CAP_KEYS = ['write', 'review', 'publish', 'admin'] as const;
const isNonEmptyString = (v: unknown): v is string => typeof v === 'string' && v.length > 0;

/** Guards against a tampered or stale sessionStorage entry. */
export function isStored(v: unknown): v is Stored {
  if (!v || typeof v !== 'object') return false;
  const o = v as Record<string, unknown>;
  const caps = o['caps'];
  return typeof o['email'] === 'string' && isNonEmptyString(o['accessToken']) && isNonEmptyString(o['refreshToken'])
    && !!caps && typeof caps === 'object' && CAP_KEYS.every((k) => typeof (caps as Record<string, unknown>)[k] === 'boolean');
}

/**
 * Sign-in state: tokens live in memory and sessionStorage (cleared when the tab closes).
 * Trade-off: sessionStorage is readable by any script on the page (XSS); there is no httpOnly cookie option with this API. */
@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly api = inject(ApiClient);
  private readonly router = inject(Router);
  private readonly state = signal<Stored | null>(this.restore());
  private readonly claimTab = inject(CLAIM_TAB);
  private refreshing$: Observable<string> | null = null;
  /** Resolves once we know whether this tab owns the restored session; refreshes wait for it. */
  private ownership: Promise<void> | null = this.checkOwnership();

  readonly signedIn = computed(() => this.state() !== null);
  readonly email = computed(() => this.state()?.email ?? '');
  readonly caps = computed<Capabilities>(() => this.state()?.caps ?? NO_ACCESS);

  accessToken(): string | null { return this.state()?.accessToken ?? null; }
  hasRefreshToken(): boolean { return !!this.state()?.refreshToken; }

  login(email: string, password: string): Observable<void> {
    return this.api.login(email, password).pipe(
      // Held in memory only while capabilities are discovered: nothing is persisted unless the check completes.
      tap((t) => this.state.set({ email, accessToken: t.accessToken, refreshToken: t.refreshToken, caps: NO_ACCESS })),
      switchMap(() => this.discoverCapabilities().pipe(
        catchError((e: unknown) => {
          this.state.set(null);
          sessionStorage.removeItem(STORAGE_KEY);
          return throwError(() => e);
        }),
      )),
      tap((caps) => this.patch({ caps })),
      map(() => undefined),
    );
  }

  /**
   * Shared by concurrent 401s: only one refresh request is in flight. [usedAccessToken] is the token the failed
   * request carried; if the session already holds a newer one (another request refreshed meanwhile) no second
   * refresh is made, because refresh tokens are single use. The rotated pair is stored before this emits, i.e.
   * before any request is retried.
   */
  refresh(usedAccessToken?: string | null): Observable<string> {
    const cur = this.state();
    if (!cur?.refreshToken) return throwError(() => new Error('No refresh token'));
    if (!this.refreshing$ && usedAccessToken && cur.accessToken !== usedAccessToken) return of(cur.accessToken);
    this.refreshing$ ??= (this.ownership ? from(this.ownership) : of(undefined)).pipe(
      // A duplicated tab was signed out by the ownership check: never send the inherited token.
      switchMap(() => {
        const live = this.state();
        return live ? this.api.refresh(live.refreshToken) : throwError(() => new Error('No refresh token'));
      }),
      tap((t: TokenResponse) => this.patch({ accessToken: t.accessToken, refreshToken: t.refreshToken })),
      map((t) => t.accessToken),
      finalize(() => (this.refreshing$ = null)),
      shareReplay(1),
    );
    return this.refreshing$;
  }

  /** Best-effort server-side revoke, then forget everything locally. */
  signOut(): void {
    const had = this.signedIn();
    const revoke = had ? this.api.logout().pipe(catchError(() => of(undefined))) : of(undefined);
    revoke.subscribe(() => this.expire(false));
  }

  /** Session is no longer valid (refresh failed or no token): clear and go to sign-in. */
  expire(remember = true): void {
    this.state.set(null);
    sessionStorage.removeItem(STORAGE_KEY);
    const returnUrl = remember ? this.router.url : '';
    void this.router.navigate(['/sign-in'], returnUrl && !returnUrl.startsWith('/sign-in') ? { queryParams: { returnUrl } } : {});
  }

  /** Mirrors the API policies: write = Author/Reviewer/Admin, review = Reviewer/Admin, publish = Publisher/Admin, admin = Admin. */
  private discoverCapabilities(): Observable<Capabilities> {
    return this.api.me().pipe(map(({ roles }) => capabilitiesOf(roles)));
  }

  /** Synchronous when the claim is (tests); otherwise a promise that refreshes wait for. */
  private checkOwnership(): Promise<void> | null {
    const id = sessionStorage.getItem(TAB_KEY);
    const inherited = this.state() !== null;
    const claimed = id ? this.claimTab(id) : false;
    if (typeof claimed === 'boolean') {
      this.afterClaim(id, inherited, claimed);
      return null;
    }
    return claimed.then(async (ok) => { await this.afterClaim(id, inherited, ok); }).finally(() => (this.ownership = null));
  }

  private afterClaim(id: string | null, inherited: boolean, owned: boolean): void | Promise<void> {
    if (owned) return;
    // No id (fresh tab, or a session from before this change) or the id belongs to another live tab.
    const duplicate = !!id && inherited;
    const fresh = newTabId();
    sessionStorage.setItem(TAB_KEY, fresh);
    const claim = this.claimTab(fresh);
    const finish = () => { if (duplicate) this.expire(false); }; // drop the inherited tokens and show sign-in
    if (typeof claim === 'boolean') { finish(); return; }
    return claim.then(finish);
  }

  private set(s: Stored): void {
    this.state.set(s);
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(s));
  }
  private patch(p: Partial<Stored>): void {
    const cur = this.state();
    if (cur) this.set({ ...cur, ...p });
  }
  private restore(): Stored | null {
    try {
      const raw = sessionStorage.getItem(STORAGE_KEY);
      if (!raw) return null;
      const v: unknown = JSON.parse(raw);
      if (isStored(v)) return v;
    } catch {
      // fall through: unreadable stored session
    }
    sessionStorage.removeItem(STORAGE_KEY);
    return null;
  }
}
