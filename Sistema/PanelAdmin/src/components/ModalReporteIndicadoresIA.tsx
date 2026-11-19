import React, { useEffect, useState } from 'react';
import { X, FileChartColumn, Download } from 'lucide-react';
import { IndicadoresSnapshotDTO } from '../types';
import { indicadoresService } from '../services/indicadoresService';
import { buildIndicadoresReportePdf, ChartImagenes } from '../utils/indicadoresReportePdf';
import type { jsPDF } from 'jspdf';

interface ModalReporteIndicadoresIAProps {
  isOpen: boolean;
  onClose: () => void;
  snapshot: IndicadoresSnapshotDTO;
  imagenes: ChartImagenes;
}

export const ModalReporteIndicadoresIA: React.FC<ModalReporteIndicadoresIAProps> = ({
  isOpen,
  onClose,
  snapshot,
  imagenes,
}) => {
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [doc, setDoc] = useState<jsPDF | null>(null);
  const [blobUrl, setBlobUrl] = useState<string | null>(null);

  useEffect(() => {
    if (!isOpen) return;

    setLoading(true);
    setError(null);
    setDoc(null);
    setBlobUrl(null);

    indicadoresService
      .generarReporteIA(snapshot)
      .then((reporte) => {
        const pdf = buildIndicadoresReportePdf(snapshot, reporte, imagenes);
        setDoc(pdf);
        setBlobUrl(pdf.output('bloburl').toString());
      })
      .catch((cause: unknown) => {
        setError(cause instanceof Error ? cause.message : 'No se pudo generar el reporte.');
      })
      .finally(() => setLoading(false));

    return () => {
      setBlobUrl((current) => {
        if (current) URL.revokeObjectURL(current);
        return current;
      });
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [isOpen]);

  if (!isOpen) return null;

  const handleClose = () => {
    if (blobUrl) URL.revokeObjectURL(blobUrl);
    setBlobUrl(null);
    setDoc(null);
    onClose();
  };

  const handleDescargar = () => {
    doc?.save('reporte-indicadores-arje.pdf');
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
          maxWidth: '820px',
          boxShadow: '0 25px 50px -12px rgba(0, 0, 0, 0.25)',
          overflow: 'hidden',
          display: 'flex',
          flexDirection: 'column',
          maxHeight: '90vh',
        }}
      >
        {/* Header del Modal */}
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
            <FileChartColumn size={22} style={{ color: '#C4E7E5' }} />
            <div>
              <h3 style={{ margin: 0, fontSize: '18px', fontWeight: 700, color: '#FFFFFF' }}>
                Reporte de Indicadores con IA
              </h3>
              <p style={{ margin: '2px 0 0', fontSize: '12.5px', color: '#E0F2FE', opacity: 0.9 }}>
                Vista previa antes de descargar
              </p>
            </div>
          </div>
          <button
            onClick={handleClose}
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

        {/* Cuerpo del Modal */}
        <div style={{ padding: '24px', overflowY: 'auto', flex: 1 }}>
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

          {loading && (
            <p style={{ fontSize: '13px', color: '#64748B', textAlign: 'center', margin: '40px 0' }}>
              Generando análisis con IA, esto puede tardar hasta 45 segundos...
            </p>
          )}

          {!loading && !error && blobUrl && (
            <iframe
              src={blobUrl}
              title="Vista previa del reporte"
              style={{ width: '100%', height: '70vh', border: 'none', borderRadius: '8px' }}
            />
          )}
        </div>

        {/* Footer */}
        <div
          style={{
            padding: '16px 24px',
            borderTop: '1px solid #E2E8F0',
            display: 'flex',
            justifyContent: 'flex-end',
            gap: '12px',
          }}
        >
          <button
            type="button"
            onClick={handleClose}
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
            type="button"
            onClick={handleDescargar}
            disabled={loading || !!error || !doc}
            style={{
              padding: '10px 20px',
              borderRadius: '8px',
              border: 'none',
              backgroundColor: '#F36B2E',
              color: '#FFFFFF',
              fontWeight: 700,
              fontSize: '13.5px',
              cursor: loading || !!error || !doc ? 'not-allowed' : 'pointer',
              opacity: loading || !!error || !doc ? 0.6 : 1,
              display: 'flex',
              alignItems: 'center',
              gap: '8px',
              boxShadow: '0 4px 6px rgba(243, 107, 46, 0.25)',
            }}
          >
            <Download size={16} />
            Descargar PDF
          </button>
        </div>
      </div>
    </div>
  );
};
