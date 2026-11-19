import React, { useEffect, useState } from 'react';
import { History } from 'lucide-react';
import { HistorialMotivoEnProcesoDTO } from '../types';
import { reportesService } from '../services/reportesService';
import { MOTIVO_EN_PROCESO_LABELS } from '../services/indicadoresService';

interface HistorialMotivoProcesoProps {
  reporteId: number;
}

export const HistorialMotivoProceso: React.FC<HistorialMotivoProcesoProps> = ({ reporteId }) => {
  const [historial, setHistorial] = useState<HistorialMotivoEnProcesoDTO[]>([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let mounted = true;
    setLoading(true);
    reportesService
      .getHistorialMotivoProceso(reporteId)
      .then((data) => { if (mounted) setHistorial(data); })
      .catch(() => { if (mounted) setHistorial([]); })
      .finally(() => { if (mounted) setLoading(false); });
    return () => { mounted = false; };
  }, [reporteId]);

  if (loading || historial.length === 0) return null;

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
