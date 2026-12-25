import { TestBed } from '@angular/core/testing';
import { I18n } from '../i18n/i18n';
import { DEFAULT_PREFERENCES, PreferencesService } from './preferences';

describe('PreferencesService', () => {
  const html = document.documentElement;

  beforeEach(() => {
    localStorage.clear();
    html.classList.remove('theme-light', 'theme-dark');
  });

  afterEach(() => {
    localStorage.clear();
    TestBed.inject(I18n).use('en');
  });

  it('follows the system theme and uses English by default', () => {
    const prefs = TestBed.inject(PreferencesService);

    expect(prefs.preferences()).toEqual(DEFAULT_PREFERENCES);
    expect(html.classList.contains('theme-light')).toBe(false);
    expect(html.classList.contains('theme-dark')).toBe(false);
    expect(TestBed.inject(I18n).language()).toBe('en');
  });

  it('applies a chosen theme and language', () => {
    const prefs = TestBed.inject(PreferencesService);

    prefs.update({ theme: 'dark', language: 'ar' });

    expect(html.classList.contains('theme-dark')).toBe(true);
    expect(prefs.effectiveTheme()).toBe('dark');
    expect(html.dir).toBe('rtl');
  });

  it('saves the choices per user and never stores anything else', () => {
    const prefs = TestBed.inject(PreferencesService);
    prefs.useUser('user-1');
    prefs.update({ hideBalances: true });

    prefs.useUser('user-2');
    prefs.update({ hideBalances: false, theme: 'light' });

    prefs.useUser('user-1');
    expect(prefs.hideBalances()).toBe(true);
    expect(Object.keys(localStorage).sort()).toEqual([
      'fintech.preferences',
      'fintech.preferences.user-1',
      'fintech.preferences.user-2',
    ]);
  });

  it('ignores stored values it does not expect', () => {
    localStorage.setItem('fintech.preferences', JSON.stringify({ theme: 'neon', language: 'fr', hideBalances: 'yes' }));

    expect(TestBed.inject(PreferencesService).preferences()).toEqual(DEFAULT_PREFERENCES);
  });
});
