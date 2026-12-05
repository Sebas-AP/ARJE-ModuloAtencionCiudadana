/**
 * Definiciones de Tipos y DTOs para ARJE Administrador
 * Alineados al 100% con los modelos y controladores .NET de Sistema/API
 */

// Enums del sistema
//
// shortcut: usamos el patrón "objeto const + alias de tipo" en vez de `enum` porque
// `node --test` ejecuta estos .ts directamente con el type-stripping nativo de Node,
// que no soporta la sintaxis `enum` (ver https://nodejs.org/api/typescript.html).
// El valor/nombre/uso (`TipoProblema.Fuga`, `tipo: TipoProblema`) es idéntico a un enum;
// solo se pierde el mapeo inverso numérico automático (ver TIPO_PROBLEMA_LABELS más abajo
// para el único caso del código que lo necesitaba).
export const TipoProblema = {
  Fuga: 1,
  FaltaAbastecimiento: 2,
  InstalacionRota: 3,
  UsoIndebido: 4,
  Otro: 5,
} as const;
export type TipoProblema = (typeof TipoProblema)[keyof typeof TipoProblema];

export const TIPO_PROBLEMA_LABELS: Record<TipoProblema, string> = {
  [TipoProblema.Fuga]: 'Fuga',
  [TipoProblema.FaltaAbastecimiento]: 'FaltaAbastecimiento',
  [TipoProblema.InstalacionRota]: 'InstalacionRota',
  [TipoProblema.UsoIndebido]: 'UsoIndebido',
  [TipoProblema.Otro]: 'Otro',
};

export const EstatusReporte = {
  Nuevo: 1,
  Asignado: 2,
  LevantandoInformacion: 3,
  EnProceso: 4,
  Completado: 5,
  EnSupervision: 6,
  Cerrado: 7,
} as const;
export type EstatusReporte = (typeof EstatusReporte)[keyof typeof EstatusReporte];

export const PrioridadReporte = {
  Baja: 1,
  Media: 2,
  Alta: 3,
  Critica: 4,
} as const;
export type PrioridadReporte = (typeof PrioridadReporte)[keyof typeof PrioridadReporte];

export type NivelPrioridad = 'Critica' | 'Alta' | 'Media' | 'Baja';

export const TipoEvidencia = {
  Inicial: 1,
  Resolucion: 2,
  Audio: 3,
} as const;
export type TipoEvidencia = (typeof TipoEvidencia)[keyof typeof TipoEvidencia];

export const EstatusCuadrilla = {
  Disponible: 1,
  Ocupada: 2,
  FueraServicio: 3,
} as const;
export type EstatusCuadrilla = (typeof EstatusCuadrilla)[keyof typeof EstatusCuadrilla];

export const Sector = {
  Norte: 1,
  Centro: 2,
  Sur: 3,
} as const;
export type Sector = (typeof Sector)[keyof typeof Sector];

export const SECTOR_LABELS: Record<Sector, string> = {
  [Sector.Norte]: 'Sector Norte',
  [Sector.Centro]: 'Sector Centro',
  [Sector.Sur]: 'Sector Sur',
};

export const RolUsuario = {
  Administrador: 1,
  Cuadrilla: 2,
} as const;
export type RolUsuario = (typeof RolUsuario)[keyof typeof RolUsuario];

// DTOs de Usuario y Autenticación
export interface UsuarioDTO {
  id: number;
  nombre: string;
  usuario: string;
  rol: RolUsuario | string;
  activo: boolean;
  correo?: string;
}

export interface LoginDTO {
  usuario: string;
  password: string;
}

export interface LoginResponseDTO {
  token: string;
  usuario: UsuarioDTO;
}

// DTOs de Evidencia
export interface EvidenciaDTO {
  id: number;
  tipo: TipoEvidencia;
  archivoUrl: string;
  transcripcion?: string | null;
  fechaCaptura: string;
}

// DTOs de Seguimiento de Ubicación
export interface SeguimientoUbicacionDTO {
  id: number;
  idCuadrilla: number;
  cuadrillaNombre?: string;
  latitud: number;
  longitud: number;
  fechaRegistro: string;
}

// DTOs de Cuadrilla
export interface CuadrillaDTO {
  id: number;
  nombre: string;
  integrantes?: any; // string o string[]
  usuarioApp: string;
  estatusDisponibilidad: EstatusCuadrilla;
  sector?: Sector;
  reportesActivosCount?: number;
  telefono?: string;
  vehiculo?: string;
  placas?: string;
  zona?: string;
  lider?: string;
  activo?: boolean;
  disponible?: boolean;
  especialidades?: string[];
  ultimaUbicacion?: {
    lat: number;
    lng: number;
    fecha: string;
  };
}

export interface CuadrillaCreacionDTO {
  nombre: string;
  integrantes?: string;
  usuarioApp: string;
  password: string;
  estatusDisponibilidad: EstatusCuadrilla;
  sector?: Sector;
  telefono?: string;
  vehiculo?: string;
}

export interface CuadrillaDisponibilidadDTO {
  estatusDisponibilidad: EstatusCuadrilla;
}

// DTOs de Reporte
export interface ReporteDTO {
  id: number;
  folio?: string; // FOL-2023-XX o REP-2026-XX
  tipoProblema: TipoProblema;
  tipoReporte?: string;
  categoria?: string | null; // Categoría producida por el Agente de Clasificación IA
  confianzaIA?: number | null;
  razonamientoIA?: string | null;
  prioridad?: NivelPrioridad | PrioridadReporte | string;
  scorePrioridad?: number | null;
  justificacionPrioridad?: string | null;
  descripcion: string;
  latitud: number;
  longitud: number;
  direccion?: string;
  fechaRecibido: string;
  fechaCreacion?: string; // Alias para compatibilidad de vistas
  estatus: EstatusReporte | any;
  tiempoEstimado?: number; // en minutos u horas
  tiempoEstimadoHoras?: number;
  tiempoEstimadoUnidad?: number | null; // 1 = Horas, 2 = Días
  fechaProgramada?: string | null;
  motivoEnProceso?: number | null;
  motivoEnProcesoDetalle?: string | null;
  motivoResolucion?: number | null;
  idCuadrillaAsignada?: number | null;
  cuadrillaAsignadaNombre?: string | null;
  sector?: Sector | null;
  idCuadrillaSupervisora?: number | null;
  cuadrillaSupervisora?: string | null;
  cuadrillaSupervisoraNombre?: string | null;
  fechaSupervision?: string;
  observacionesSupervision?: string;
  notasSupervision?: string;
  numeroContrato?: string | null;
  nombreCiudadano?: string | null;
  telefonoCiudadano?: string | null;
  correoCiudadano?: string | null;
  totalEvidencias: number;
  fechaResolucion?: string;
}

export interface ReporteDetalleDTO extends ReporteDTO {
  evidencias: EvidenciaDTO[];
  seguimientosUbicacion: SeguimientoUbicacionDTO[];
  comentariosResolucion?: string;
  fechaResolucion?: string;
}

export interface HistorialMotivoEnProcesoDTO {
  id: number;
  motivo: number;
  detalle?: string | null;
  fechaRegistro: string;
}

export interface ReporteCreacionDTO {
  tipoProblema: TipoProblema;
  categoria?: string;
  confianzaIA?: number;
  razonamientoIA?: string;
  prioridad?: PrioridadReporte | string;
  scorePrioridad?: number;
  justificacionPrioridad?: string;
  descripcion: string;
  latitud: number;
  longitud: number;
  numeroContrato?: string;
  nombreCiudadano?: string;
  telefonoCiudadano?: string;
}

export interface ActualizarCategoriaDTO {
  categoria: string;
  tipoProblema?: TipoProblema;
  razonamiento?: string;
}

export interface ActualizarPrioridadDTO {
  prioridad: PrioridadReporte | number;
  justificacion?: string;
}

export interface AsignarCuadrillaDTO {
  idCuadrilla: number;
  tiempoEstimado?: number;
  unidad?: number;
  fechaProgramada?: string;
  limpiarFechaProgramada?: boolean;
  IdCuadrilla?: number;
  TiempoEstimado?: number;
  FechaProgramada?: string;
  LimpiarFechaProgramada?: boolean;
}

export interface ProgramarSupervisionDTO {
  idCuadrillaSupervisora: number;
  fechaSupervision?: string;
  notasSupervision?: string;
  IdCuadrillaSupervisora?: number;
  FechaSupervision?: string;
  NotasSupervision?: string;
}

export interface LandingPageDTO {
  enProceso: ReporteDTO[];
  nuevos: ReporteDTO[];
}

// DTOs de Dashboard e Indicadores
export interface DashboardMetricsDTO {
  reportesTotales: number;
  reportesEnProceso: number;
  reportesPendientes: number;
  reportesResueltos: number;
  deltaHoy: number;
  deltaEnProceso: number;
  deltaPendientes: number;
  deltaResueltos: number;
  totalReportes?: number;
}

export interface GraficaMesDTO {
  mes: string;
  recibidos: number;
  resueltos: number;
}

export interface CategoriaCountDTO {
  categoria: string;
  tipoProblema: TipoProblema;
  total: number;
  porcentaje: number;
}

export interface CuadrillaRendimientoDTO {
  idCuadrilla: number;
  nombre: string;
  reportesAtendidos: number;
  tiempoPromedioMinutos: number;
}

export interface MotivoCountDTO {
  motivo: number;
  etiqueta: string;
  total: number;
  porcentaje: number;
}

export interface IndicadoresSnapshotDTO {
  periodo: 'mes' | 'semana' | 'dia';
  kpis: {
    reportesHoy: number;
    enProceso: number;
    pendientes: number;
    completados: number;
    efectividadPorcentaje: number;
  };
  reportesPorPeriodo: { etiqueta: string; recibidos: number; resueltos: number }[];
  estadoGeneral: { etiqueta: string; total: number }[];
  categorias: { etiqueta: string; total: number }[];
  cuadrillas: { nombre: string; reportesAtendidos: number }[];
  motivosProceso: { etiqueta: string; total: number }[];
  motivosResolucion: { etiqueta: string; total: number }[];
}

export interface SeccionExplicacionDTO {
  id: string;
  titulo: string;
  explicacion: string;
}

export interface ReporteIndicadoresIADTO {
  resumenEjecutivo: string;
  secciones: SeccionExplicacionDTO[];
  recomendaciones: string[];
  generadoConIA: boolean;
  fechaGeneracion: string;
}
