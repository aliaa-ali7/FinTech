import { BreakpointObserver } from '@angular/cdk/layout';
import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../core/auth/auth-service';
import { I18n, TranslatePipe } from '../core/i18n/i18n';
import { MessageKey } from '../core/i18n/messages-en';
import { AppTitleStrategy } from '../core/i18n/title-strategy';
import { PreferencesService } from '../core/preferences/preferences';
import { ProfileService } from '../core/session/profile';

interface NavItem {
  path: string;
  label: MessageKey;
  icon: string;
}

const NAV: readonly NavItem[] = [
  { path: '/dashboard', label: 'nav.dashboard', icon: 'dashboard' },
  { path: '/accounts', label: 'nav.accounts', icon: 'accounts' },
  { path: '/transfer', label: 'nav.transfer', icon: 'transfer' },
  { path: '/history', label: 'nav.history', icon: 'history' },
  { path: '/settings', label: 'nav.settings', icon: 'settings' },
];

/**
 * Frame of all signed-in pages: sidebar (collapsible; an icon rail on tablets), top bar with page title,
 * language, theme and user menu, and a bottom navigation on phones. Layout styles: styles/_layout.scss.
 */
@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatTooltipModule,
    TranslatePipe,
  ],
  template: `
    <a class="skip-link" href="#main">{{ 'a11y.skipToContent' | t }}</a>
    <div class="app" [class.collapsed]="collapsed()">
      <aside class="sidebar">
        <a class="logo" routerLink="/dashboard">
          <span class="logo-mark" aria-hidden="true">F</span>
          <span class="logo-text">{{ 'app.name' | t }}</span>
        </a>
        <nav class="side-nav" [attr.aria-label]="'nav.main' | t">
          @for (item of nav; track item.path) {
            <a
              class="side-link"
              [routerLink]="item.path"
              routerLinkActive="active"
              ariaCurrentWhenActive="page"
              [matTooltip]="rail() ? (item.label | t) : ''"
              matTooltipPosition="after"
            >
              <mat-icon [svgIcon]="item.icon" />
              <span class="label">{{ item.label | t }}</span>
            </a>
          }
        </nav>
        <button
          type="button"
          class="side-link collapse-toggle"
          [attr.aria-expanded]="!collapsed()"
          [attr.aria-label]="(collapsed() ? 'nav.expand' : 'nav.collapse') | t"
          (click)="prefs.update({ sidebarCollapsed: !collapsed() })"
        >
          <mat-icon class="flip-rtl" [svgIcon]="collapsed() ? 'chevron-end' : 'chevron-start'" />
          <span class="label">{{ 'nav.collapse' | t }}</span>
        </button>
      </aside>

      <div class="main-col">
        <header class="topbar">
          <a class="logo-mark mobile-only" routerLink="/dashboard" [attr.aria-label]="'app.name' | t">F</a>
          <h1 class="topbar-title">{{ titles.pageTitle() }}</h1>
          <div class="topbar-actions">
            <button
              matButton
              type="button"
              class="lang-button"
              [attr.aria-label]="'topbar.switchLanguage' | t"
              (click)="switchLanguage()"
            >
              <mat-icon svgIcon="language" />
              <span class="desktop-only" [attr.lang]="otherLanguage()">{{ 'topbar.otherLanguage' | t }}</span>
            </button>
            <button
              matIconButton
              type="button"
              [attr.aria-label]="themeLabel() | t"
              [matTooltip]="themeLabel() | t"
              (click)="toggleTheme()"
            >
              <mat-icon [svgIcon]="prefs.effectiveTheme() === 'dark' ? 'light-mode' : 'dark-mode'" />
            </button>
            <button
              type="button"
              class="avatar-button"
              [matMenuTriggerFor]="userMenu"
              [attr.aria-label]="'topbar.accountMenu' | t"
            >
              <span class="avatar" aria-hidden="true">{{ profile.initials() }}</span>
              <span class="desktop-only avatar-name">{{ profile.user()?.firstName }}</span>
              <mat-icon svgIcon="expand-more" class="desktop-only" />
            </button>
            <mat-menu #userMenu="matMenu" xPosition="before">
              @if (profile.user(); as user) {
                <div class="menu-head">
                  <span class="avatar large" aria-hidden="true">{{ profile.initials() }}</span>
                  <span>
                    <strong>{{ user.firstName }} {{ user.lastName }}</strong>
                    <small class="ltr">{{ user.email }}</small>
                  </span>
                </div>
              }
              <a mat-menu-item routerLink="/settings"><mat-icon svgIcon="settings" />{{ 'nav.settings' | t }}</a>
              <button mat-menu-item type="button" [disabled]="loggingOut()" (click)="logout()">
                <mat-icon svgIcon="logout" class="flip-rtl" />{{ 'common.logout' | t }}
              </button>
            </mat-menu>
          </div>
        </header>

        <main id="main" class="content" tabindex="-1">
          <router-outlet />
        </main>
      </div>

      <nav class="bottom-nav" [attr.aria-label]="'nav.main' | t">
        @for (item of nav; track item.path) {
          <a class="bottom-link" [routerLink]="item.path" routerLinkActive="active" ariaCurrentWhenActive="page">
            <span class="bottom-icon"><mat-icon [svgIcon]="item.icon" /></span>
            <span>{{ item.label | t }}</span>
          </a>
        }
      </nav>
    </div>
  `,
})
export class Shell {
  private readonly auth = inject(AuthService);
  protected readonly i18n = inject(I18n);
  protected readonly prefs = inject(PreferencesService);
  protected readonly profile = inject(ProfileService);
  protected readonly titles = inject(AppTitleStrategy);

  protected readonly nav = NAV;
  protected readonly loggingOut = signal(false);

  /** Tablets always get the icon rail; elsewhere it is the user's choice. */
  private readonly tablet = toSignal(
    inject(BreakpointObserver)
      .observe('(min-width: 768px) and (max-width: 1023.98px)')
      .pipe(map((state) => state.matches)),
    { initialValue: false },
  );
  protected readonly collapsed = computed(() => this.prefs.sidebarCollapsed());
  protected readonly rail = computed(() => this.collapsed() || this.tablet());
  protected readonly otherLanguage = computed(() => (this.i18n.language() === 'en' ? 'ar' : 'en'));
  protected readonly themeLabel = computed<MessageKey>(() =>
    this.prefs.effectiveTheme() === 'dark' ? 'topbar.toLight' : 'topbar.toDark',
  );

  constructor() {
    this.profile.load();
  }

  protected switchLanguage(): void {
    this.prefs.update({ language: this.otherLanguage() });
  }

  protected toggleTheme(): void {
    this.prefs.update({ theme: this.prefs.effectiveTheme() === 'dark' ? 'light' : 'dark' });
  }

  protected logout(): void {
    this.loggingOut.set(true);
    this.auth.logout().subscribe();
  }
}
