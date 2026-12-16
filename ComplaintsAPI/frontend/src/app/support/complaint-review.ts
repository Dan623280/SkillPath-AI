import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Complaint, ComplaintHistoryEntry, ComplaintsApi, describeApiError } from './complaints-api';

@Component({
  selector: 'app-complaint-review',
  imports: [DatePipe, ReactiveFormsModule],
  templateUrl: './complaint-review.html',
  styles: ['section { margin-top: .75rem; } form { display: grid; gap: .4rem; max-width: 19rem; } ol { padding-left: 1.1rem; } li { margin-bottom: .4rem; }'],
})
export class ComplaintReview {
  readonly complaint = input.required<Complaint>();
  readonly token = input.required<string>();
  readonly admin = input.required<boolean>();
  readonly classified = output<void>();

  private readonly api = inject(ComplaintsApi);
  private readonly destroy = inject(DestroyRef);
  protected readonly modules = ['Identity', 'Billing', 'Learning', 'Assessment', 'Tutors', 'Support', 'Otro'];
  protected readonly priorities = ['Baja', 'Media', 'Alta'];
  protected readonly entries = signal<ComplaintHistoryEntry[] | null>(null);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal('');
  protected readonly message = signal('');
  protected readonly form = new FormGroup({
    module: new FormControl('Support', { nonNullable: true }),
    priority: new FormControl('Media', { nonNullable: true }),
  });

  protected showHistory(): void {
    if (this.loading()) return;
    this.error.set('');
    this.loading.set(true);
    this.api.history(this.token(), this.complaint().id).pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: entries => { this.entries.set(entries); this.loading.set(false); },
      error: error => { this.error.set(describeApiError(error)); this.loading.set(false); },
    });
  }

  protected save(): void {
    if (this.saving() || !this.admin()) return;
    this.error.set('');
    this.message.set('');
    this.saving.set(true);
    this.api.classify(this.token(), this.complaint().id, this.form.getRawValue())
      .pipe(takeUntilDestroyed(this.destroy)).subscribe({
        next: () => {
          this.saving.set(false);
          this.message.set('Clasificación guardada.');
          this.classified.emit();
          this.showHistory();
        },
        error: error => { this.saving.set(false); this.error.set(describeApiError(error)); },
      });
  }
}
