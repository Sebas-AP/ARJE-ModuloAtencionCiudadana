import React, { useEffect, useState } from 'react';
import { History } from 'lucide-react';
import { HistorialMotivoEnProcesoDTO } from '../types';
import { reportesService } from '../services/reportesService';
import { MOTIVO_EN_PROCESO_LABELS } from '../services/indicadoresService';

interface HistorialMotivoProcesoProps {
  reporteId: number;
  motivoActual?: number | null;
  detalleActual?: string | null;
}

// El motivo lo actualiza la cuadrilla desde su app. El panel de supervisor es de
// solo lectura, así que refrescamos el historial periódicamente y al volver a la
// pestaña para que no se quede con datos viejos.
const REFRESCO_MS = 30_000;

export const HistorialMotivoProceso: React.FC<HistorialMotivoProcesoProps> = ({
  reporteId,
  motivoActual,
  detalleActual,
}) => {
  const [historial, setHistorial] = useState<HistorialMotivoEnProcesoDTO[]>([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let mounted = true;
    setLoading(true);

    const cargar = async () => {
      try {
        const data = await reportesService.getHistorialMotivoProceso(reporteId);
        if (mounted) setHistorial(data);
      } catch {
        // Si falla un refresco conservamos el último historial bueno en pantalla.
      } finally {
        if (mounted) setLoading(false);
      }
    };

    void cargar();
    const interval = window.setInterval(() => { void cargar(); }, REFRESCO_MS);
    const alVolverALaPestana = () => { void cargar(); };
    window.addEventListener('focus', alVolverALaPestana);
    document.addEventListener('visibilitychange', alVolverALaPestana);

    return () => {
      mounted = false;
      window.clearInterval(interval);
      window.removeEventListener('focus', alVolverALaPestana);
      document.removeEventListener('visibilitychange', alVolverALaPestana);
    };
  }, [reporteId, motivoActual, detalleActual]);

  // El historial es la fuente más fresca del motivo: se refresca cada 30 s,
  // mientras que el reporte del listado puede tardar hasta 60 s en actualizarse.
  const ultimoRegistro = historial.length > 0 ? historial[historial.length - 1] : null;
  const motivoVigente = ultimoRegistro?.motivo ?? motivoActual ?? null;
  const detalleVigente = ultimoRegistro ? ultimoRegistro.detalle : detalleActual;

  const tieneMotivoActual = motivoVigente != null;
  if (loading && historial.length === 0 && !tieneMotivoActual) return null;
  if (!tieneMotivoActual && historial.length === 0) return null;

  const etiquetaActual = tieneMotivoActual
    ? MOTIVO_EN_PROCESO_LABELS[motivoVigente] ?? `Motivo ${motivoVigente}`
    : null;

  return (
    <div
      style={{
        backgroundColor: '#FFFFFF',
        padding: '16px 20px',
        borderRadius: '8px',
        border: '1px solid #E2E8F0',
        boxShadow: '0 1px 3px rgba(0,0,0,0.03)',
      }}
    >
      <div style={{ display: 'flex', alignItems: 'center', gap: '6px', fontSize: '12px', fontWeight: 700, color: '#64748B', marginBottom: '10px', textTransform: 'uppercase' }}>
        <History size={14} color="#64748B" />
        <span>Historial de motivos en proceso (auditoría)</span>
      </div>
      <div style={{ display: 'flex', flexDirection: 'column', gap: '10px' }}>
        {tieneMotivoActual && (
          <div style={{ display: 'flex', gap: '10px', fontSize: '13px', color: '#334155' }}>
            <span style={{ color: '#94A3B8', minWidth: '125px' }}>Motivo actual</span>
            <span>
              <strong>{etiquetaActual}</strong>
              {detalleVigente ? `: ${detalleVigente}` : ''}
            </span>
          </div>
        )}
        {historial.map((h) => (
          <div key={h.id} style={{ display: 'flex', gap: '10px', fontSize: '13px', color: '#334155' }}>
            <span style={{ color: '#94A3B8', minWidth: '125px' }}>
              {new Date(h.fechaRegistro).toLocaleString('es-MX')}
            </span>
            <span>
              <strong>{MOTIVO_EN_PROCESO_LABELS[h.motivo] ?? `Motivo ${h.motivo}`}</strong>
              {h.detalle ? `: ${h.detalle}` : ''}
            </span>
          </div>
        ))}
      </div>
    </div>
  );
};
