import React, { useState, useMemo, useRef, useEffect, useCallback } from 'react';
import { ArrowLeft, Plus, ChevronRight, Search, Eye, RotateCcw } from 'lucide-react';
import { CuadrillaDTO, ReporteDTO, EstatusCuadrilla, UsuarioDTO } from '../types';
import { StatusBadge } from '../components/StatusBadge';
import { PrioridadBadge } from '../components/PrioridadBadge';
import { MapView, type MapFocusTarget } from '../components/MapView';
import { UserBlobatar } from '../components/UserBlobatar';
import { useUbicacionesCuadrillas } from '../hooks/useUbicacionesCuadrillas';
import { toCrewMapPositions } from '../services/ubicacionesModel';
import { useIsMobile } from '../hooks/useIsMobile';
import { groupCuadrillasBySector } from '../services/cuadrillasSectorModel';
import { reportesService } from '../services/reportesService';
import { formatAtencionResumen } from '../utils/atencion';
import { ESTADO_GRUPO_OPTIONS } from '../utils/reporteFiltros';

interface CuadrillasScreenProps {
  cuadrillas: CuadrillaDTO[];
  reportes: ReporteDTO[];
  onOpenNuevaCuadrillaModal: () => void;
  onToggleDisponibilidad: (cuadrillaId: number) => void;
  onViewReportesDeCuadrilla: (cuadrillaNombre: string) => void;
  onSelectReporte: (id: number) => void;
  currentUser: UsuarioDTO | null;
}

export const CuadrillasScreen: React.FC<CuadrillasScreenProps> = ({
  cuadrillas,
  reportes,
  onOpenNuevaCuadrillaModal,
  onToggleDisponibilidad,
  onViewReportesDeCuadrilla,
  onSelectReporte,
  currentUser,
}) => {
  const puedeOperar = currentUser?.rol !== 'Supervisor';
  const isSupervisor = currentUser?.rol === 'Supervisor';
  const [selectedCuadrilla, setSelectedCuadrilla] = useState<CuadrillaDTO | null>(null);
  const [focusTarget, setFocusTarget] = useState<MapFocusTarget | undefined>();
  const focusRequestId = useRef(0);
  const { posiciones } = useUbicacionesCuadrillas(selectedCuadrilla !== null);
  const crewPositions = useMemo(
    () => selectedCuadrilla
      ? toCrewMapPositions(posiciones).filter((crew) => crew.idCuadrilla === selectedCuadrilla.id)
      : [],
    [posiciones, selectedCuadrilla],
  );

  // Supervisor: reportes de cuadrilla con filtros/paginación backend
  const [crewReportes, setCrewReportes] = useState<ReporteDTO[]>([]);
  const [crewTotal, setCrewTotal] = useState(0);
  const [crewPage, setCrewPage] = useState(1);
  const [crewLoading, setCrewLoading] = useState(false);
  const [crewSearch, setCrewSearch] = useState('');
  const [crewEstado, setCrewEstado] = useState<string>('todos');
  const [crewPrioridad, setCrewPrioridad] = useState<string>('todas');
  const [crewCategoria, setCrewCategoria] = useState<string>('todas');
  const [crewOrden, setCrewOrden] = useState<'recientes' | 'prioridad' | 'fecha_asc'>('recientes');
  const crewPageSize = 10;

  const categoriasDisponibles = useMemo(() => {
    const set = new Set<string>();
    reportes.forEach((r) => {
      if (!r.categoria) return;
      if (selectedCuadrilla && r.idCuadrillaAsignada !== selectedCuadrilla.id) return;
      set.add(r.categoria);
    });
    return Array.from(set).sort((a, b) => a.localeCompare(b));
  }, [reportes, selectedCuadrilla]);

  const loadCrewReportes = useCallback(async () => {
    if (!selectedCuadrilla || !isSupervisor) return;
    setCrewLoading(true);
    try {
      const filtros: any = {
        pagina: crewPage,
        registrosPorPagina: crewPageSize,
        idCuadrillaAsignada: selectedCuadrilla.id,
        ordenarPor: crewOrden,
        ordenarPorPrioridad: crewOrden === 'prioridad',
      };
      if (crewSearch.trim()) filtros.busqueda = crewSearch.trim();
      if (crewEstado !== 'todos') filtros.estatusGrupo = crewEstado;
      if (crewPrioridad !== 'todas') filtros.prioridad = crewPrioridad;
      if (crewCategoria !== 'todas') filtros.categoria = crewCategoria;
      const res = await reportesService.getAll(filtros);
      setCrewReportes(res.data || []);
      setCrewTotal(res.total || 0);
    } catch {
      setCrewReportes([]);
      setCrewTotal(0);
    } finally {
      setCrewLoading(false);
    }
  }, [selectedCuadrilla, isSupervisor, crewPage, crewSearch, crewEstado, crewPrioridad, crewCategoria, crewOrden]);

  useEffect(() => { void loadCrewReportes(); }, [loadCrewReportes]);
  useEffect(() => { setCrewPage(1); }, [crewSearch, crewEstado, crewPrioridad, crewCategoria, crewOrden, selectedCuadrilla?.id]);

  const resetCrewFiltros = () => {
    setCrewSearch('');
    setCrewEstado('todos');
    setCrewPrioridad('todas');
    setCrewCategoria('todas');
    setCrewOrden('recientes');
  };
  const hasCrewFiltros =
    crewSearch.trim() !== '' ||
    crewEstado !== 'todos' ||
    crewPrioridad !== 'todas' ||
    crewCategoria !== 'todas' ||
    crewOrden !== 'recientes';

  const centrarCuadrilla = () => {
    const crew = crewPositions[0];
    if (!crew) return;
    focusRequestId.current += 1;
    setFocusTarget({ latitud: crew.lat, longitud: crew.lng, requestId: focusRequestId.current });
  };

  // Cuadrillas activas e inactivas según el diseño de Figma
  const cuadrillasActivas = cuadrillas.filter(
    (c) => c.activo !== false && c.estatusDisponibilidad !== EstatusCuadrilla.FueraServicio
  );
  const cuadrillasInactivas = cuadrillas.filter(
    (c) => c.activo === false || c.estatusDisponibilidad === EstatusCuadrilla.FueraServicio
  );
  const isMobile = useIsMobile();
  const sectorGroups = useMemo(() => groupCuadrillasBySector(cuadrillasActivas), [cuadrillasActivas]);

  // Si hay una cuadrilla seleccionada, mostrar la pantalla de detalle de Figma ("Cuadrilla 1")
  if (selectedCuadrilla) {
    const reportesDeCuadrilla = isSupervisor
      ? crewReportes
      : reportes.filter(
          (r) =>
            r.idCuadrillaAsignada === selectedCuadrilla.id ||
            r.cuadrillaAsignadaNombre === selectedCuadrilla.nombre
        );

    // Parsear miembros
    const miembros: { nombre: string; cargo: string }[] = (() => {
      if (Array.isArray(selectedCuadrilla.integrantes)) {
        return selectedCuadrilla.integrantes.map((n: string) => ({
          nombre: n,
          cargo: 'Técnico Operativo',
        }));
      }
      if (typeof selectedCuadrilla.integrantes === 'string') {
        return selectedCuadrilla.integrantes.split(',').map((n: string, i: number) => ({
          nombre: n.trim(),
          cargo: i === 0 ? 'Líder de Cuadrilla' : 'Técnico Especialista',
        }));
      }
      return [
        { nombre: selectedCuadrilla.lider || 'Juan Pérez López', cargo: 'Líder de Cuadrilla' },
        { nombre: 'Carlos Rivas Sánchez', cargo: 'Técnico Fontanero' },
        { nombre: 'Pedro Ruiz Méndez', cargo: 'Operador de Maquinaria' },
      ];
    })();

    return (
      <div
        style={{
          display: 'flex',
          flexDirection: 'column',
          gap: '24px',
          maxWidth: '1000px',
          margin: '0 auto',
          padding: '10px 0',
        }}
      >
        {/* Encabezado con Volver y Nombre */}
        <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: '16px' }}>
            <button
              onClick={() => setSelectedCuadrilla(null)}
              style={{
                background: 'none',
                border: 'none',
                cursor: 'pointer',
                display: 'flex',
                alignItems: 'center',
                gap: '6px',
                color: '#0057D9',
                fontWeight: 700,
                fontSize: '13.5px',
              }}
            >
              <ArrowLeft size={16} />
              <span>Volver a cuadrillas</span>
            </button>

            <h2
              style={{
                fontSize: '24px',
                fontWeight: 800,
                color: '#19244E',
                margin: 0,
              }}
            >
              {selectedCuadrilla.nombre}
            </h2>
          </div>

          {puedeOperar && (
            <button
              onClick={() => onToggleDisponibilidad(selectedCuadrilla.id)}
              style={{
                padding: '6px 14px',
                borderRadius: '6px',
                border: '1px solid #CBD5E1',
                backgroundColor: '#FFFFFF',
                color: selectedCuadrilla.estatusDisponibilidad === EstatusCuadrilla.Disponible ? '#F36B2E' : '#22C55E',
                fontWeight: 600,
                fontSize: '12.5px',
                cursor: 'pointer',
              }}
            >
              {selectedCuadrilla.estatusDisponibilidad === EstatusCuadrilla.Disponible ? 'Poner en mantenimiento' : 'Marcar disponible'}
            </button>
          )}
        </div>

        {/* 1. Reportes Asignados (Figma: chips con nombre y estado) */}
        <div>
          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: '12px', marginBottom: '12px', flexWrap: 'wrap' }}>
            <h3 style={{ fontSize: '16px', fontWeight: 700, color: '#19244E', margin: 0 }}>
              Reportes de la cuadrilla
            </h3>
            {isSupervisor && <span style={{ fontSize: '12px', color: '#64748B' }}>{crewTotal} reporte(s)</span>}
          </div>

          {isSupervisor && (
            <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap', marginBottom: '12px' }}>
              <div style={{ position: 'relative', flex: '1 1 220px' }}>
                <Search size={14} color="#64748B" style={{ position: 'absolute', left: 10, top: '50%', transform: 'translateY(-50%)' }} />
                <input
                  value={crewSearch}
                  onChange={(e) => setCrewSearch(e.target.value)}
                  placeholder="Buscar folio, descripción, dirección..."
                  style={{ width: '100%', padding: '8px 10px 8px 30px', borderRadius: 8, border: '1px solid #CBD5E1', fontSize: 13 }}
                />
              </div>
              <select value={crewEstado} onChange={(e) => setCrewEstado(e.target.value)} style={{ padding: '8px 10px', borderRadius: 8, border: '1px solid #CBD5E1', fontSize: 13 }}>
                <option value="todos">Estado (Todos)</option>
                {ESTADO_GRUPO_OPTIONS.filter((opcion) => opcion.value !== 'todos').map((opcion) => (
                  <option key={opcion.value} value={opcion.value}>{opcion.label}</option>
                ))}
              </select>
              <select value={crewPrioridad} onChange={(e) => setCrewPrioridad(e.target.value)} style={{ padding: '8px 10px', borderRadius: 8, border: '1px solid #CBD5E1', fontSize: 13 }}>
                <option value="todas">Prioridad (Todas)</option>
                <option value="critica">🔴 Crítica</option>
                <option value="alta">🟠 Alta</option>
                <option value="media">🟡 Media</option>
                <option value="baja">🟢 Baja</option>
              </select>
              <select value={crewCategoria} onChange={(e) => setCrewCategoria(e.target.value)} style={{ padding: '8px 10px', borderRadius: 8, border: '1px solid #CBD5E1', fontSize: 13, maxWidth: 190 }}>
                <option value="todas">Categoría (Todas)</option>
                {categoriasDisponibles.map((cat) => (
                  <option key={cat} value={cat}>{cat}</option>
                ))}
              </select>
              <select value={crewOrden} onChange={(e) => setCrewOrden(e.target.value as any)} style={{ padding: '8px 10px', borderRadius: 8, border: '1px solid #CBD5E1', fontSize: 13 }}>
                <option value="recientes">Más recientes</option>
                <option value="fecha_asc">Más antiguos</option>
                <option value="prioridad">Prioridad</option>
              </select>
              {hasCrewFiltros && (
                <button
                  type="button"
                  onClick={resetCrewFiltros}
                  style={{ display: 'inline-flex', alignItems: 'center', gap: 4, padding: '8px 10px', borderRadius: 8, border: '1px solid #CBD5E1', background: '#FFFFFF', color: '#0057D9', fontSize: 12, fontWeight: 600, cursor: 'pointer' }}
                >
                  <RotateCcw size={13} />
                  Limpiar
                </button>
              )}
            </div>
          )}

          <div style={{ display: 'flex', flexDirection: 'column', gap: '10px' }}>
            {crewLoading && isSupervisor ? (
              <div style={{ padding: '16px', backgroundColor: '#FFFFFF', borderRadius: '8px', border: '1px solid #E2E8F0', color: '#64748B', fontSize: '13px' }}>Cargando reportes...</div>
            ) : reportesDeCuadrilla.length === 0 ? (
              <div
                style={{
                  padding: '16px',
                  backgroundColor: '#FFFFFF',
                  borderRadius: '8px',
                  border: '1px solid #E2E8F0',
                  color: '#64748B',
                  fontSize: '13px',
                }}
              >
                {isSupervisor ? 'No hay reportes para esta cuadrilla con los filtros seleccionados.' : 'Esta cuadrilla no tiene reportes activos asignados actualmente.'}
              </div>
            ) : (
              reportesDeCuadrilla.map((rep) => {
                const resumenAtencion = formatAtencionResumen(rep);
                const detalle =
                  [rep.direccion, resumenAtencion === 'Sin programar' ? null : resumenAtencion]
                    .filter(Boolean)
                    .join(' · ') || 'Sin dirección de referencia';
                return (
                <div
                  key={rep.id}
                  onClick={() => onSelectReporte(rep.id)}
                  style={{
                    backgroundColor: '#FFFFFF',
                    borderRadius: '8px',
                    border: '1px solid #E2E8F0',
                    padding: '12px 18px',
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'space-between',
                    gap: '12px',
                    cursor: 'pointer',
                  }}
                >
                  <div style={{ display: 'flex', flexDirection: 'column', gap: '2px', minWidth: 0 }}>
                    <span style={{ fontSize: '14px', fontWeight: 600, color: '#19244E' }}>
                      {rep.folio || `#${rep.id}`} · {rep.categoria || rep.descripcion}
                    </span>
                    <span style={{ fontSize: '12px', color: '#64748B', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                      {detalle}
                    </span>
                  </div>
                  <div style={{ display: 'flex', alignItems: 'center', gap: '8px', flexShrink: 0 }}>
                    {isSupervisor && <PrioridadBadge prioridad={rep.prioridad} size="sm" />}
                    <StatusBadge estatus={rep.estatus} size="sm" />
                    <ChevronRight size={16} color="#94A3B8" />
                  </div>
                </div>
                );
              })
            )}
          </div>

          {isSupervisor && crewTotal > crewPageSize && (
            <div style={{ display: 'flex', justifyContent: 'flex-end', alignItems: 'center', gap: 8, marginTop: 12 }}>
              <button disabled={crewPage <= 1} onClick={() => setCrewPage((p) => Math.max(1, p - 1))} style={{ padding: '6px 10px', borderRadius: 6, border: '1px solid #CBD5E1', background: '#fff', cursor: crewPage <= 1 ? 'not-allowed' : 'pointer' }}>Anterior</button>
              <span style={{ fontSize: 12, color: '#64748B' }}>Página {crewPage} de {Math.max(1, Math.ceil(crewTotal / crewPageSize))}</span>
              <button disabled={crewPage >= Math.ceil(crewTotal / crewPageSize)} onClick={() => setCrewPage((p) => p + 1)} style={{ padding: '6px 10px', borderRadius: 6, border: '1px solid #CBD5E1', background: '#fff', cursor: crewPage >= Math.ceil(crewTotal / crewPageSize) ? 'not-allowed' : 'pointer' }}>Siguiente</button>
            </div>
          )}
        </div>

        {/* 2. Última Ubicación Registrada (Figma: Mapa) */}
        <div>
          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: '12px' }}>
            <h3
              style={{
                fontSize: '16px',
                fontWeight: 700,
                color: '#19244E',
                marginBottom: '12px',
              }}
            >
              Última ubicación registrada
            </h3>
            <button
              onClick={centrarCuadrilla}
              disabled={crewPositions.length === 0}
              style={{
                padding: '5px 10px', borderRadius: '6px',
                border: '1px solid #CBD5E1', backgroundColor: '#FFFFFF',
                color: crewPositions.length === 0 ? '#94A3B8' : '#0057D9',
                fontSize: '12px', fontWeight: 700,
                cursor: crewPositions.length === 0 ? 'not-allowed' : 'pointer',
                marginBottom: '12px',
              }}
            >
              Centrar cuadrilla
            </button>
          </div>

          <div
            style={{
              height: '240px',
              borderRadius: '10px',
              overflow: 'hidden',
              border: '1px solid #E2E8F0',
              boxShadow: '0 2px 6px rgba(0,0,0,0.06)',
            }}
          >
            <MapView
              cuadrillas={[selectedCuadrilla]}
              reportes={reportesDeCuadrilla}
              crewPositions={crewPositions}
              focusTarget={focusTarget}
              height="240px"
            />
          </div>
        </div>

        {/* 3. Miembros de la Cuadrilla (Figma: Tarjetas con Icono, Nombre Apellido, Cargo) */}
        <div>
          <h3
            style={{
              fontSize: '16px',
              fontWeight: 700,
              color: '#19244E',
              marginBottom: '12px',
            }}
          >
            Miembros de la cuadrilla
          </h3>

          <div
            style={{
              display: 'grid',
              gridTemplateColumns: 'repeat(auto-fill, minmax(220px, 1fr))',
              gap: '16px',
            }}
          >
            {miembros.map((m, idx) => (
              <div
                key={idx}
                style={{
                  backgroundColor: '#FFFFFF',
                  borderRadius: '8px',
                  border: '1px solid #E2E8F0',
                  padding: '16px',
                  display: 'flex',
                  alignItems: 'center',
                  gap: '12px',
                }}
              >
                <UserBlobatar
                  name={m.nombre}
                  size={42}
                  isOnline={true}
                  showBorder={true}
                />
                <div>
                  <div style={{ fontSize: '13.5px', fontWeight: 700, color: 'var(--color-dark-navy)' }}>
                    {m.nombre}
                  </div>
                  <div style={{ fontSize: '11.5px', color: 'var(--color-text-muted)', marginTop: '2px' }}>
                    {m.cargo}
                  </div>
                </div>
              </div>
            ))}
          </div>
        </div>
      </div>
    );
  }

  // Vista Principal de Cuadrillas de Figma: "Cuadrillas activas" y "Cuadrillas inactivas"
  return (
    <div
      style={{
        display: 'flex',
        flexDirection: 'column',
        gap: '32px',
        maxWidth: '1000px',
        margin: '0 auto',
        padding: '10px 0',
      }}
    >
      {/* Botón Superior para Registrar Nueva Cuadrilla */}
      {puedeOperar && (
        <div style={{ display: 'flex', justifyContent: 'flex-end' }}>
          <button
            onClick={onOpenNuevaCuadrillaModal}
            className="btn-primary"
            style={{
              padding: '9px 18px',
              fontSize: '13.5px',
              fontWeight: 700,
              display: 'flex',
              alignItems: 'center',
              gap: '8px',
              boxShadow: 'var(--shadow-orange)',
            }}
          >
            <Plus size={17} strokeWidth={2.5} />
            <span>Registrar cuadrilla</span>
          </button>
        </div>
      )}

      {/* Sección 1: Cuadrillas activas (Figma) */}
      <div>
        <h2
          style={{
            fontSize: '20px',
            fontWeight: 700,
            color: 'var(--color-dark-navy)',
            margin: '0 0 16px 0',
          }}
        >
          Cuadrillas activas
        </h2>

        <div
          style={{
            display: 'grid',
            gridTemplateColumns: isMobile ? '1fr' : 'repeat(auto-fit, minmax(260px, 1fr))',
            gap: '16px',
            alignItems: 'start',
          }}
        >
          {sectorGroups.length === 0 ? (
            <div style={{ padding: '20px', color: 'var(--color-text-muted)', backgroundColor: '#FFFFFF', borderRadius: '8px' }}>
              No hay cuadrillas activas registradas.
            </div>
          ) : (
            sectorGroups.map((grupo) => (
              <div key={grupo.titulo} style={{ backgroundColor: '#FFFFFF', borderRadius: '10px', border: '1px solid #CBD5E1', overflow: 'hidden' }}>
                <div style={{ padding: '10px 16px', backgroundColor: '#E8F0FE', borderBottom: '1px solid #CBD5E1', fontWeight: 700, fontSize: '14px', color: 'var(--color-royal-blue)' }}>
                  {grupo.titulo}
                </div>
                <div style={{ display: 'flex', flexDirection: 'column' }}>
                  {grupo.cuadrillas.map((cuad) => (
                    <button
                      key={cuad.id}
                      onClick={() => setSelectedCuadrilla(cuad)}
                      style={{
                        display: 'block', width: '100%', textAlign: 'left', padding: '12px 16px',
                        border: 'none', borderTop: '1px solid #F1F5F9', backgroundColor: 'transparent',
                        fontSize: '14px', fontWeight: 600, color: 'var(--color-dark-navy)', cursor: 'pointer',
                      }}
                    >
                      {cuad.nombre}
                    </button>
                  ))}
                </div>
              </div>
            ))
          )}
        </div>
      </div>

      {/* Sección 2: Cuadrillas inactivas (Figma) */}
      <div>
        <h2
          style={{
            fontSize: '20px',
            fontWeight: 700,
            color: 'var(--color-dark-navy)',
            margin: '0 0 16px 0',
          }}
        >
          Cuadrillas inactivas
        </h2>

        <div style={{ display: 'flex', flexDirection: 'column', gap: '12px' }}>
          {cuadrillasInactivas.length === 0 ? (
            <div
              style={{
                backgroundColor: '#FFFFFF',
                borderRadius: '10px',
                border: '1px solid #CBD5E1',
                padding: '14px 20px',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'space-between',
                color: 'var(--color-text-muted)',
                fontSize: '14px',
              }}
            >
              <span>Cuadrilla 6</span>
              <button
                style={{
                  width: '38px',
                  height: '38px',
                  background: 'var(--gradient-electric)',
                  color: '#FFFFFF',
                  border: 'none',
                  borderRadius: '8px',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  cursor: 'pointer',
                  opacity: 0.6,
                }}
              >
                <Eye size={18} color="#FFFFFF" strokeWidth={2.2} />
              </button>
            </div>
          ) : (
            cuadrillasInactivas.map((cuad) => (
              <div
                key={cuad.id}
                style={{
                  backgroundColor: '#FFFFFF',
                  borderRadius: '10px',
                  border: '1px solid #CBD5E1',
                  padding: '14px 20px',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'space-between',
                }}
              >
                <span
                  style={{
                    fontSize: '15px',
                    fontWeight: 600,
                    color: '#64748B',
                  }}
                >
                  {cuad.nombre}
                </span>

                <button
                  onClick={() => setSelectedCuadrilla(cuad)}
                  title={`Ver detalle de ${cuad.nombre}`}
                  style={{
                    width: '38px',
                    height: '38px',
                    background: 'var(--gradient-electric)',
                    color: '#FFFFFF',
                    border: 'none',
                    borderRadius: '8px',
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'center',
                    cursor: 'pointer',
                    boxShadow: '0 2px 6px rgba(0, 87, 217, 0.28)',
                    transition: 'all 0.18s ease',
                  }}
                  onMouseEnter={(e) => {
                    e.currentTarget.style.transform = 'translateY(-1px)';
                    e.currentTarget.style.boxShadow = '0 4px 10px rgba(0, 87, 217, 0.4)';
                  }}
                  onMouseLeave={(e) => {
                    e.currentTarget.style.transform = 'translateY(0)';
                    e.currentTarget.style.boxShadow = '0 2px 6px rgba(0, 87, 217, 0.28)';
                  }}
                >
                  <Eye size={18} color="#FFFFFF" strokeWidth={2.2} />
                </button>
              </div>
            ))
          )}
        </div>
      </div>
    </div>
  );
};
