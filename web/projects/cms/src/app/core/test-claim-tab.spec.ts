import { TestBed } from '@angular/core/testing';
import { CLAIM_TAB, ClaimTab } from './session.service';

/**
 * Global test default: no real Web Locks. The real ClaimTab holds a lifetime lock per tab id in the one shared browser
 * page, so a spec that left a tab id in sessionStorage made a later spec's SessionService look like a duplicated tab:
 * its async claim then failed and expire() navigated to 'sign-in' in the middle of an unrelated, slower test
 * (MediaLibraryComponent "uploads a valid file as Base64 JSON": NG04002, only under CPU load; QA F01 D13).
 * Specs that test the claim logic provide their own CLAIM_TAB, which wins over this default.
 */
beforeEach(() => TestBed.configureTestingModule({ providers: [{ provide: CLAIM_TAB, useValue: (() => true) as ClaimTab }] }));
