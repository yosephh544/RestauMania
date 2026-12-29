import { Component } from '@angular/core';

/**
 * The Ember wordmark with a warm ember dot. Size it with the --wm-size CSS
 * variable on the host or a parent.
 */
@Component({
  selector: 'app-wordmark',
  host: { class: 'wm', role: 'img', 'aria-label': 'Ember' },
  template: `<span class="wm-ember" aria-hidden="true">Ember</span><span class="wm-spark" aria-hidden="true"></span>`,
})
export class Wordmark {}
