import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiClient } from '../core/api-client';
import { AsyncState } from '../core/async-state';
import { CONFLICT_MESSAGE, errorMessage, isConflict } from '../core/errors';
import { ReportCountService } from '../core/report-count.service';
import { SessionService } from '../core/session.service';
import {
  Capabilities, LOCALES, Locale, REASON_LABEL, REPORT_REASONS, REPORT_STATUS_LABEL, ReportAction, ReportDetail, ReportFilter,
  ReportReason, ReportSummary,
} from '../models';
import { STATUS_LABEL } from '../shared/status-badge.component';

/** Publisher alone is read-only; `inappropriate` reports need a reviewer or admin (mirrors the server rule, which still decides). */
export function canActOnReport(caps: Capabilities, reason: ReportReason): boolean {
  return caps.write && (reason !== 'inappropriate' || caps.review);
}

/** A correction exists once the translation has moved past the revision the reader saw. */
export function hasNewerRevision(r: ReportDetail): boolean {
  return !!r.translation && r.translation.currentRevision > r.revisionAtReport;
}

const ACTION_LABEL: Record<ReportAction, string> = { triage: 'Triage', resolve: 'Resolve', reject: 'Reject' };

@Component({
  selector: 'app-report-inbox',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, DatePipe],
  template: `
    <h1>Reports</h1>
    <p class="muted">Errors reported by readers. Report text is untrusted and shown as plain text.@if (!caps().write) { You can view reports but not act on them. }</p>
    <div class="row filters">
      <label>Status
        <select (change)="setStatus($any($event.target).value)">
          <option value="">Open and triaged</option>
          <option value="resolved">Resolved</option>
          <option value="rejected">Rejected</option>
        </select></label>
      <label>Language
        <select (change)="setLocale($any($event.target).value)">
          <option value="">All</option>
          @for (l of locales; track l) { <option [value]="l">{{ l }}</option> }
        </select></label>
      <label>Reason
        <select (change)="setReason($any($event.target).value)">
          <option value="">All</option>
          @for (r of reasons; track r) { <option [value]="r">{{ reasonLabel[r] }}</option> }
        </select></label>
    </div>
    @if (list.loading()) { <p aria-live="polite">Loading…</p> }
    @if (list.error()) { <p class="error" role="alert">{{ list.error() }}</p> }
    @if (list.data(); as rows) {
      @if (rows.length === 0) { <p class="empty">No reports match.</p> }
      @else {
        <table>
          <caption class="sr-only">Reports</caption>
          <thead><tr><th scope="col">Reason</th><th scope="col">Language</th><th scope="col">Reports</th><th scope="col">Last reported</th>
            <th scope="col">Status</th><th scope="col">Note</th><th scope="col"><span class="sr-only">Open</span></th></tr></thead>
          <tbody>
          @for (r of rows; track r.id) {
            <tr [class.selected]="r.id === selectedId()">
              <td>{{ reasonLabel[r.reasonCode] }}</td><td>{{ r.locale }}</td><td>{{ r.reportCount }}</td>
              <td>{{ r.lastReportedAt | date: 'medium' }}</td>
              <td><span class="badge" [class]="'badge ' + r.status">{{ statusLabel[r.status] }}</span></td>
              <td>{{ r.note ? 'Yes' : 'No' }}</td>
              <td><button type="button" class="link" [attr.aria-pressed]="r.id === selectedId()"
                          [attr.aria-label]="'Open report: ' + reasonLabel[r.reasonCode] + ', ' + r.locale" (click)="select(r)">Open</button></td>
            </tr>
          }
          </tbody>
        </table>
      }
    }
    <section aria-labelledby="detail-h" tabindex="-1" #pane>
      <h2 id="detail-h">Report details</h2>
      @if (!selectedId()) { <p class="empty">Select a report to see its details.</p> }
      @if (detail.loading()) { <p aria-live="polite">Loading report…</p> }
      @if (detail.error()) { <p class="error" role="alert">{{ detail.error() }}</p> }
      @if (detail.data(); as d) {
        <div class="card">
          <dl>
            <dt>Reason</dt><dd>{{ reasonLabel[d.reasonCode] }}</dd>
            <dt>Language</dt><dd>{{ d.locale }}</dd>
            <dt>Status</dt><dd>{{ statusLabel[d.status] }}</dd>
            <dt>Times reported</dt><dd>{{ d.reportCount }}</dd>
            <dt>First reported</dt><dd>{{ d.createdAt | date: 'medium' }}</dd>
            <dt>Last reported</dt><dd>{{ d.lastReportedAt | date: 'medium' }}</dd>
            <dt>Revision when reported</dt><dd>{{ d.revisionAtReport }}</dd>
            @if (d.resolutionRevision !== null) { <dt>Resolution revision</dt><dd>{{ d.resolutionRevision }}</dd> }
          </dl>
          <h3>Reader note</h3>
          @if (d.note) { <p class="note" data-testid="report-note">{{ d.note }}</p> } @else { <p class="empty">No note.</p> }
          @if (d.resolutionNote) {
            <h3>Closing note</h3>
            <p class="note" data-testid="resolution-note">{{ d.resolutionNote }}</p>
          }
          <h3>Translation</h3>
          @if (d.translation; as t) {
            <p>Current revision {{ t.currentRevision }} ({{ translationStatus[t.status] }}).
              @if (newer(d)) { A newer revision than the one reported exists. }
              @else { No newer revision than the one reported (revision {{ d.revisionAtReport }}). }
              @if (t.questionArchived) { The question is archived. }
            </p>
            <a [routerLink]="['/questions', d.questionId]" [queryParams]="{ locale: d.locale }">Open the question editor ({{ d.locale }})</a>
          } @else { <p class="empty">The translation no longer exists.</p> }
          <h3>History</h3>
          @if (d.events.length === 0) { <p class="empty">No actions yet.</p> }
          @else {
            <ol>
              @for (e of d.events; track $index) {
                <li><strong>{{ e.action }}</strong> by {{ e.actorName }}, {{ e.at | date: 'medium' }}@if (e.note) { : <span class="note">{{ e.note }}</span> }</li>
              }
            </ol>
          }
        </div>
        @if (actionsAllowed()) {
          <div class="card stack narrow">
            <h3>Actions</h3>
            <label for="report-note-input">Note (required to resolve or reject)</label>
            <textarea id="report-note-input" rows="3" maxlength="1000" [formControl]="note"
                      [attr.aria-describedby]="'report-action-help'"></textarea>
            <p id="report-action-help" class="muted">Resolve needs a note and a newer revision. Reject needs a note.</p>
            @if (d.status === 'open') {
              <button type="button" [disabled]="busy()" (click)="act('triage')">Triage</button>
            }
            <button type="button" [disabled]="busy() || !canResolve()" (click)="act('resolve')">Resolve</button>
            @if (!newer(d)) {
              <p class="muted" role="status">Resolve is unavailable until the translation has a newer revision. Edit the text first, or reject.</p>
            }
            <button type="button" [disabled]="busy() || !hasNote()" (click)="act('reject')">Reject</button>
            @if (problem()) { <p class="error" role="alert">{{ problem() }}</p> }
            @if (conflict()) { <button type="button" class="link" (click)="reload()">Reload</button> }
          </div>
        } @else if (d.status === 'open' || d.status === 'triaged') {
          <p class="muted">@if (!caps().write) { Your role can view reports but not act on them. } @else { Only reviewers and admins can act on inappropriate-content reports. }</p>
        }
      }
    </section>`,
  styles: [`.note { white-space: pre-wrap; overflow-wrap: anywhere; } dt { font-weight: 600; } dd { margin: 0 0 .4rem; } tr.selected { background: #e3edfb; }`],
})
export class ReportInboxComponent implements OnInit {
  private readonly api = inject(ApiClient);
  private readonly counts = inject(ReportCountService);
  readonly caps = inject(SessionService).caps;

  readonly locales = LOCALES;
  readonly reasons = REPORT_REASONS;
  readonly reasonLabel = REASON_LABEL;
  readonly statusLabel = REPORT_STATUS_LABEL;
  readonly translationStatus = STATUS_LABEL;

  readonly list = new AsyncState<ReportSummary[]>();
  readonly detail = new AsyncState<ReportDetail>();
  readonly selectedId = signal<string | null>(null);
  private readonly status = signal<ReportFilter['status']>('');
  private readonly locale = signal<Locale | ''>('');
  private readonly reason = signal<ReportReason | ''>('');
  readonly filter = computed<ReportFilter>(() => ({ status: this.status(), locale: this.locale(), reason: this.reason() }));

  readonly note = new FormControl('', { nonNullable: true });
  readonly busy = signal(false);
  readonly problem = signal<string | null>(null);
  readonly conflict = signal(false);

  ngOnInit(): void { this.loadList(); }

  setStatus(v: ReportFilter['status']): void { this.status.set(v); this.loadList(true); }
  setLocale(v: Locale | ''): void { this.locale.set(v); this.loadList(true); }
  setReason(v: ReportReason | ''): void { this.reason.set(v); this.loadList(true); }

  select(r: ReportSummary): void {
    if (r.id !== this.selectedId()) {
      // Nothing typed or shown for the previous report may carry over to this one.
      this.detail.clear();
      this.note.reset('');
      this.problem.set(null);
      this.conflict.set(false);
    }
    this.selectedId.set(r.id);
    this.loadDetail();
  }
  reload(): void { this.loadList(); this.loadDetail(); }

  newer = hasNewerRevision;
  actionsAllowed(): boolean {
    const d = this.detail.data();
    return !!d && (d.status === 'open' || d.status === 'triaged') && canActOnReport(this.caps(), d.reasonCode);
  }
  hasNote(): boolean { return this.note.value.trim().length > 0; }
  canResolve(): boolean {
    const d = this.detail.data();
    return !!d && this.hasNote() && hasNewerRevision(d);
  }

  act(action: ReportAction): void {
    const d = this.detail.data();
    if (!d || this.busy()) return;
    const note = this.note.value.trim();
    if (action !== 'triage' && !note) { this.problem.set(`A note is required to ${ACTION_LABEL[action].toLowerCase()} a report.`); return; }
    if (action === 'resolve' && !hasNewerRevision(d)) { this.problem.set('Resolve is unavailable until the translation has a newer revision.'); return; }
    this.busy.set(true);
    this.problem.set(null);
    this.conflict.set(false);
    this.api.actOnReport(d.id, action, note || null).subscribe({
      next: () => {
        this.busy.set(false);
        this.note.reset('');
        this.counts.refresh();
        this.reload();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        if (isConflict(e)) { this.conflict.set(true); this.problem.set(`${CONFLICT_MESSAGE} (${errorMessage(e)})`); }
        else this.problem.set(errorMessage(e));
      },
    });
  }

  /** After a filter change the selected report may no longer be listed; then its detail is dropped too. */
  private loadList(pruneSelection = false): void {
    this.list.run(this.api.reports(this.filter()), (rows) => {
      const id = this.selectedId();
      if (pruneSelection && id && !rows.some((r) => r.id === id)) {
        this.selectedId.set(null);
        this.detail.clear();
        this.note.reset('');
        this.problem.set(null);
        this.conflict.set(false);
      }
    });
  }
  private loadDetail(): void {
    const id = this.selectedId();
    if (!id) return;
    this.problem.set(null);
    this.conflict.set(false);
    this.detail.run(this.api.report(id));
  }
}
