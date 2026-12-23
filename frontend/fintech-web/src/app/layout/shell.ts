import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatToolbarModule } from '@angular/material/toolbar';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { UserProfile } from '../core/api/models';
import { AuthService } from '../core/auth/auth-service';

/** Frame of all signed-in pages. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatToolbarModule, MatButtonModule, MatIconModule],
  template: `
    <mat-toolbar class="toolbar">
      <a routerLink="/dashboard" class="brand">FinTech</a>
      <nav class="nav">
        <a matButton routerLink="/dashboard" routerLinkActive="active">Accounts</a>
        <a matButton routerLink="/transfer" routerLinkActive="active">Transfer</a>
      </nav>
      <span class="spacer"></span>
      @if (user(); as u) {
        <span class="user">{{ u.firstName }} {{ u.lastName }}</span>
      }
      <button matIconButton type="button" aria-label="Log out" title="Log out" [disabled]="loggingOut()" (click)="logout()">
        <mat-icon svgIcon="logout" />
      </button>
    </mat-toolbar>
    <main class="content">
      <router-outlet />
    </main>
  `,
  styles: `
    .toolbar { position: sticky; top: 0; z-index: 2; gap: 8px; }
    .brand { color: inherit; text-decoration: none; font-weight: 700; letter-spacing: 0.02em; margin-right: 8px; }
    .nav { display: flex; gap: 4px; }
    .nav a { color: inherit; }
    .nav a.active { background: color-mix(in srgb, currentColor 14%, transparent); }
    .spacer { flex: 1; }
    .user { font-size: 0.9rem; opacity: 0.9; }
    .content { max-width: 1100px; margin: 0 auto; padding: 24px 16px 48px; }
    @media (max-width: 600px) {
      .user { display: none; }
      .content { padding: 16px 12px 32px; }
    }
  `,
})
export class Shell {
  private readonly auth = inject(AuthService);

  protected readonly user = signal<UserProfile | null>(null);
  protected readonly loggingOut = signal(false);

  constructor() {
    inject(HttpClient)
      .get<UserProfile>('/api/auth/me')
      .subscribe({ next: (profile) => this.user.set(profile), error: () => this.user.set(null) });
  }

  protected logout(): void {
    this.loggingOut.set(true);
    this.auth.logout().subscribe();
  }
}
