import { Component, input } from '@angular/core';
import { MediaAsset, PLACEHOLDER_BADGE } from '../models';

/** Metadata of one media asset. No image preview: see MediaLibraryComponent for why. */
@Component({
  selector: 'app-media-info',
  standalone: true,
  template: `
    @if (asset(); as a) {
      <span class="media-info">
        {{ a.width }}x{{ a.height }} {{ a.format }}, {{ a.sourceType }}, <code>{{ a.hash.slice(0, 12) }}</code>
        @if (a.sourceType === 'placeholder') { <strong class="badge placeholder" data-testid="placeholder-badge">{{ badge }}</strong> }
      </span>
    } @else { <span class="muted">{{ missing() }}</span> }`,
})
export class MediaInfoComponent {
  readonly asset = input<MediaAsset | null | undefined>(null);
  readonly missing = input('No image.');
  readonly badge = PLACEHOLDER_BADGE;
}
