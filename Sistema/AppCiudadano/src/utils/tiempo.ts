// UnidadTiempoEstimado del backend: 1 = Horas, 2 = Dias.
export function formatTiempoEstimado(valor?: number | null, unidad?: number | null): string {
  if (valor == null) return '';
  const sufijo = unidad === 2 ? 'd' : 'h';
  return `${valor} ${sufijo}`;
}
