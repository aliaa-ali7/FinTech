import { Component, computed, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatRadioModule } from '@angular/material/radio';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AccountsApi } from '../../core/api/accounts-api';
import { Account, CURRENCIES, Currency } from '../../core/api/models';
import { FriendlyError, toFriendlyError } from '../../core/errors/friendly-error';
import { ErrorAlert } from '../../shared/error-alert';

const CURRENCY_NAMES: Record<Currency, string> = {
  EGP: 'Egyptian pound',
  USD: 'US dollar',
  EUR: 'Euro',
};

@Component({
  selector: 'app-open-account-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatProgressBarModule,
    MatRadioModule,
    ErrorAlert,
  ],
  template: `
    <h1>Open an account</h1>
    <mat-card appearance="outlined" class="card">
      @if (busy()) {
        <mat-progress-bar mode="indeterminate" />
      }
      <mat-card-content>
        <app-error-alert [error]="error()" />
        <p>Choose the currency. You can have one open account per currency.</p>
        <mat-radio-group [formControl]="currency" class="options" aria-label="Currency">
          @for (code of currencies; track code) {
            <mat-radio-button [value]="code" [disabled]="taken().has(code)">
              <strong>{{ code }}</strong> · {{ names[code] }}
              @if (taken().has(code)) {
                <span class="note">(already open)</span>
              }
            </mat-radio-button>
          }
        </mat-radio-group>
      </mat-card-content>
      <mat-card-actions align="end">
        <a matButton routerLink="/dashboard">Cancel</a>
        <button matButton="filled" type="button" [disabled]="busy() || currency.invalid" (click)="open()">
          Open account
        </button>
      </mat-card-actions>
    </mat-card>
  `,
  styles: `
    .card { max-width: 520px; overflow: hidden; }
    .options { display: flex; flex-direction: column; gap: 4px; margin-top: 8px; }
    .note { color: var(--mat-sys-on-surface-variant); margin-left: 4px; }
  `,
})
export class OpenAccountPage {
  private readonly api = inject(AccountsApi);
  private readonly router = inject(Router);
  private readonly snackBar = inject(MatSnackBar);
  private readonly existing = signal<Account[]>([]);

  protected readonly currencies = CURRENCIES;
  protected readonly names = CURRENCY_NAMES;
  protected readonly taken = computed(
    () => new Set(this.existing().filter((a) => a.status !== 'Closed').map((a) => a.currency)),
  );
  protected readonly currency = new FormControl<Currency | null>(null, Validators.required);
  protected readonly busy = signal(false);
  protected readonly error = signal<FriendlyError | null>(null);

  constructor() {
    this.api.list().subscribe({ next: (accounts) => this.existing.set(accounts) });
  }

  protected open(): void {
    const currency = this.currency.value;
    if (currency === null || this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.api
      .open(currency)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: (account) => {
          this.snackBar.open(`Your ${account.currency} account is open`, undefined, { duration: 3000 });
          void this.router.navigate(['/accounts', account.id]);
        },
        error: (error: unknown) => this.error.set(toFriendlyError(error)),
      });
  }
}
