import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Complaint, ComplaintsApi, ProposalDecision, RepairCompletion, RepairProposalReview, describeApiError, detachCourseOperation } from './complaints-api';

@Component({
  selector: 'app-repair-proposal-panel',
  imports: [DatePipe, ReactiveFormsModule],
  templateUrl: './repair-proposal-panel.html',
  styles: [`
    section, article { margin-block: .75rem; }
    dt { font-weight: 600; }
    dd { margin: 0 0 .5rem; overflow-wrap: anywhere; white-space: pre-wrap; }
    form { display: grid; gap: .5rem; max-width: 25rem; }
  `],
})
export class RepairProposalPanel {
  readonly complaint = input.required<Complaint>();
  readonly token = input.required<string>();
  readonly updated = output<void>();
  readonly repairCompleted = output<RepairCompletion>();

  private readonly api = inject(ComplaintsApi);
  private readonly destroy = inject(DestroyRef);
  protected readonly proposals = signal<RepairProposalReview[] | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly message = signal('');
  protected readonly maximumReason = 2000;
  protected readonly maximumResolutionContext = 1000;
  protected readonly resolutionContext = new FormControl('', { nonNullable: true });
  protected readonly detachCourseOperation = detachCourseOperation;
  protected readonly decisions: readonly ProposalDecision[] = ['Aprobada', 'Rechazada', 'Revisión humana'];
  protected readonly form = new FormGroup({
    decision: new FormControl<ProposalDecision | ''>('', { nonNullable: true }),
    reason: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(this.maximumReason)] }),
    authorizeDetach: new FormControl(false, { nonNullable: true }),
  });
  protected readonly inAttention = computed(() => this.complaint().status === 'En atención');
  protected readonly canGenerate = computed(() => this.inAttention() && this.proposals()?.every(
    item => !['Pendiente', 'Aprobada'].includes(item.proposal.status)) === true);

  protected readonly hasPriorProposal = computed(() => (this.proposals()?.length ?? 0) > 0);

  protected load(): void {
    if (this.busy()) return;
    this.error.set('');
    this.busy.set(true);
    this.api.listProposals(this.token(), this.complaint().id).pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: items => { this.proposals.set(items); this.busy.set(false); },
      error: error => this.showError(error),
    });
  }

  protected generate(): void {
    if (this.busy() || !this.canGenerate()) return;
    this.error.set('');
    this.message.set('');
    this.busy.set(true);
    this.api.generateProposal(this.token(), this.complaint().id).pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: proposal => {
        this.proposals.update(items => [{ proposal, decision: null, execution: null }, ...(items ?? [])]);
        this.message.set('Propuesta pendiente guardada.');
        this.busy.set(false);
        this.updated.emit();
      },
      error: error => this.showError(error),
    });
  }

  protected decide(proposalId: string): void {
    if (this.busy() || !this.inAttention()) return;
    this.error.set('');
    this.message.set('');
    const { decision, reason, authorizeDetach } = this.form.getRawValue();
    if (!decision) { this.error.set('Selecciona una decisión.'); return; }
    if (decision !== 'Aprobada' && !reason.trim()) {
      this.error.set('Escribe el motivo del rechazo o de la revisión humana.');
      return;
    }
    if (this.form.invalid) { this.error.set('El motivo admite hasta 2000 caracteres.'); return; }

    this.busy.set(true);
    const target = decision === 'Aprobada' && authorizeDetach ? this.complaint().courseId : null;
    this.api.decideProposal(this.token(), this.complaint().id, proposalId, decision, reason, target)
      .pipe(takeUntilDestroyed(this.destroy)).subscribe({
        next: result => {
          this.proposals.update(items => items?.map(item => item.proposal.id === proposalId ? result : item) ?? [result]);
          this.form.reset();
          this.message.set('Decisión registrada.');
          this.busy.set(false);
          this.updated.emit();
        },
        error: error => this.showError(error),
      });
  }

  protected execute(item: RepairProposalReview): void {
    if (this.busy() || !this.inAttention() || item.execution || item.decision?.operation !== detachCourseOperation) return;
    this.error.set('');
    this.message.set('');
    this.busy.set(true);

    this.api.executeRepair(this.token(), this.complaint().id, item.proposal.id, this.resolutionContext.value.trim())
      .pipe(takeUntilDestroyed(this.destroy)).subscribe({
        next: result => {
          this.proposals.update(items => items?.map(review => review.proposal.id === item.proposal.id
            ? { ...review, execution: result.execution } : review) ?? []);
          this.resolutionContext.reset();
          this.message.set(result.execution.status === 'Verificada'
            ? 'Reparación verificada.' : 'Incidencia derivada a revisión manual.');
          this.busy.set(false);
          this.repairCompleted.emit({ complaintStatus: result.complaintStatus, courseId: result.courseId });
          this.updated.emit();
        },
        error: error => this.showError(error),
      });
  }

  private showError(error: unknown): void {
    this.busy.set(false);
    if (error instanceof HttpErrorResponse && error.status === 503) {
      this.error.set('El proveedor de IA no devolvió una propuesta válida. Intenta de nuevo.');
    } else if (error instanceof HttpErrorResponse && error.status === 409) {
      this.error.set('La propuesta o la incidencia cambió. Actualiza las propuestas y la bandeja.');
    } else {
      this.error.set(describeApiError(error));
    }
  }
}
