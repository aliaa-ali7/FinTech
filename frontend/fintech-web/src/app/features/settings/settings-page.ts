import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { AuthService } from '../../core/auth/auth-service';
import { I18n, LANGUAGES, Language, TranslatePipe } from '../../core/i18n/i18n';
import { MessageKey } from '../../core/i18n/messages-en';
import { PreferencesService, ThemePreference } from '../../core/preferences/preferences';
import { ProfileService } from '../../core/session/profile';

const THEMES: readonly { value: ThemePreference; label: MessageKey; icon: string }[] = [
  { value: 'system', label: 'theme.system', icon: 'system-mode' },
  { value: 'light', label: 'theme.light', icon: 'light-mode' },
  { value: 'dark', label: 'theme.dark', icon: 'dark-mode' },
];

@Component({
  selector: 'app-settings-page',
  imports: [MatButtonModule, MatButtonToggleModule, MatIconModule, MatSlideToggleModule, TranslatePipe],
  template: `
    <div class="page narrow">
      <p class="page-subtitle">{{ 'settings.subtitle' | t }}</p>

      <section class="panel stagger">
        <div class="row" style="--i: 0">
          <div class="text">
            <h2 class="panel-title" id="appearance">{{ 'settings.appearance' | t }}</h2>
            <p class="muted">{{ 'settings.appearanceText' | t }}</p>
          </div>
          <mat-button-toggle-group
            aria-labelledby="appearance"
            [value]="prefs.theme()"
            (change)="prefs.update({ theme: $event.value })"
            hideSingleSelectionIndicator
          >
            @for (theme of themes; track theme.value) {
              <mat-button-toggle [value]="theme.value">
                <mat-icon [svgIcon]="theme.icon" />{{ theme.label | t }}
              </mat-button-toggle>
            }
          </mat-button-toggle-group>
        </div>

        <div class="row" style="--i: 1">
          <div class="text">
            <h2 class="panel-title" id="language">{{ 'settings.language' | t }}</h2>
            <p class="muted">{{ 'settings.languageText' | t }}</p>
          </div>
          <mat-button-toggle-group
            aria-labelledby="language"
            [value]="i18n.language()"
            (change)="setLanguage($event.value)"
            hideSingleSelectionIndicator
          >
            @for (language of languages; track language) {
              <mat-button-toggle [value]="language" [lang]="language">{{ languageName(language) | t }}</mat-button-toggle>
            }
          </mat-button-toggle-group>
        </div>

        <div class="row" style="--i: 2">
          <div class="text">
            <h2 class="panel-title">{{ 'settings.privacy' | t }}</h2>
            <p class="muted" id="hide-text">{{ 'settings.hideBalancesText' | t }}</p>
          </div>
          <mat-slide-toggle
            [checked]="prefs.hideBalances()"
            (change)="prefs.update({ hideBalances: $event.checked })"
            aria-describedby="hide-text"
          >
            {{ 'settings.hideBalances' | t }}
          </mat-slide-toggle>
        </div>
      </section>

      @if (profile.user(); as user) {
        <section class="panel">
          <h2 class="panel-title">{{ 'settings.profile' | t }}</h2>
          <div class="profile">
            <span class="avatar big" aria-hidden="true">{{ profile.initials() }}</span>
            <dl class="details-list">
              <div>
                <dt>{{ 'settings.name' | t }}</dt>
                <dd>{{ user.firstName }} {{ user.lastName }}</dd>
              </div>
              <div>
                <dt>{{ 'settings.email' | t }}</dt>
                <dd><span class="ltr">{{ user.email }}</span></dd>
              </div>
            </dl>
          </div>
        </section>
      }

      <section class="panel row">
        <div class="text">
          <h2 class="panel-title">{{ 'settings.session' | t }}</h2>
          <p class="muted">{{ 'settings.sessionText' | t }}</p>
        </div>
        <button matButton="outlined" type="button" class="logout" [disabled]="loggingOut()" (click)="logout()">
          <mat-icon svgIcon="logout" class="flip-rtl" />{{ 'common.logout' | t }}
        </button>
      </section>

      <p class="muted small">{{ 'settings.storedNote' | t }}</p>
    </div>
  `,
  styles: `
    .narrow { max-width: 760px; }
    .row { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: var(--s-4); }
    .panel > .row + .row { margin-top: var(--s-5); padding-top: var(--s-5); border-top: 1px solid var(--c-border); }
    .text { flex: 1 1 260px; }
    .text p { margin: var(--s-1) 0 0; }
    mat-button-toggle .mat-icon { width: 18px; height: 18px; margin-inline-end: var(--s-1); vertical-align: -3px; }
    .profile { display: flex; align-items: center; gap: var(--s-5); margin-top: var(--s-3); }
    .profile .details-list { flex: 1; }
    .avatar.big { width: 64px; height: 64px; font-size: var(--fs-xl); flex: none; }
    .logout { color: var(--c-danger); }
    .small { font-size: var(--fs-sm); }
  `,
})
export class SettingsPage {
  private readonly auth = inject(AuthService);
  protected readonly prefs = inject(PreferencesService);
  protected readonly profile = inject(ProfileService);
  protected readonly i18n = inject(I18n);

  protected readonly themes = THEMES;
  protected readonly languages = LANGUAGES;
  protected readonly loggingOut = signal(false);

  protected setLanguage(language: Language): void {
    this.prefs.update({ language });
  }

  protected languageName(language: Language): MessageKey {
    return `lang.${language}`;
  }

  protected logout(): void {
    this.loggingOut.set(true);
    this.auth.logout().subscribe();
  }
}
