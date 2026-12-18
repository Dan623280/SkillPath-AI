import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Subscription } from 'rxjs';
import { ComplaintReview } from './complaint-review';
import { Complaint, ComplaintKind, ComplaintsApi, SupportSession, describeApiError } from './complaints-api';

type SupportView = 'report' | 'mine' | 'administration';


const COURSE_ID_PATTERN =
  /^(?!00000000-0000-0000-0000-000000000000$)[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

@Component({
  selector: 'app-support-page',
  imports: [DatePipe, ReactiveFormsModule, ComplaintReview],
  templateUrl: './support-page.html',
  styleUrl: './support-page.css',
})
export class SupportPage {
  private readonly api = inject(ComplaintsApi);
  private readonly destroyRef = inject(DestroyRef);
  private pendingList?: Subscription;
  private pendingSave?: Subscription;

  protected readonly pageSize = 20;
  protected readonly session = signal<SupportSession | null>(null);
  protected readonly view = signal<SupportView>('report');
  protected readonly records = signal<Complaint[]>([]);
  protected readonly created = signal<Complaint | null>(null);
  protected readonly signingIn = signal(false);
  protected readonly authMode = signal<'login' | 'register'>('login');
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly loginError = signal('');
  protected readonly listError = signal('');
  protected readonly formError = signal('');
  protected readonly offset = signal(0);
  protected readonly hasNext = signal(false);
  protected readonly filters = new FormGroup({
    status: new FormControl('', { nonNullable: true }),
    kind: new FormControl('', { nonNullable: true }),
    priority: new FormControl('', { nonNullable: true }),
  });
  private appliedFilters = this.filters.getRawValue();
  protected readonly credentials = new FormGroup({
    email: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.email, Validators.maxLength(254)] }),
    password: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(128)] }),
  });
  protected readonly complaintForm = new FormGroup({
    title: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/.*\S.*/), Validators.maxLength(120)] }),
    affectedFunctionality: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.pattern(/.*\S.*/), Validators.maxLength(120)],
    }),
    kind: new FormControl<ComplaintKind>('Queja', { nonNullable: true }),
    description: new FormControl('', { nonNullable: true, validators: [
      control => {
        const length = control.value.trim().length;
        return length < 10 || length > 1000 ? { descriptionLength: true } : null;
      },
    ] }),
    courseId: new FormControl('', { nonNullable: true, validators: [
      control => !control.value.trim() || COURSE_ID_PATTERN.test(control.value.trim()) ? null : { courseId: true },
    ] }),
  });

  protected setAuthMode(mode: 'login' | 'register'): void {
    if (this.signingIn()) return;
    this.authMode.set(mode);
    this.credentials.controls.password.reset();
    this.loginError.set('');
  }

  protected connect(): void {
    if (this.signingIn()) return;
    this.loginError.set('');

    const mode = this.authMode();
    const { email, password } = this.credentials.getRawValue();

    if (this.credentials.invalid) {
      this.credentials.markAllAsTouched();
      this.loginError.set('Completa el correo y la contraseña.');
      return;
    }

    if (mode === 'register' && password.length < 12) {
      this.loginError.set('Usa una contraseña de al menos 12 caracteres.');
      return;
    }

    this.signingIn.set(true);

    this.api.signIn(mode, { email: email.trim(), password })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: account => {
          this.signingIn.set(false);
          this.credentials.reset();
          this.session.set(account);
          const isAdmin = account.role === 'Administrador';
          this.view.set(isAdmin ? 'administration' : 'report');
          if (isAdmin) this.loadPage(0);
        },
        error: error => {
          this.signingIn.set(false);
          if (error instanceof HttpErrorResponse && error.status === 401) {
            this.loginError.set('El correo o la contraseña no son válidos. Puedes crear una cuenta si aún no tienes una.');
          } else if (error instanceof HttpErrorResponse && error.status === 409) {
            this.loginError.set('Ya existe una cuenta con ese correo. Selecciona Iniciar sesión.');
          } else {
            this.loginError.set(describeApiError(error));
          }
        },
      });
  }

  protected disconnect(): void {
    this.pendingList?.unsubscribe();
    this.pendingSave?.unsubscribe();
    this.session.set(null);
    this.authMode.set('login');
    this.records.set([]);
    this.created.set(null);
    this.saving.set(false);
    this.loading.set(false);
    this.hasNext.set(false);
    this.offset.set(0);
    this.loginError.set('');
    this.listError.set('');
    this.formError.set('');
    this.complaintForm.reset();
  }

  protected show(view: SupportView): void {
    const session = this.session();
    if (!session || (view === 'administration') !== (session.role === 'Administrador')) return;

    this.view.set(view);
    this.pendingList?.unsubscribe();
    this.loading.set(false);
    this.listError.set('');
    if (view !== 'report') {
      this.records.set([]);
      this.hasNext.set(false);
      this.offset.set(0);
      this.loadPage(0);
    }
  }

  protected applyFilters(): void {
    this.appliedFilters = this.filters.getRawValue();
    this.loadPage(0);
  }

  protected loadPage(offset: number): void {
    const session = this.session();
    if (!session || this.view() === 'report') return;

    this.pendingList?.unsubscribe();
    this.listError.set('');
    this.loading.set(true);
    this.pendingList = this.api.list(session.accessToken, this.view() === 'administration', offset, this.pageSize + 1, this.appliedFilters)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: complaints => {
          this.storePage(complaints, offset);
          this.loading.set(false);
        },
        error: error => {
          this.loading.set(false);
          this.listError.set(describeApiError(error));
        },
      });
  }

  protected submitComplaint(): void {
    const session = this.session();
    if (!session || session.role === 'Administrador' || this.saving()) return;

    this.created.set(null);
    this.formError.set('');
    if (this.complaintForm.invalid) {
      this.complaintForm.markAllAsTouched();
      this.formError.set('Revisa los campos señalados antes de enviar la solicitud.');
      return;
    }

    const { kind, title, description, affectedFunctionality, courseId } = this.complaintForm.getRawValue();
    this.saving.set(true);
    this.pendingSave = this.api.create(session.accessToken, {
      kind,
      title: title.trim(),
      description: description.trim(),
      affectedFunctionality: affectedFunctionality.trim(),
      courseId: courseId.trim() || null,
    }).pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: complaint => {
          this.complaintForm.reset();
          this.created.set(complaint);
          this.saving.set(false);
          if (this.view() === 'mine') this.loadPage(0);
        },
        error: error => {
          this.saving.set(false);
          this.formError.set(describeApiError(error));
        },
      });
  }

  protected onStatusChanged(id: string, status: string, courseId?: string | null): void {
    this.records.update(records => records.map(item => item.id === id
      ? { ...item, status, courseId: courseId === undefined ? item.courseId : courseId } : item));
    if (this.appliedFilters.status || this.appliedFilters.priority) this.loadPage(0);
  }

  private storePage(complaints: Complaint[], offset: number): void {
    this.records.set(complaints.slice(0, this.pageSize));
    this.hasNext.set(complaints.length > this.pageSize);
    this.offset.set(offset);
  }
}
