import { HttpClient } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { UserProfile } from '../api/models';
import { AuthService } from '../auth/auth-service';
import { PreferencesService } from '../preferences/preferences';

/** The signed-in user's profile, loaded once per session; it also selects that user's preferences. */
@Injectable({ providedIn: 'root' })
export class ProfileService {
  private readonly http = inject(HttpClient);
  private readonly preferences = inject(PreferencesService);
  private loading = false;

  readonly user = signal<UserProfile | null>(null);
  readonly initials = computed(() => {
    const user = this.user();
    return user ? `${user.firstName.charAt(0)}${user.lastName.charAt(0)}`.toLocaleUpperCase() : '';
  });

  constructor() {
    const auth = inject(AuthService);
    effect(() => {
      if (!auth.isAuthenticated()) {
        this.user.set(null);
        this.preferences.useUser(null);
      }
    });
  }

  load(): void {
    if (this.user() !== null || this.loading) {
      return;
    }
    this.loading = true;
    this.http.get<UserProfile>('/api/auth/me').subscribe({
      next: (profile) => {
        this.user.set(profile);
        this.preferences.useUser(profile.id);
        this.loading = false;
      },
      error: () => (this.loading = false),
    });
  }
}
