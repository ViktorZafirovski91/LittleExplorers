import { QuizItem } from '../models';

/** Mirrors the server's quiz rules so authors get feedback before saving (the API still validates). */
export function validateQuiz(items: QuizItem[]): string[] {
  const errors: string[] = [];
  items.forEach((q, i) => {
    const n = `Quiz item ${i + 1}`;
    const prompt = q.prompt.trim();
    if (!prompt) errors.push(`${n}: a question text is required.`);
    else if (prompt.length > 300) errors.push(`${n}: the question text is longer than 300 characters.`);
    const count = q.options.length;
    if (q.kind === 'true_false' ? count !== 2 : count < 2 || count > 4) {
      errors.push(`${n}: ${q.kind === 'true_false' ? 'true/false needs exactly 2 options' : 'multiple choice needs 2 to 4 options'}.`);
    }
    if (q.options.some((o) => !o.trim())) errors.push(`${n}: options must not be empty.`);
    if (!Number.isInteger(q.correctIndex) || q.correctIndex < 0 || q.correctIndex >= count) {
      errors.push(`${n}: choose the correct option.`);
    }
  });
  return errors;
}
