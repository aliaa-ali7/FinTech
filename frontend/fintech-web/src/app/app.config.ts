import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  effect,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { DateAdapter, provideNativeDateAdapter } from '@angular/material/core';
import { TitleStrategy, provideRouter, withComponentInputBinding, withInMemoryScrolling } from '@angular/router';
import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth-interceptor';
import { AuthService } from './core/auth/auth-service';
import { I18n } from './core/i18n/i18n';
import { AppTitleStrategy } from './core/i18n/title-strategy';
import { registerIcons } from './core/icons';
import { PreferencesService } from './core/preferences/preferences';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(
      routes,
      withComponentInputBinding(),
      withInMemoryScrolling({ scrollPositionRestoration: 'top' }),
    ),
    provideHttpClient(withInterceptors([authInterceptor])),
    provideNativeDateAdapter(),
    { provide: TitleStrategy, useExisting: AppTitleStrategy },
    provideAppInitializer(registerIcons),
    // Theme and language before the first page shows, so it does not flash in the wrong ones.
    provideAppInitializer(() => {
      inject(PreferencesService);
      const i18n = inject(I18n);
      const dates = inject(DateAdapter);
      effect(() => dates.setLocale(i18n.locale()));
    }),
    // Silent refresh: the first navigation waits for it, so a page reload keeps the user logged in.
    provideAppInitializer(() => inject(AuthService).restoreSession()),
  ],
};
