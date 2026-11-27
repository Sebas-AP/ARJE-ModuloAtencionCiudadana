import React, { useState } from 'react';
import { X, Sparkles, Check, ArrowRight, Flame, AlertTriangle, ShieldAlert } from 'lucide-react';
import { ReporteDTO, PrioridadReporte } from '../types';

interface ModalReevaluarPrioridadProps {
  reporte: ReporteDTO;
  isOpen: boolean;
  onClose: () => void;
  onConfirm: (nuevaPrioridad: PrioridadReporte, justificacion: string) => Promise<void>;
}

const PRIORIDADES_CATALOGO: {
  nivel: PrioridadReporte;
  label: string;
  desc: string;
  color: string;
  bg: string;
  border: string;
  icon: React.ReactNode;
}[] = [
  {
    nivel: PrioridadReporte.Baja,
    label: 'Baja',
    desc: 'Sin urgencia, puede atenderse en el flujo normal.',
    color: '#15803D',
    bg: '#F0FDF4',
    border: '#BBF7D0',
    icon: <span style={{ width: '8px', height: '8px', borderRadius: '50%', backgroundColor: '#22C55E' }} />,
  },
  {
    nivel: PrioridadReporte.Media,
    label: 'Media',
    desc: 'Afectación moderada, atender en el día.',
    color: '#B45309',
    bg: '#FFFBEB',
    border: '#FDE68A',
    icon: <ShieldAlert size={16} color="#D97706" />,
  },
  {
    nivel: PrioridadReporte.Alta,
    label: 'Alta',
    desc: 'Afectación importante, atender lo antes posible.',
    color: '#C2410C',
    bg: '#FFF7ED',
    border: '#FDBA74',
    icon: <AlertTriangle size={16} color="#EA580C" />,
  },
  {
    nivel: PrioridadReporte.Critica,
    label: 'Crítica',
    desc: 'Riesgo severo o afectación masiva, atención inmediata.',
    color: '#991B1B',
    bg: '#FEF2F2',
    border: '#FCA5A5',
    icon: <Flame size={16} color="#DC2626" />,
  },
];

const PRIORIDAD_LABELS: Record<PrioridadReporte, string> = {
  [PrioridadReporte.Baja]: 'Baja',
  [PrioridadReporte.Media]: 'Media',
  [PrioridadReporte.Alta]: 'Alta',
  [PrioridadReporte.Critica]: 'Crítica',
};

const normalizarPrioridad = (p: ReporteDTO['prioridad']): PrioridadReporte => {
  if (p === PrioridadReporte.Critica) return PrioridadReporte.Critica;
  if (p === PrioridadReporte.Alta) return PrioridadReporte.Alta;
  if (p === PrioridadReporte.Media) return PrioridadReporte.Media;
  if (p === PrioridadReporte.Baja) return PrioridadReporte.Baja;
  const s = String(p || '').toLowerCase();
  if (s.includes('crit')) return PrioridadReporte.Critica;
  if (s.includes('alt')) return PrioridadReporte.Alta;
  if (s.includes('baj')) return PrioridadReporte.Baja;
  return PrioridadReporte.Media;
};

export const ModalReevaluarPrioridad: React.FC<ModalReevaluarPrioridadProps> = ({
  reporte,
  isOpen,
  onClose,
  onConfirm,
}) => {
  const [prioridadSeleccionada, setPrioridadSeleccionada] = useState<PrioridadReporte>(
    normalizarPrioridad(reporte.prioridad)
  );
  const [razonamiento, setRazonamiento] = useState<string>(
    'Ajuste manual de prioridad efectuado por el administrador tras revisión del reporte.'
  );
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (!isOpen) return null;

  const seleccionada = PRIORIDADES_CATALOGO.find((p) => p.nivel === prioridadSeleccionada);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setSubmitting(true);
    setError(null);
    try {
      await onConfirm(prioridadSeleccionada, razonamiento);
      onClose();
    } catch (err: any) {
      setError(err?.message || 'Error al actualizar prioridad');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div
      style={{
        position: 'fixed',
        inset: 0,
        backgroundColor: 'rgba(15, 23, 42, 0.65)',
        backdropFilter: 'blur(4px)',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        zIndex: 9999,
        padding: '16px',
      }}
    >
      <div
        style={{
          backgroundColor: '#FFFFFF',
          borderRadius: '16px',
          width: '100%',
          maxWidth: '580px',
          boxShadow: '0 25px 50px -12px rgba(0, 0, 0, 0.25)',
          overflow: 'hidden',
          display: 'flex',
          flexDirection: 'column',
          maxHeight: '92vh',
        }}
      >
        {/* Header */}
        <div
          style={{
            padding: '20px 24px',
            backgroundColor: '#253C96',
            color: '#FFFFFF',
            display: 'flex',
            justifyContent: 'space-between',
            alignItems: 'center',
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: '10px' }}>
            <Sparkles size={22} style={{ color: '#F59A1E' }} />
            <div>
              <h3 style={{ margin: 0, fontSize: '18px', fontWeight: 700, color: '#FFFFFF' }}>
                Reevaluar Prioridad
              </h3>
              <p style={{ margin: '2px 0 0', fontSize: '12px', color: '#C4E7E5' }}>
                Ajuste manual de la prioridad asignada por el Agente IA
              </p>
            </div>
          </div>
          <button
            onClick={onClose}
            style={{
              background: 'transparent',
              border: 'none',
              color: '#FFFFFF',
              cursor: 'pointer',
              padding: '6px',
              borderRadius: '8px',
              display: 'flex',
            }}
          >
            <X size={20} />
          </button>
        </div>

        {/* Contenido */}
        <form onSubmit={handleSubmit} style={{ padding: '24px', overflowY: 'auto' }}>
          {error && (
            <div
              style={{
                marginBottom: '16px',
                padding: '12px',
                borderRadius: '8px',
                backgroundColor: '#FEF2F2',
                border: '1px solid #FECACA',
                color: '#DC2626',
                fontSize: '13px',
              }}
            >
              {error}
            </div>
          )}

          {/* Comparación de prioridad actual vs nueva */}
          <div
            style={{
              marginBottom: '20px',
              padding: '14px',
              borderRadius: '10px',
              backgroundColor: '#F8FAFC',
              border: '1px solid #E2E8F0',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'space-between',
              gap: '12px',
            }}
          >
            <div>
              <span style={{ fontSize: '11px', color: '#64748B', fontWeight: 600, display: 'block' }}>
                PRIORIDAD ACTUAL
              </span>
              <strong style={{ fontSize: '14px', color: '#1E293B' }}>
                {PRIORIDAD_LABELS[normalizarPrioridad(reporte.prioridad)]}
              </strong>
            </div>

            <ArrowRight size={20} style={{ color: '#253C96' }} />

            <div>
              <span style={{ fontSize: '11px', color: '#F36B2E', fontWeight: 600, display: 'block' }}>
                NUEVA PRIORIDAD
              </span>
              <strong style={{ fontSize: '14px', color: '#F36B2E' }}>{seleccionada?.label}</strong>
            </div>
          </div>

          <div style={{ marginBottom: '20px' }}>
            <label
              style={{
                display: 'block',
                fontSize: '13.5px',
                fontWeight: 600,
                color: '#1E293B',
                marginBottom: '8px',
              }}
            >
              Selecciona la prioridad correcta:
            </label>

            <div
              style={{
                display: 'grid',
                gridTemplateColumns: 'repeat(2, 1fr)',
                gap: '8px',
              }}
            >
              {PRIORIDADES_CATALOGO.map((item) => {
                const isSelected = prioridadSeleccionada === item.nivel;
                return (
                  <div
                    key={item.nivel}
                    onClick={() => setPrioridadSeleccionada(item.nivel)}
                    style={{
                      padding: '10px 12px',
                      borderRadius: '8px',
                      border: isSelected ? `2px solid ${item.color}` : '1px solid #E2E8F0',
                      backgroundColor: isSelected ? item.bg : '#FFFFFF',
                      cursor: 'pointer',
                      transition: 'all 0.15s ease',
                      display: 'flex',
                      flexDirection: 'column',
                    }}
                  >
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                      <span
                        style={{
                          fontSize: '13px',
                          fontWeight: 700,
                          color: isSelected ? item.color : '#1E293B',
                          display: 'flex',
                          alignItems: 'center',
                          gap: '6px',
                        }}
                      >
                        {item.icon}
                        {item.label}
                      </span>
                      {isSelected && <Check size={16} style={{ color: item.color }} />}
                    </div>
                    <span style={{ fontSize: '11px', color: '#64748B', marginTop: '3px' }}>{item.desc}</span>
                  </div>
                );
              })}
            </div>
          </div>

          <div style={{ marginBottom: '24px' }}>
            <label
              style={{
                display: 'block',
                fontSize: '13.5px',
                fontWeight: 600,
                color: '#1E293B',
                marginBottom: '8px',
              }}
            >
              Motivo o razonamiento del ajuste:
            </label>
            <textarea
              rows={3}
              value={razonamiento}
              onChange={(e) => setRazonamiento(e.target.value)}
              placeholder="Explica brevemente por qué se ajustó la prioridad para alimentar el modelo de IA..."
              style={{
                width: '100%',
                padding: '10px 14px',
                borderRadius: '8px',
                border: '1px solid #CBD5E1',
                fontSize: '13px',
                color: '#1E293B',
                outline: 'none',
                fontFamily: 'inherit',
                resize: 'none',
              }}
            />
          </div>

          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '12px' }}>
            <button
              type="button"
              onClick={onClose}
              disabled={submitting}
              style={{
                padding: '10px 18px',
                borderRadius: '8px',
                border: '1px solid #CBD5E1',
                backgroundColor: '#FFFFFF',
                color: '#475569',
                fontWeight: 600,
                fontSize: '13.5px',
                cursor: 'pointer',
              }}
            >
              Cancelar
            </button>
            <button
              type="submit"
              disabled={submitting}
              style={{
                padding: '10px 20px',
                borderRadius: '8px',
                border: 'none',
                backgroundColor: '#253C96',
                color: '#FFFFFF',
                fontWeight: 700,
                fontSize: '13.5px',
                cursor: submitting ? 'not-allowed' : 'pointer',
                display: 'flex',
                alignItems: 'center',
                gap: '8px',
              }}
            >
              <Check size={16} />
              {submitting ? 'Guardando...' : 'Aplicar Prioridad'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
};
