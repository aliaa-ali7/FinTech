import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { I18n } from './i18n';
import { EN, MessageKey } from './messages-en';

/**
 * Route titles are message keys. The browser tab and the page heading in the top bar show them in the
 * current language, and change with it.
 */
@Injectable({ providedIn: 'root' })
export class AppTitleStrategy extends TitleStrategy {
  private readonly i18n = inject(I18n);
  private readonly key = signal<MessageKey | null>(null);

  /** The current page's title, translated. */
  readonly pageTitle = computed(() => {
    const key = this.key();
    return key ? this.i18n.t(key) : '';
  });

  constructor() {
    super();
    const title = inject(Title);
    effect(() => {
      const page = this.pageTitle();
      title.setTitle(page ? `${page} · ${this.i18n.t('app.name')}` : this.i18n.t('app.name'));
    });
  }

  override updateTitle(snapshot: RouterStateSnapshot): void {
    const key = this.buildTitle(snapshot);
    this.key.set(key !== undefined && key in EN ? (key as MessageKey) : null);
  }
}
