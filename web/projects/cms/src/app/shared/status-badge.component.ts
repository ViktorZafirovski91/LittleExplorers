import { Component, input } from '@angular/core';
import { Locale, TranslationStatus } from '../models';

export const STATUS_LABEL: Record<TranslationStatus, string> = {
  machine_draft: 'Machine draft',
  founder_checked: 'Checked',
  approved: 'Approved',
};

@Component({
  selector: 'app-status-badge',
  standalone: true,
  template: `<span class="badge" [class]="'badge ' + status()">@if (locale()) {<abbr [title]="locale()">{{ locale() }}</abbr>: }{{ label() }}</span>`,
})
export class StatusBadgeComponent {
  readonly status = input.required<TranslationStatus>();
  readonly locale = input<Locale | ''>('');
  label(): string { return STATUS_LABEL[this.status()]; }
}
