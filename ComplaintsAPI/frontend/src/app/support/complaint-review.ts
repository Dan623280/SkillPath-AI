import { DatePipe } from '@angular/common';
import { RepairProposalPanel } from './repair-proposal-panel';
import { Component, DestroyRef, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { AttentionStatus, Complaint, ComplaintHistoryEntry, ComplaintsApi, RepairCompletion, describeApiError } from './complaints-api';

@Component({
  selector: 'app-complaint-review',
  imports: [DatePipe, ReactiveFormsModule, RepairProposalPanel],
  templateUrl: './complaint-review.html',
  styles: ['section { margin-top: .75rem; } form { display: grid; gap: .4rem; max-width: 19rem; } ol { padding-left: 1.1rem; } li { margin-bottom: .4rem; } .history-details { white-space: pre-wrap; overflow-wrap: anywhere; }'],
})
export class ComplaintReview {
  readonly complaint = input.required<Complaint>();
  readonly token = input.required<string>();
  readonly admin = input.required<boolean>();
  readonly statusChanged = output<string>();
  readonly repairCompleted = output<RepairCompletion>();

  private readonly api = inject(ComplaintsApi);
  private readonly destroy = inject(DestroyRef);
  protected readonly modules = ['Identity', 'Billing', 'Learning', 'Assessment', 'Tutors', 'Support', 'Otro'];
  protected readonly priorities = ['Baja', 'Media', 'Alta'];
  protected readonly canStartAttention = computed(() =>
    ['Recibida', 'Clasificada', 'Revisión manual'].includes(this.complaint().status));
  protected readonly maxResolutionLength = 2000;
  protected readonly resolutionForm = new FormGroup({
    resolution: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(this.maxResolutionLength)],
    }),
  });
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

  protected changeStatus(status: AttentionStatus): void {
    if (this.saving() || this.loading() || !this.admin()) return;

    this.error.set('');
    this.message.set('');
    const resolution = status === 'Resuelta' ? this.resolutionForm.controls.resolution.value.trim() : undefined;
    if (status === 'Resuelta' && (!resolution || this.resolutionForm.invalid)) {
      this.error.set('Describe qué se hizo para resolver la incidencia en hasta 2000 caracteres.');
      return;
    }

    this.saving.set(true);
    this.api.changeStatus(this.token(), this.complaint().id, status, resolution)
      .pipe(takeUntilDestroyed(this.destroy)).subscribe({
        next: complaint => {
          this.saving.set(false);
          this.resolutionForm.reset();
          this.message.set(status === 'Resuelta' ? 'Resolución guardada.' : 'Atención iniciada.');
          this.statusChanged.emit(complaint.status);
          this.showHistory();
        },
        error: error => { this.saving.set(false); this.error.set(describeApiError(error)); },
      });
  }

  protected save(): void {
    if (this.saving() || this.loading() || !this.admin()) return;
    this.error.set('');
    this.message.set('');
    this.saving.set(true);
    this.api.classify(this.token(), this.complaint().id, this.form.getRawValue())
      .pipe(takeUntilDestroyed(this.destroy)).subscribe({
        next: () => {
          this.saving.set(false);
          this.message.set('Clasificación guardada.');
          this.statusChanged.emit('Clasificada');
          this.showHistory();
        },
        error: error => { this.saving.set(false); this.error.set(describeApiError(error)); },
      });
  }
}
