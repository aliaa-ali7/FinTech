import { DOCUMENT } from '@angular/common';
import { Injectable, computed, inject, signal } from '@angular/core';
import { I18n, LANGUAGES, Language } from '../i18n/i18n';

export type ThemePreference = 'system' | 'light' | 'dark';

export interface Preferences {
  theme: ThemePreference;
  language: Language;
  hideBalances: boolean;
  sidebarCollapsed: boolean;
}

export const DEFAULT_PREFERENCES: Readonly<Preferences> = {
  theme: 'system',
  language: 'en',
  hideBalances: false,
  sidebarCollapsed: false,
};

const DEVICE_KEY = 'fintech.preferences';
const userKey = (userId: string) => `${DEVICE_KEY}.${userId}`;

/**
 * Display choices, saved in localStorage per user (and the last choice for the login page). Only
 * these harmless settings are stored: tokens never are (see AuthService).
 * The theme is applied with a class on <html> that sets CSS color-scheme; "system" sets none, so the
 * light-dark() colors follow the device, live.
 */
@Injectable({ providedIn: 'root' })
export class PreferencesService {
  private readonly document = inject(DOCUMENT);
  private readonly i18n = inject(I18n);
  private readonly storage = safeStorage(this.document);
  private readonly state = signal<Preferences>(read(this.storage, DEVICE_KEY) ?? DEFAULT_PREFERENCES);
  private readonly prefersDark = signal(false);
  private userId: string | null = null;

  readonly preferences = this.state.asReadonly();
  readonly theme = computed(() => this.state().theme);
  readonly hideBalances = computed(() => this.state().hideBalances);
  readonly sidebarCollapsed = computed(() => this.state().sidebarCollapsed);
  /** What is shown now: "system" resolved with the device setting. */
  readonly effectiveTheme = computed<'light' | 'dark'>(() => {
    const theme = this.state().theme;
    return theme === 'system' ? (this.prefersDark() ? 'dark' : 'light') : theme;
  });

  constructor() {
    const query = this.document.defaultView?.matchMedia?.('(prefers-color-scheme: dark)');
    if (query) {
      this.prefersDark.set(query.matches);
      query.addEventListener?.('change', (event) => this.prefersDark.set(event.matches));
    }
    this.apply();
  }

  update(change: Partial<Preferences>): void {
    this.state.update((current) => ({ ...current, ...change }));
    this.save();
    this.apply();
  }

  /** After login: the user's own choices, or the current ones as a start. Null after logout. */
  useUser(userId: string | null): void {
    this.userId = userId;
    if (userId !== null) {
      const stored = read(this.storage, userKey(userId));
      if (stored) {
        this.state.set(stored);
      }
      this.save();
    }
    this.apply();
  }

  private save(): void {
    const json = JSON.stringify(this.state());
    try {
      this.storage?.setItem(DEVICE_KEY, json);
      if (this.userId !== null) {
        this.storage?.setItem(userKey(this.userId), json);
      }
    } catch {
      // Storage full or blocked: the choice still applies until the page is closed.
    }
  }

  private apply(): void {
    const { theme, language } = this.state();
    this.i18n.use(language);
    const html = this.document.documentElement;
    html.classList.toggle('theme-light', theme === 'light');
    html.classList.toggle('theme-dark', theme === 'dark');
  }
}

function safeStorage(document: Document): Storage | null {
  try {
    return document.defaultView?.localStorage ?? null;
  } catch {
    return null; // blocked by the browser's privacy settings
  }
}

/** Stored values are checked field by field: anything unexpected falls back to the default. */
function read(storage: Storage | null, key: string): Preferences | null {
  let value: unknown;
  try {
    value = JSON.parse(storage?.getItem(key) ?? 'null');
  } catch {
    return null;
  }
  if (typeof value !== 'object' || value === null) {
    return null;
  }
  const stored = value as Partial<Record<keyof Preferences, unknown>>;
  return {
    theme: ['system', 'light', 'dark'].includes(stored.theme as string)
      ? (stored.theme as ThemePreference)
      : DEFAULT_PREFERENCES.theme,
    language: LANGUAGES.includes(stored.language as Language)
      ? (stored.language as Language)
      : DEFAULT_PREFERENCES.language,
    hideBalances: typeof stored.hideBalances === 'boolean' ? stored.hideBalances : DEFAULT_PREFERENCES.hideBalances,
    sidebarCollapsed:
      typeof stored.sidebarCollapsed === 'boolean' ? stored.sidebarCollapsed : DEFAULT_PREFERENCES.sidebarCollapsed,
  };
}
