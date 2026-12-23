import { Component, input, output, signal } from '@angular/core';
import { MediaAsset } from '../models';
import { MediaInfoComponent } from './media-info.component';

/** Chooses one media asset from the library (or none). The parent does the saving. */
@Component({
  selector: 'app-media-picker',
  standalone: true,
  imports: [MediaInfoComponent],
  template: `
    <div class="row">
      <app-media-info [asset]="current()" [missing]="missing()" />
      @if (editable()) {
        <label>{{ label() }}
          <select #sel [disabled]="busy()" (change)="picked.set(sel.value)">
            <option value="">Choose from the media library</option>
            @for (a of assets(); track a.id) { <option [value]="a.id">{{ a.sourceType }} {{ a.width }}x{{ a.height }} {{ a.hash.slice(0, 8) }}{{ a.sourceType === 'placeholder' ? ' (PLACEHOLDER)' : '' }}</option> }
          </select></label>
        <button type="button" (click)="chosen.emit(sel.value)" [disabled]="busy() || !picked()">Attach</button>
        @if (current()) { <button type="button" class="link" (click)="cleared.emit()" [disabled]="busy()">Remove image</button> }
      }
    </div>`,
})
export class MediaPickerComponent {
  readonly assets = input<MediaAsset[]>([]);
  readonly current = input<MediaAsset | null>(null);
  readonly label = input('Image');
  readonly missing = input('No image.');
  readonly editable = input(false);
  readonly busy = input(false);
  readonly picked = signal('');
  readonly chosen = output<string>();
  readonly cleared = output<void>();
}
