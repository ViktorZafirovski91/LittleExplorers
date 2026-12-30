import { QuizItem } from '../models';
import { validateQuiz } from './quiz';

const ok: QuizItem = { kind: 'multiple_choice', prompt: 'Why?', options: ['a', 'b', 'c'], correctIndex: 1, layer: 1 };

describe('validateQuiz', () => {
  it('accepts valid items and an empty quiz', () => {
    expect(validateQuiz([])).toEqual([]);
    expect(validateQuiz([ok, { kind: 'true_false', prompt: 'x', options: ['T', 'F'], correctIndex: 0, layer: 1 }])).toEqual([]);
  });
  it('requires a prompt', () => expect(validateQuiz([{ ...ok, prompt: '  ' }]).length).toBe(1));
  it('true_false needs exactly two options', () =>
    expect(validateQuiz([{ ...ok, kind: 'true_false' }])[0]).toContain('exactly 2'));
  it('multiple choice needs 2 to 4 options', () => {
    expect(validateQuiz([{ ...ok, options: ['a'], correctIndex: 0 }])[0]).toContain('2 to 4');
    expect(validateQuiz([{ ...ok, options: ['a', 'b', 'c', 'd', 'e'] }])[0]).toContain('2 to 4');
  });
  it('rejects empty options and an out-of-range correct answer', () => {
    expect(validateQuiz([{ ...ok, options: ['a', ' '] }]).some((e) => e.includes('empty'))).toBeTrue();
    expect(validateQuiz([{ ...ok, correctIndex: 3 }])[0]).toContain('correct option');
    expect(validateQuiz([{ ...ok, correctIndex: -1 }])[0]).toContain('correct option');
  });
});
