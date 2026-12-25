import { Directive, inject, signal } from '@angular/core';
import { FriendlyError } from '../../core/errors/friendly-error';
import { I18n } from '../../core/i18n/i18n';
import { PreferencesService } from '../../core/preferences/preferences';

/** What the login and register pages share: their template, language and theme switches. */
@Directive()
export abstract class AuthPageBase {
  protected readonly i18n = inject(I18n);
  protected readonly prefs = inject(PreferencesService);

  abstract readonly mode: 'login' | 'register';
  protected readonly busy = signal(false);
  protected readonly error = signal<FriendlyError | null>(null);
  protected readonly showPassword = signal(false);

  protected toggleLanguage(): void {
    this.prefs.update({ language: this.i18n.language() === 'en' ? 'ar' : 'en' });
  }

  protected toggleTheme(): void {
    this.prefs.update({ theme: this.prefs.effectiveTheme() === 'dark' ? 'light' : 'dark' });
  }
}
