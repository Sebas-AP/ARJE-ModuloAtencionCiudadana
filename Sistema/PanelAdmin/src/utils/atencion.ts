import type { ReporteDTO } from '../types';

export const formatFechaAtencion = (value?: string | null): string | null => {
  if (!value) return null;
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return null;
  return date.toLocaleDateString('es-MX', {
    day: '2-digit',
    month: 'short',
    year: 'numeric',
  });
};

// Valor para <input type="date"> usando la fecha local del navegador, no UTC.
export const toLocalDateInput = (value?: string | null): string => {
  const date = value ? new Date(value) : new Date();
  if (Number.isNaN(date.getTime())) return '';
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
};

// Convierte el día elegido (hora local de operación) al instante UTC que guarda la API.
export const fechaAtencionIso = (dia: string): string => new Date(`${dia}T09:00:00`).toISOString();

export const formatTiempoAtencion = (
  valor?: number | null,
  unidad?: number | null,
): string | null => {
  if (valor == null) return null;
  return `${valor} ${unidad === 2 ? 'días' : 'horas'}`;
};

type ReporteAtencion = Pick<
  ReporteDTO,
  'fechaProgramada' | 'tiempoEstimado' | 'tiempoEstimadoUnidad'
>;

export const formatAtencionResumen = (reporte: ReporteAtencion): string => {
  const partes: string[] = [];
  const fecha = formatFechaAtencion(reporte.fechaProgramada);
  const tiempo = formatTiempoAtencion(reporte.tiempoEstimado, reporte.tiempoEstimadoUnidad);
  if (fecha) partes.push(`Fecha: ${fecha}`);
  if (tiempo) partes.push(`Tiempo: ${tiempo}`);
  return partes.join(' · ') || 'Sin programar';
};
