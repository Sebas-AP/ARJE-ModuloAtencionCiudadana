import { type CuadrillaDTO, Sector, SECTOR_LABELS } from '../types/index.ts';

export interface SectorGroup {
  sector: Sector | null;
  titulo: string;
  cuadrillas: CuadrillaDTO[];
}

const ORDEN: (Sector | null)[] = [Sector.Norte, Sector.Centro, Sector.Sur, null];

export function groupCuadrillasBySector(cuadrillas: CuadrillaDTO[]): SectorGroup[] {
  return ORDEN.map((sector) => ({
    sector,
    titulo: sector !== null ? SECTOR_LABELS[sector] : 'Sin sector asignado',
    cuadrillas: cuadrillas.filter((c) => (c.sector ?? null) === sector),
  })).filter((grupo) => grupo.cuadrillas.length > 0);
}
