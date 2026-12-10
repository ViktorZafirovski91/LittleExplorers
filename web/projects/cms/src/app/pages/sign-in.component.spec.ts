import { safeReturnUrl } from './sign-in.component';

describe('safeReturnUrl', () => {
  it('accepts a same-app absolute path, with query', () => {
    expect(safeReturnUrl('/questions/abc')).toBe('/questions/abc');
    expect(safeReturnUrl('/review?x=1')).toBe('/review?x=1');
  });
  it('falls back for anything else', () => {
    for (const bad of [null, '', '//evil.test', '//evil.test/x', 'https://evil.test', 'questions', '/sign-in', '/sign-in?returnUrl=/x', '/\\evil.test', 'javascript:alert(1)']) {
      expect(safeReturnUrl(bad)).withContext(String(bad)).toBe('/questions');
    }
  });
});
