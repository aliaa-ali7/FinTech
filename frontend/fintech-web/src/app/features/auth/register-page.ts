import { Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Router, RouterLink } from '@angular/router';
import { finalize, switchMap } from 'rxjs';
import { AuthService } from '../../core/auth/auth-service';
import { toFriendlyError } from '../../core/errors/friendly-error';
import { TranslatePipe } from '../../core/i18n/i18n';
import { ErrorAlert } from '../../shared/error-alert';
import { AuthPageBase } from './auth-page-base';

// Same rules as the Identity API, so most mistakes are shown before sending.
const PASSWORD_RULES = [
  Validators.required,
  Validators.minLength(8),
  Validators.maxLength(128),
  Validators.pattern(/[A-Z]/),
  Validators.pattern(/[a-z]/),
  Validators.pattern(/[0-9]/),
  Validators.pattern(/[^a-zA-Z0-9]/),
];

@Component({
  selector: 'app-register-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    MatTooltipModule,
    TranslatePipe,
    ErrorAlert,
  ],
  templateUrl: './auth-page.html',
  styleUrl: './auth-page.scss',
})
export class RegisterPage extends AuthPageBase {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly mode: 'login' | 'register' = 'register';
  protected readonly form = inject(NonNullableFormBuilder).group({
    firstName: ['', [Validators.required, Validators.maxLength(100)]],
    lastName: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    password: ['', PASSWORD_RULES],
  });

  protected submit(): void {
    if (this.form.invalid || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }

    const request = this.form.getRawValue();
    this.busy.set(true);
    this.error.set(null);
    this.auth
      .register(request)
      .pipe(
        switchMap(() => this.auth.login(request.email, request.password)),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: () => void this.router.navigateByUrl('/dashboard'),
        error: (error: unknown) => this.error.set(toFriendlyError(error)),
      });
  }
}
