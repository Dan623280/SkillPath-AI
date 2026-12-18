import { HttpClient, HttpErrorResponse, HttpHeaders, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

export type ComplaintKind = 'Queja' | 'Reclamo';
export type SupportRole = 'Alumno' | 'Profesor' | 'Administrador';
export type AttentionStatus = 'En atención' | 'Resuelta';

export interface SupportSession {
  accessToken: string;
  expiresAt: string;
  email: string;
  role: SupportRole;
}

export interface AccountCredentials {
  email: string;
  password: string;
}

export interface ComplaintDraft {
  kind: ComplaintKind;
  title: string;
  description: string;
  affectedFunctionality: string;
  courseId: string | null;
}

export interface Complaint extends Omit<ComplaintDraft, 'title' | 'affectedFunctionality'> {
  title: string | null;
  affectedFunctionality: string | null;
  id: string;
  status: string;
  createdAt: string;
  reporterUserId: string | null;
}

export interface ComplaintFilter {
  status: string;
  kind: string;
  priority: string;
}

export type ProposalDecision = 'Aprobada' | 'Rechazada' | 'Revisión humana';
export const detachCourseOperation = 'desvincular-curso-incidencia';

export interface RepairCompletion {
  complaintStatus: string;
  courseId: string | null;
}

export interface RepairExecution {
  id: string;
  status: string;
  operation: string | null;
  executedByUserId: string | null;
  beforeState: string | null;
  afterState: string | null;
  verification: string | null;
  startedAt: string;
  completedAt: string | null;
}

export interface RepairProposal {
  id: string;
  diagnosis: string;
  proposal: string | null;
  scope: string | null;
  risk: string;
  evidence: string;
  status: string;
  version: number;
  createdAt: string;
}

export interface RepairProposalReview {
  proposal: RepairProposal;
  decision: {
    administratorUserId: string;
    decision: ProposalDecision;
    reason: string | null;
    createdAt: string;
    operation: string | null;
    targetCourseId: string | null;
  } | null;
  execution: RepairExecution | null;
}

export interface ComplaintHistoryEntry {
  eventType: string;
  createdAt: string;
  details: string | null;
  actorUserId: string | null;
}

@Injectable({ providedIn: 'root' })
export class ComplaintsApi {
  private readonly http = inject(HttpClient);

  signIn(mode: 'login' | 'register', credentials: AccountCredentials) {
    return this.http.post<SupportSession>('/api/local-auth/' + mode, credentials);
  }

  create(token: string, draft: ComplaintDraft) {
    return this.http.post<Complaint>('/api/complaints', draft, {
      headers: this.authorize(token),
    });
  }

  list(token: string, administration: boolean, offset: number, limit: number, filter?: ComplaintFilter) {
    const url = administration ? '/api/complaints' : '/api/complaints/me';
    let params = new HttpParams().set('offset', offset).set('limit', limit);
    if (administration && filter) {
      for (const [key, value] of Object.entries(filter)) {
        if (value) params = params.set(key, value);
      }
    }

    return this.http.get<Complaint[]>(url, {
      headers: this.authorize(token),
      params,
    });
  }

  classify(token: string, id: string, classification: { module: string; priority: string }) {
    return this.http.post('/api/complaints/' + id + '/classifications', classification, {
      headers: this.authorize(token),
    });
  }

  changeStatus(token: string, id: string, status: AttentionStatus, resolution?: string) {
    return this.http.patch<Complaint>('/api/complaints/' + id + '/status', { status, resolution }, {
      headers: this.authorize(token),
    });
  }

  listProposals(token: string, id: string) {
    return this.http.get<RepairProposalReview[]>('/api/complaints/' + id + '/proposals', {
      headers: this.authorize(token),
    });
  }

  generateProposal(token: string, id: string) {
    return this.http.post<RepairProposal>('/api/complaints/' + id + '/proposals', null, {
      headers: this.authorize(token),
    });
  }

  decideProposal(token: string, id: string, proposalId: string, decision: ProposalDecision, reason: string, targetCourseId: string | null) {
    return this.http.post<RepairProposalReview>('/api/complaints/' + id + '/proposals/' + proposalId + '/decision',
      { decision, reason, operation: targetCourseId ? detachCourseOperation : null, targetCourseId },
      { headers: this.authorize(token) });
  }

  executeRepair(token: string, id: string, proposalId: string, resolutionContext: string) {
    return this.http.post<RepairCompletion & { execution: RepairExecution }>(
      '/api/complaints/' + id + '/proposals/' + proposalId + '/execution', { resolutionContext }, {
        headers: this.authorize(token),
      });
  }

  history(token: string, id: string) {
    return this.http.get<ComplaintHistoryEntry[]>('/api/complaints/' + id + '/history', {
      headers: this.authorize(token),
    });
  }

  private authorize(token: string): HttpHeaders {
    return new HttpHeaders({ Authorization: 'Bearer ' + token });
  }
}

export function describeApiError(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) {
    return 'Ocurrió un error inesperado. Intenta de nuevo.';
  }

  switch (error.status) {
    case 0:
    case 502:
    case 503:
    case 504:
      return 'No hay conexión con la API. Comprueba que ComplaintsAPI esté en ejecución.';
    case 401:
      return 'Tu sesión venció. Vuelve a iniciar sesión.';
    case 409:
      return 'El estado de la incidencia cambió. Actualiza la bandeja.';
    case 429:
      return 'Demasiados intentos. Espera un minuto antes de volver a probar.';
    case 403:
      return 'La cuenta conectada no tiene permiso para realizar esta acción.';
    case 400: {
      const errors = error.error?.errors as Record<string, string[]> | undefined;
      return (errors && Object.values(errors).flat()[0]) || 'Revisa los datos de la solicitud.';
    }
    default:
      return 'La API no pudo completar la solicitud. Intenta de nuevo.';
  }
}
