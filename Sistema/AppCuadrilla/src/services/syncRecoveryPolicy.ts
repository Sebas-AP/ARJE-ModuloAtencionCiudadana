type OperationForRecovery = {
  id: string;
  kind: 'location' | 'status' | 'estimate' | 'resolutionComment' | 'inProcessReason' | 'supervisionResult' | 'evidence' | 'evidenceAudio' | 'availability';
  reportId?: number;
  terminal: boolean;
  lastError?: string;
};

export type TerminalOperationDetail = {
  id: string;
  description: string;
  error: string;
};

function descriptionFor(operation: OperationForRecovery): string {
  switch (operation.kind) {
    case 'location': return `Ubicación del reporte #${operation.reportId}`;
    case 'status': return `Cambio de estado del reporte #${operation.reportId}`;
    case 'estimate': return `Tiempo estimado del reporte #${operation.reportId}`;
    case 'resolutionComment': return `Comentario de resolución del reporte #${operation.reportId}`;
    case 'inProcessReason': return `Motivo en proceso del reporte #${operation.reportId}`;
    case 'supervisionResult': return `Resultado de supervisión del reporte #${operation.reportId}`;
    case 'evidence': return `Evidencia del reporte #${operation.reportId}`;
    case 'evidenceAudio': return `Nota de audio del reporte #${operation.reportId}`;
    case 'availability': return 'Cambio de disponibilidad';
  }
}

function friendlyError(lastError?: string): string {
  if (lastError && /^API Error 403\b/.test(lastError)) {
    return 'No tienes permiso para realizar esta operación.';
  }
  return lastError || 'El servidor rechazó esta operación. Descártala antes de registrar un nuevo cambio.';
}

export function getTerminalOperationDetails(operations: readonly OperationForRecovery[]): TerminalOperationDetail[] {
  return operations
    .filter((operation) => operation.terminal)
    .map((operation) => ({
      id: operation.id,
      description: descriptionFor(operation),
      error: friendlyError(operation.lastError),
    }));
}

export function getRecoverableOperationCount(operations: readonly OperationForRecovery[]): number {
  return operations.filter((operation) => !operation.terminal).length;
}

/** Only an expired session (401) should prompt a re-login; a 403 is a permission denial, not an auth problem. */
export function requiresReauthentication(operations: readonly Pick<OperationForRecovery, 'lastError'>[]): boolean {
  return operations.some((operation) => /^API Error 401\b/.test(operation.lastError ?? ''));
}
