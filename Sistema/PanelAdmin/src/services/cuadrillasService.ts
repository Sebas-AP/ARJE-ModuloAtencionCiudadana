import { apiClient, USE_MOCK_DATA } from './api';
import { CuadrillaDTO, CuadrillaCreacionDTO, EstatusCuadrilla } from '../types';
import type { UltimaUbicacionCuadrilla } from '../types/ubicaciones';
import { INITIAL_CUADRILLAS } from './mockData';

let localCuadrillas: CuadrillaDTO[] = (() => {
  const saved = localStorage.getItem('arje_local_cuadrillas');
  if (saved) {
    try {
      return JSON.parse(saved);
    } catch {
      // fallback
    }
  }
  return [...INITIAL_CUADRILLAS];
})();

function persistLocalCuadrillas() {
  localStorage.setItem('arje_local_cuadrillas', JSON.stringify(localCuadrillas));
}

export const cuadrillasService = {
  /**
   * Obtener todas las cuadrillas
   */
  async getAll(): Promise<CuadrillaDTO[]> {
    if (USE_MOCK_DATA) {
      await new Promise((r) => setTimeout(r, 100));
      return [...localCuadrillas];
    }

    return apiClient<CuadrillaDTO[]>('/cuadrillas?registrosPorPagina=100');
  },

  /**
   * Obtener la última posición conocida de todas las cuadrillas en una sola solicitud.
   */
  async getUltimasUbicaciones(signal?: AbortSignal): Promise<UltimaUbicacionCuadrilla[]> {
    if (USE_MOCK_DATA) {
      await new Promise((r) => setTimeout(r, 50));
      return localCuadrillas.map((cuadrilla) => ({
        idCuadrilla: cuadrilla.id,
        cuadrillaNombre: cuadrilla.nombre,
        posicion: null,
      }));
    }

    const ubicaciones = await apiClient<UltimaUbicacionCuadrilla[]>(
      '/cuadrillas/ubicaciones/ultimas',
      { signal },
    );
    return Array.isArray(ubicaciones) ? ubicaciones : [];
  },

  /**
   * Obtener cuadrilla por ID
   */
  async getById(id: number): Promise<CuadrillaDTO> {
    if (USE_MOCK_DATA) {
      const c = localCuadrillas.find((x) => x.id === id);
      if (!c) throw new Error(`Cuadrilla ${id} no encontrada`);
      return c;
    }

    return apiClient<CuadrillaDTO>(`/cuadrillas/${id}`);
  },

  /**
   * Registrar nueva cuadrilla (RF-10)
   */
  async create(dto: CuadrillaCreacionDTO & { telefonoContacto?: string; vehiculo?: string }): Promise<CuadrillaDTO> {
    if (USE_MOCK_DATA) {
      const newId = Math.max(...localCuadrillas.map((c) => c.id), 0) + 1;
      const nueva: CuadrillaDTO = {
        id: newId,
        nombre: dto.nombre,
        integrantes: dto.integrantes || 'Personal asignado',
        usuarioApp: dto.usuarioApp,
        estatusDisponibilidad: dto.estatusDisponibilidad || EstatusCuadrilla.Disponible,
        reportesActivosCount: 0,
        telefonoContacto: dto.telefonoContacto || '449-000-0000',
        vehiculo: dto.vehiculo || 'Camioneta Utilitaria',
        sector: dto.sector,
      };
      localCuadrillas.push(nueva);
      persistLocalCuadrillas();
      return nueva;
    }

    return await apiClient<CuadrillaDTO>('/cuadrillas', {
      method: 'POST',
      body: JSON.stringify(dto),
    });
  },

  /**
   * Actualizar estatus de disponibilidad
   */
  async updateDisponibilidad(id: number, estatus: EstatusCuadrilla): Promise<void> {
    const c = localCuadrillas.find((x) => x.id === id);
    if (c) {
      c.estatusDisponibilidad = estatus;
      persistLocalCuadrillas();
    }

    if (!USE_MOCK_DATA) {
      await apiClient(`/cuadrillas/${id}/disponibilidad`, {
        method: 'PUT',
        body: JSON.stringify({ estatusDisponibilidad: estatus }),
      });
    }
  },

  /**
   * Alias de compatibilidad para actualización de disponibilidad
   */
  async actualizarDisponibilidad(id: number, estatus: EstatusCuadrilla): Promise<CuadrillaDTO> {
    await this.updateDisponibilidad(id, estatus);
    return this.getById(id);
  },

  /**
   * Eliminar cuadrilla
   */
  async delete(id: number): Promise<void> {
    localCuadrillas = localCuadrillas.filter((c) => c.id !== id);
    persistLocalCuadrillas();

    if (!USE_MOCK_DATA) {
      await apiClient(`/cuadrillas/${id}`, { method: 'DELETE' });
    }
  },
};
