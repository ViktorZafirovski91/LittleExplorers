import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Capabilities, Finding, Translation, TranslationChecks } from '../models';
import { TranslationPanelComponent } from './translation-panel.component';

const all: Capabilities = { write: true, review: true, publish: false, admin: false };
const t = (over: Partial<Translation> = {}): Translation => ({
  locale: 'mk', title: 'Зошто?', shortAnswer: 'Затоа', level5To7: 'a', level8To10: 'b', level11To12: 'c', learningObjective: 'obj',
  method: 'original', engine: null, quiz: [], status: 'machine_draft', revision: 1, authorId: 'u', authorName: 'Ann',
  checkedById: null, checkedAt: null, approvedById: null, approvedAt: null, updatedAt: '2026-12-09T10:00:00Z', ...over,
});

const clean: TranslationChecks = { revision: 1, sourceRevision: 1, findings: [], maxSeverity: null, acknowledgement: null, requiresAcknowledgement: false };
const finding = (over: Partial<Finding> = {}): Finding => ({
  kind: 'number_unit', code: 'number_mismatch', severity: 'error', field: 'level5To7', message: 'The number 5 is missing in English.',
  sourceExcerpt: 'пет километри', targetExcerpt: 'a few kilometres', ...over,
});
const flagged = (over: Partial<TranslationChecks> = {}): TranslationChecks => ({
  ...clean, findings: [finding(), finding({ severity: 'warning', kind: 'glossary', code: 'glossary_missing', message: 'Glossary term missing.' })],
  maxSeverity: 'error', requiresAcknowledgement: true, ...over,
});

describe('TranslationPanelComponent', () => {
  let fixture: ComponentFixture<TranslationPanelComponent>;
  let http: HttpTestingController;
  let el: HTMLElement;
  const url = '/api/v1/cms/questions/q1/translations/mk';

  function setup(translation: Translation | null, caps: Capabilities = all, checks: TranslationChecks | null = clean) {
    TestBed.configureTestingModule({ imports: [TranslationPanelComponent], providers: [provideHttpClient(), provideHttpClientTesting()] });
    fixture = TestBed.createComponent(TranslationPanelComponent);
    http = TestBed.inject(HttpTestingController);
    fixture.componentRef.setInput('questionId', 'q1');
    fixture.componentRef.setInput('locale', 'mk');
    fixture.componentRef.setInput('translation', translation);
    fixture.componentRef.setInput('caps', caps);
    fixture.detectChanges();
    el = fixture.nativeElement;
    if (translation) http.expectOne(`${url}/checks`).flush(checks);
    fixture.detectChanges();
  }
  const button = (label: string) => Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.trim() === label) as HTMLButtonElement | undefined;
  afterEach(() => http.verify());

  it('saves the draft with the form content as a PUT and tells the parent', () => {
    setup(t());
    let changed = 0;
    fixture.componentInstance.changed.subscribe(() => changed++);
    fixture.componentInstance.form.controls.title.setValue('Нов наслов');
    fixture.componentInstance.save();
    const r = http.expectOne(url);
    expect(r.request.method).toBe('PUT');
    expect(r.request.body.title).toBe('Нов наслов');
    expect(r.request.body.engine).toBeNull();
    r.flush(t({ revision: 2 }));
    fixture.detectChanges();
    expect(changed).toBe(1);
    expect(el.textContent).toContain('Saved as revision 2');
  });

  it('loads and saves the optional image alt text and caption (empty clears)', () => {
    setup(t({ imageAlt: 'Ракета', imageCaption: null }));
    expect(fixture.componentInstance.form.controls.imageAlt.value).toBe('Ракета');
    fixture.componentInstance.form.controls.imageAlt.setValue('  ');
    fixture.componentInstance.form.controls.imageCaption.setValue(' Лансирање ');
    fixture.componentInstance.save();
    const r = http.expectOne(url);
    expect(r.request.body.imageAlt).toBe('');
    expect(r.request.body.imageCaption).toBe('Лансирање');
    r.flush(t({ revision: 2 }));
  });

  it('does not call the API when required text is missing or the quiz is invalid', () => {
    setup(t());
    fixture.componentInstance.form.controls.shortAnswer.setValue('');
    fixture.componentInstance.save();
    expect(fixture.componentInstance.problems().length).toBe(1);
    fixture.componentInstance.form.controls.shortAnswer.setValue('ok');
    fixture.componentInstance.addQuiz();
    fixture.componentInstance.save(); // quiz prompt empty
    expect(fixture.componentInstance.problems()[0]).toContain('question text');
    http.expectNone(url);
  });

  it('builds quiz items (true/false defaults, multiple choice with correct option) into the request', () => {
    setup(t());
    const c = fixture.componentInstance;
    c.addQuiz();
    c.quiz.at(0).controls.prompt.setValue('Is it?');
    c.addQuiz();
    const mc = c.quiz.at(1);
    mc.controls.kind.setValue('multiple_choice');
    mc.controls.prompt.setValue('Pick');
    mc.controls.options.at(0).setValue('A');
    mc.controls.options.at(1).setValue('B');
    c.addOption(mc);
    mc.controls.options.at(2).setValue('C');
    c.setCorrect(mc, 2);
    c.save();
    const body = http.expectOne(url).request.body;
    expect(body.quiz).toEqual([
      { kind: 'true_false', prompt: 'Is it?', options: ['Точно', 'Неточно'], correctIndex: 0, layer: 1 },
      { kind: 'multiple_choice', prompt: 'Pick', options: ['A', 'B', 'C'], correctIndex: 2, layer: 1 },
    ]);
  });

  it('check then approve call the workflow endpoints', () => {
    setup(t());
    button('Check')!.click();
    http.expectOne(`${url}/check`).flush(t({ status: 'founder_checked' }));
    fixture.componentRef.setInput('translation', t({ status: 'founder_checked' }));
    fixture.detectChanges();
    expect(button('Check')!.disabled).toBeTrue();
    button('Approve')!.click();
    const r = http.expectOne(`${url}/approve`);
    expect(r.request.method).toBe('POST');
    r.flush(t({ status: 'approved' }));
  });

  it('shows the server error message when check is refused', () => {
    setup(t());
    button('Check')!.click();
    http.expectOne(`${url}/check`).flush({ detail: 'At least one source reference is required before review.' }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();
    expect(el.querySelector('[role=alert]')?.textContent).toContain('At least one source reference');
  });

  it('409 on approve shows the reload message and a reload button', () => {
    setup(t({ status: 'founder_checked' }));
    let reload = 0;
    fixture.componentInstance.reloadRequested.subscribe(() => reload++);
    button('Approve')!.click();
    http.expectOne(`${url}/approve`).flush({ detail: 'The text was changed by someone else. Reload and try again.' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    expect(el.querySelector('[role=alert]')?.textContent).toContain('Reload to see the latest version');
    button('Reload latest version')!.click();
    expect(reload).toBe(1);
  });

  it('409 on save is handled the same way', () => {
    setup(t());
    fixture.componentInstance.save();
    http.expectOne(url).flush({ detail: 'x' }, { status: 409, statusText: 'Conflict' });
    expect(fixture.componentInstance.conflict()).toBeTrue();
  });

  it('hides Save for read-only users and Check/Approve for non-reviewers', () => {
    setup(t(), { write: true, review: false, publish: false, admin: false });
    expect(button('Save draft')).toBeDefined();
    expect(button('Check')).toBeUndefined();
    expect(button('Approve')).toBeUndefined();
    fixture.componentRef.setInput('caps', { write: false, review: false, publish: false, admin: false });
    fixture.detectChanges();
    expect(button('Save draft')).toBeUndefined();
  });

  it('disables Check and Approve while there are unsaved edits', () => {
    setup(t());
    expect(button('Check')!.disabled).toBeFalse();
    fixture.componentInstance.form.controls.title.setValue('x');
    fixture.componentInstance.form.markAsDirty();
    fixture.detectChanges();
    expect(button('Check')!.disabled).toBeTrue();
  });

  it('loads revision history (who/when/action) when opened', () => {
    setup(t());
    fixture.componentInstance.toggleHistory(true);
    http.expectOne(`${url}/revisions`).flush([{ revision: 1, action: 'created', actorId: 'u', actorName: 'Ann', at: '2026-12-09T10:00:00Z', snapshot: {} }]);
    fixture.detectChanges();
    expect(el.querySelector('table')?.textContent).toContain('Ann');
    expect(el.querySelector('table')?.textContent).toContain('created');
  });

  it('keeps unsaved edits when the parent reloads the same revision (source add/remove, or a check on another locale)', () => {
    setup(t({ locale: 'en', method: 'machine' }));
    fixture.componentRef.setInput('locale', 'en');
    fixture.detectChanges();
    http.expectOne('/api/v1/cms/questions/q1/translations/en/checks').flush(clean);
    const c = fixture.componentInstance;
    c.form.controls.title.setValue('Unsaved English');
    c.form.markAsDirty();
    // the editor reloads and hands down a new object with the same revision / updatedAt
    fixture.componentRef.setInput('translation', t({ locale: 'en', method: 'machine' }));
    fixture.detectChanges();
    expect(c.form.controls.title.value).toBe('Unsaved English');
    expect(c.form.dirty).toBeTrue();
  });

  it('resets the form when the server revision really changes', () => {
    setup(t());
    const c = fixture.componentInstance;
    c.form.controls.title.setValue('Unsaved');
    c.form.markAsDirty();
    fixture.componentRef.setInput('translation', t({ revision: 2, title: 'Server v2', updatedAt: '2026-12-09T11:00:00Z' }));
    fixture.detectChanges();
    http.expectOne(`${url}/checks`).flush(clean);
    expect(c.form.controls.title.value).toBe('Server v2');
    expect(c.form.dirty).toBeFalse();
  });

  it('a pristine form follows a reload', () => {
    setup(t());
    fixture.componentRef.setInput('translation', t({ title: 'Changed same rev' }));
    fixture.detectChanges();
    expect(fixture.componentInstance.form.controls.title.value).toBe('Changed same rev');
  });

  describe('automatic checks (F02-R4)', () => {
    it('lists findings by severity with both excerpts and disables Check until acknowledged', () => {
      setup(t(), all, flagged());
      const text = el.textContent!;
      expect(text).toContain('Errors (1)');
      expect(text).toContain('Warnings (1)');
      expect(text.indexOf('Errors (1)')).toBeLessThan(text.indexOf('Warnings (1)'));
      expect(text).toContain('пет километри');
      expect(text).toContain('a few kilometres');
      expect(button('Check')!.disabled).toBeTrue();
      expect(button('Acknowledge findings')).toBeDefined();
    });

    it('rejects a short note locally and sends a valid one, then enables Check', () => {
      setup(t(), all, flagged());
      const c = fixture.componentInstance;
      c.ackNote.setValue('too short');
      c.acknowledge();
      http.expectNone(`${url}/checks/acknowledge`);
      expect(c.ackProblem()).toContain('at least 10');
      c.ackNote.setValue('  Checked against the source book.  ');
      c.acknowledge();
      const r = http.expectOne(`${url}/checks/acknowledge`);
      expect(r.request.method).toBe('POST');
      expect(r.request.body).toEqual({ note: 'Checked against the source book.' });
      r.flush(null);
      http.expectOne(`${url}/checks`).flush(flagged({ requiresAcknowledgement: false, acknowledgement: { by: 'Ann', at: '2026-12-10T10:00:00Z', note: 'Checked against the source book.' } }));
      fixture.detectChanges();
      expect(button('Check')!.disabled).toBeFalse();
      expect(el.textContent).toContain('Acknowledged by Ann');
    });

    it('shows no acknowledge form to non-reviewers', () => {
      setup(t(), { write: true, review: false, publish: false, admin: false }, flagged());
      expect(button('Acknowledge findings')).toBeUndefined();
      expect(el.textContent).toContain('A Reviewer or Admin must acknowledge');
    });

    it('409 checks_unacknowledged shows a clear message and refreshes the findings', () => {
      setup(t(), all, clean); // checks looked clean (e.g. a glossary change landed meanwhile)
      button('Check')!.click();
      http.expectOne(`${url}/check`).flush({ detail: 'x', code: 'checks_unacknowledged' }, { status: 409, statusText: 'Conflict' });
      http.expectOne(`${url}/checks`).flush(flagged());
      fixture.detectChanges();
      expect(el.querySelector('[role=alert]')?.textContent).toContain('must be acknowledged');
      expect(fixture.componentInstance.conflict()).toBeFalse();
      expect(button('Reload latest version')).toBeUndefined();
      expect(button('Acknowledge findings')).toBeDefined();
    });
  });

  describe('age layers (ADR-0011)', () => {
    const qi = (layer?: number) => ({ kind: 'true_false', prompt: 'Q', options: ['T', 'F'], correctIndex: 0, ...(layer === undefined ? {} : { layer }) }) as never;

    it('labels the three layers and shows a character counter for each', () => {
      setup(t({ level5To7: 'abc', level8To10: '', level11To12: 'hello' }));
      const text = el.textContent!;
      expect(text).toContain('Layer 1, ages 5-7: the simple story');
      expect(text).toContain('Layer 2, ages 8-10: adds to layer 1, do not repeat it');
      expect(text).toContain('Layer 3, ages 11-12: adds to layers 1 and 2');
      expect(text).toContain('3 / 2000');
      expect(text).toContain('0 / 2000');
      expect(text).toContain('5 / 2000');
    });

    it('round-trips the quiz layer, defaults new items to 1 and treats a missing layer as 1', () => {
      setup(t({ quiz: [qi(3), qi()] }));
      const c = fixture.componentInstance;
      expect(c.quiz.at(0).controls.layer.value).toBe(3);
      expect(c.quiz.at(1).controls.layer.value).toBe(1);
      c.addQuiz();
      expect(c.quiz.at(2).controls.layer.value).toBe(1);
      fixture.detectChanges();
      const selects = el.querySelectorAll<HTMLSelectElement>('select[aria-label^="Layer of quiz item"]');
      expect(selects.length).toBe(3);
      selects[2].value = selects[2].options[1].value;
      selects[2].dispatchEvent(new Event('change'));
      expect(c.quiz.at(2).controls.layer.value).toBe(2);
      c.quiz.at(2).controls.prompt.setValue('New');
      c.save();
      expect(http.expectOne(url).request.body.quiz.map((q: { layer: number }) => q.layer)).toEqual([3, 1, 2]);
    });

    it('previews exactly what each band sees', () => {
      setup(t({ shortAnswer: 'Short', level5To7: 'L1', level8To10: 'L2', level11To12: 'L3', quiz: [qi(1), qi(2), qi(3)] }));
      const preview = () => el.querySelector('[data-testid=preview]')!.textContent!;
      const pick = (label: string) => { button(label)!.click(); fixture.detectChanges(); };
      expect(preview()).toContain('Short');
      expect(preview()).toContain('The simple story');
      expect(preview()).not.toContain('A bit deeper');
      expect(preview()).toContain('1 quiz item ');
      pick('Ages 8-10');
      expect(preview()).toContain('A bit deeper');
      expect(preview()).not.toContain('The big picture');
      expect(preview()).toContain('2 quiz items');
      pick('Ages 11-12');
      expect(preview()).toContain('The big picture');
      expect(preview()).toContain('L3');
      expect(preview()).toContain('3 quiz items');
    });
  });
});
