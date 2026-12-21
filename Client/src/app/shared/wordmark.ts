import { Component } from '@angular/core';

/**
 * The DafDine wordmark: "Daf" in the surrounding ink colour and "Dine" in the
 * brand gradient with a hand-drawn underline. Size it with the --wm-size CSS
 * variable on the host or a parent.
 */
@Component({
  selector: 'app-wordmark',
  host: { class: 'wm', role: 'img', 'aria-label': 'DafDine' },
  template: `<span class="wm-daf" aria-hidden="true">Daf</span><span class="wm-dine" aria-hidden="true">Dine</span>`,
})
export class Wordmark {}
