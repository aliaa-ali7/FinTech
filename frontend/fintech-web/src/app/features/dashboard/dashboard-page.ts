import { Clipboard } from '@angular/cdk/clipboard';
import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import { AccountsApi } from '../../core/api/accounts-api';
import { Account } from '../../core/api/models';
import { FriendlyError, toFriendlyError } from '../../core/errors/friendly-error';
import { IbanPipe, MoneyPipe } from '../../core/money/money-pipe';
import { ErrorAlert } from '../../shared/error-alert';
import { StatusBadge } from '../../shared/status-badge';

@Component({
  selector: 'app-dashboard-page',
  imports: [
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MoneyPipe,
    IbanPipe,
    ErrorAlert,
    StatusBadge,
  ],
  templateUrl: './dashboard-page.html',
  styleUrl: './dashboard-page.scss',
})
export class DashboardPage {
  private readonly clipboard = inject(Clipboard);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly accounts = signal<Account[] | null>(null);
  protected readonly error = signal<FriendlyError | null>(null);

  constructor() {
    inject(AccountsApi)
      .list()
      .subscribe({
        next: (accounts) => this.accounts.set(accounts),
        error: (error: unknown) => this.error.set(toFriendlyError(error)),
      });
  }

  protected copyIban(iban: string): void {
    this.clipboard.copy(iban);
    this.snackBar.open('IBAN copied', undefined, { duration: 2000 });
  }
}
