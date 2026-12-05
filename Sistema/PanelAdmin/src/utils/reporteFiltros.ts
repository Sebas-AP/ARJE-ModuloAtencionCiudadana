import { EstatusReporte, ReporteDTO } from '../types';

// Grupos de estado usados por el filtro "Estado" de Reportes y por la vista
// de reportes de cuadrilla del supervisor. El backend acepta estos mismos
// valores en el parámetro `estatusGrupo`.
export type EstadoGrupo = 'pendiente' | 'en proceso' | 'resuelto';

export const ESTADO_GRUPO_OPTIONS: { value: 'todos' | EstadoGrupo; label: string }[] = [
  { value: 'todos', label: 'Estado' },
  { value: 'pendiente', label: 'Pendiente' },
  { value: 'en proceso', label: 'En proceso' },
  { value: 'resuelto', label: 'Resuelto' },
];

export function estadoGrupoCoincide(estatus: ReporteDTO['estatus'], grupo: string): boolean {
  if (grupo === 'todos') return true;
  if (grupo === 'pendiente') return estatus === EstatusReporte.Nuevo;
  if (grupo === 'en proceso') {
    return (
      estatus === EstatusReporte.Asignado ||
      estatus === EstatusReporte.LevantandoInformacion ||
      estatus === EstatusReporte.EnProceso
    );
  }
  if (grupo === 'resuelto') {
    return (
      estatus === EstatusReporte.Completado ||
      estatus === EstatusReporte.EnSupervision ||
      estatus === EstatusReporte.Cerrado
    );
  }
  return true;
}

export function prioridadCoincide(prioridad: ReporteDTO['prioridad'], filtro: string): boolean {
  if (filtro === 'todas') return true;
  const valor = String(prioridad || '').toLowerCase();
  if (filtro === 'critica') return valor.includes('crit') || valor.includes('crít') || valor === '4';
  if (filtro === 'alta') return valor.includes('alt') || valor === '3';
  if (filtro === 'media') return valor.includes('med') || valor === '2';
  if (filtro === 'baja') return valor.includes('baj') || valor === '1';
  return true;
}

export function pesoPrioridad(prioridad: ReporteDTO['prioridad']): number {
  if (!prioridad) return 2;
  const texto = String(prioridad);
  if (texto === '4') return 4;
  if (texto === '3') return 3;
  if (texto === '2') return 2;
  if (texto === '1') return 1;
  const valor = texto.toLowerCase();
  if (valor.includes('crit') || valor.includes('crít')) return 4;
  if (valor.includes('alt')) return 3;
  if (valor.includes('med')) return 2;
  if (valor.includes('baj')) return 1;
  return 2;
}

export function ordenarReportes(
  reportes: ReporteDTO[],
  orden: 'recientes' | 'prioridad' | 'fecha_asc',
): ReporteDTO[] {
  const fecha = (reporte: ReporteDTO) =>
    new Date(reporte.fechaCreacion || reporte.fechaRecibido || 0).getTime();

  return [...reportes].sort((a, b) => {
    if (orden === 'prioridad') {
      const diferencia = pesoPrioridad(b.prioridad) - pesoPrioridad(a.prioridad);
      if (diferencia !== 0) return diferencia;
      return fecha(b) - fecha(a);
    }
    return orden === 'fecha_asc' ? fecha(a) - fecha(b) : fecha(b) - fecha(a);
  });
}
