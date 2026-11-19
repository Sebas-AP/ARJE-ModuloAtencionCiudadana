import { jsPDF } from 'jspdf';
import autoTable from 'jspdf-autotable';
import { IndicadoresSnapshotDTO, ReporteIndicadoresIADTO } from '../types';

export interface ChartImagenes {
  reportesPeriodo: string;
  estadoGeneral: string;
  categorias: string;
  cuadrillas: string;
  motivosProceso: string;
  motivosResolucion: string;
}

type SeccionId = keyof ChartImagenes;

const SECCIONES_ORDEN: SeccionId[] = [
  'reportesPeriodo',
  'estadoGeneral',
  'categorias',
  'cuadrillas',
  'motivosProceso',
  'motivosResolucion',
];

function tablaDeSeccion(id: SeccionId, snapshot: IndicadoresSnapshotDTO): { head: string[][]; body: string[][] } {
  switch (id) {
    case 'reportesPeriodo':
      return {
        head: [['Periodo', 'Recibidos', 'Resueltos']],
        body: snapshot.reportesPorPeriodo.map((p) => [p.etiqueta, String(p.recibidos), String(p.resueltos)]),
      };
    case 'estadoGeneral':
      return { head: [['Estado', 'Total']], body: snapshot.estadoGeneral.map((e) => [e.etiqueta, String(e.total)]) };
    case 'categorias':
      return { head: [['Categoría', 'Total']], body: snapshot.categorias.map((c) => [c.etiqueta, String(c.total)]) };
    case 'cuadrillas':
      return {
        head: [['Cuadrilla', 'Reportes atendidos']],
        body: snapshot.cuadrillas.map((c) => [c.nombre, String(c.reportesAtendidos)]),
      };
    case 'motivosProceso':
      return { head: [['Motivo', 'Total']], body: snapshot.motivosProceso.map((m) => [m.etiqueta, String(m.total)]) };
    case 'motivosResolucion':
      return { head: [['Motivo', 'Total']], body: snapshot.motivosResolucion.map((m) => [m.etiqueta, String(m.total)]) };
  }
}

// Numeración fija de secciones 4-9 por "Plantilla de Reporte de Indicadores — Atención Ciudadana ARJE" (docs/).
const NUMERO_SECCION: Record<SeccionId, number> = {
  reportesPeriodo: 4,
  estadoGeneral: 5,
  categorias: 6,
  cuadrillas: 7,
  motivosProceso: 8,
  motivosResolucion: 9,
};

function periodoReportado(snapshot: IndicadoresSnapshotDTO): string {
  const puntos = snapshot.reportesPorPeriodo;
  if (puntos.length === 0) return `Periodo: ${snapshot.periodo}`;
  return puntos.length === 1 ? puntos[0].etiqueta : `${puntos[0].etiqueta} a ${puntos[puntos.length - 1].etiqueta}`;
}

export function buildIndicadoresReportePdf(
  snapshot: IndicadoresSnapshotDTO,
  reporte: ReporteIndicadoresIADTO,
  imagenes: ChartImagenes,
): jsPDF {
  const doc = new jsPDF();
  const pageWidth = doc.internal.pageSize.getWidth();

  // 1. Portada y datos del reporte
  doc.setFontSize(18);
  doc.text('Reporte de Indicadores — Atención Ciudadana ARJE', 15, 20);

  autoTable(doc, {
    startY: 28,
    head: [['Campo', 'Detalle']],
    body: [
      ['Institución / área', 'ARJE — Atención Ciudadana'],
      ['Título del reporte', 'Reporte de Indicadores — Atención Ciudadana ARJE'],
      ['Periodo reportado', periodoReportado(snapshot)],
      ['Fecha de generación', new Date(reporte.fechaGeneracion).toLocaleString('es-MX')],
      ['Generado por', 'Panel de Administración ARJE'],
      ['Análisis con IA', reporte.generadoConIA ? 'Sí · NVIDIA' : 'No · respaldo local'],
      ['Versión', '1.0'],
      ['Clasificación', 'Uso interno'],
    ],
  });

  // 2. Indicadores clave (no hay metas configuradas en el sistema; se muestran como "—")
  const yIndicadores = (doc as unknown as { lastAutoTable: { finalY: number } }).lastAutoTable.finalY + 10;
  doc.setFontSize(13);
  doc.text('2. Indicadores clave', 15, yIndicadores);
  autoTable(doc, {
    startY: yIndicadores + 6,
    head: [['Métrica', 'Valor', 'Meta', 'Observación']],
    body: [
      ['Reportes hoy', String(snapshot.kpis.reportesHoy), '—', '—'],
      ['En proceso', String(snapshot.kpis.enProceso), '—', '—'],
      ['Pendientes', String(snapshot.kpis.pendientes), '—', '—'],
      ['Completados', String(snapshot.kpis.completados), '—', '—'],
      ['Efectividad', `${snapshot.kpis.efectividadPorcentaje}%`, '—', '—'],
    ],
  });

  const resumenY = (doc as unknown as { lastAutoTable: { finalY: number } }).lastAutoTable.finalY + 10;
  doc.setFontSize(13);
  doc.text('3. Resumen ejecutivo', 15, resumenY);
  doc.setFontSize(10);
  doc.text(doc.splitTextToSize(reporte.resumenEjecutivo, pageWidth - 30), 15, resumenY + 7);

  const titulos: Record<string, string> = Object.fromEntries(reporte.secciones.map((s) => [s.id, s.titulo]));

  for (const id of SECCIONES_ORDEN) {
    doc.addPage();
    doc.setFontSize(15);
    doc.text(`${NUMERO_SECCION[id]}. ${titulos[id] ?? id}`, 15, 18);

    const seccion = reporte.secciones.find((s) => s.id === id);
    doc.setFontSize(10);
    const explicacionLines = doc.splitTextToSize(seccion?.explicacion ?? '', pageWidth - 30);
    doc.text(explicacionLines, 15, 26);

    let y = 26 + explicacionLines.length * 5 + 6;
    if (imagenes[id]) {
      doc.addImage(imagenes[id], 'PNG', 15, y, pageWidth - 30, 70);
      y += 78;
    } else {
      doc.text('No hay datos suficientes para esta gráfica.', 15, y);
      y += 10;
    }

    const tabla = tablaDeSeccion(id, snapshot);
    if (tabla.body.length > 0) {
      autoTable(doc, { startY: y, head: tabla.head, body: tabla.body });
    }
  }

  // 10. Recomendaciones
  doc.addPage();
  doc.setFontSize(15);
  doc.text('10. Recomendaciones', 15, 18);
  doc.setFontSize(10);
  let recY = 28;
  reporte.recomendaciones.forEach((r, i) => {
    const lines = doc.splitTextToSize(`${i + 1}. ${r}`, pageWidth - 30);
    doc.text(lines, 15, recY);
    recY += lines.length * 5 + 4;
  });

  // 11. Notas y anexos
  doc.addPage();
  doc.setFontSize(15);
  doc.text('11. Notas y anexos', 15, 18);
  doc.setFontSize(10);
  const notas = [
    'Fuente de los datos: Sistema ARJE — módulo de Atención Ciudadana',
    `Corte al: ${new Date(reporte.fechaGeneracion).toLocaleString('es-MX')}`,
    'Criterio de cálculo de la efectividad: reportes completados ÷ reportes con cuadrilla asignada × 100',
    'Observaciones adicionales: ninguna.',
  ];
  let notaY = 28;
  notas.forEach((n) => {
    const lines = doc.splitTextToSize(`• ${n}`, pageWidth - 30);
    doc.text(lines, 15, notaY);
    notaY += lines.length * 5 + 4;
  });

  return doc;
}
