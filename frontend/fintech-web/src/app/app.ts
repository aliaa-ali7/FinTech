import { Dir } from '@angular/cdk/bidi';
import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { I18n } from './core/i18n/i18n';

/**
 * The cdk Dir wrapper tells Material components the reading direction and announces changes, so
 * menus, selects and the datepicker flip at once when the language changes.
 */
@Component({
  selector: 'app-root',
  imports: [RouterOutlet, Dir],
  template: `<div class="root" [dir]="i18n.dir()"><router-outlet /></div>`,
  styles: `.root { display: contents; }`,
})
export class App {
  protected readonly i18n = inject(I18n);
}
