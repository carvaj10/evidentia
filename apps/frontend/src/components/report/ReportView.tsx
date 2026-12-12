import { useCallback, useEffect, useState } from 'react';
import {
  ArrowLeft,
  Download,
  Minus,
  Plus,
  Printer,
  SlidersHorizontal,
} from 'lucide-react';
import { ApiError } from '../../api/client';
import { reportApi } from '../../api/endpoints';
import type { UserSettings } from '../../hooks/useUserSettings';
import type { ClaimReport } from '../../types/api';
import { formatDate, formatDateTime } from '../../utils/format';
import { Button } from '../ui/Button';
import { EvidentiaLogo } from '../ui/EvidentiaLogo';

interface ReportViewProps {
  caseId: string;
  settings: UserSettings;
  onUpdateSettings: (patch: Partial<UserSettings>) => void;
  onBack: () => void;
  onNotify: (tone: 'neutral' | 'verified' | 'dispute', message: string) => void;
}

const ZOOM_STEPS = [85, 100, 115] as const;

export function ReportView({
  caseId,
  settings,
  onUpdateSettings,
  onBack,
  onNotify,
}: ReportViewProps) {
  const [report, setReport] = useState<ClaimReport | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [downloading, setDownloading] = useState(false);
  const [showPdfOptions, setShowPdfOptions] = useState(false);
  const [zoomIndex, setZoomIndex] = useState<number>(1);
  const [sheetTheme, setSheetTheme] = useState<'obsidian' | 'paper'>('obsidian');

  const loadReport = useCallback(
    async (signal?: AbortSignal) => {
      setLoading(true);
      setError(null);
      try {
        const data = await reportApi.get(caseId, signal);
        if (!signal?.aborted) setReport(data);
      } catch (err) {
        if (signal?.aborted) return;
        setError(err instanceof ApiError ? err.message : 'No fue posible generar el informe.');
      } finally {
        if (!signal?.aborted) setLoading(false);
      }
    },
    [caseId],
  );

  useEffect(() => {
    const controller = new AbortController();
    void loadReport(controller.signal);
    return () => {
      controller.abort();
    };
  }, [loadReport]);

  const handleDownloadPdf = async () => {
    if (!report) return;
    if (!report.pdf_url) {
      window.print();
      onNotify('neutral', 'Diálogo de impresión PDF abierto (hoja lista para guardar como PDF).');
      return;
    }
    setDownloading(true);
    try {
      await reportApi.downloadPdf(caseId, report.case_title, report.pdf_url, {
        paper: settings.pdfPaperSize,
        includeFolios: settings.pdfIncludeFolios,
        includeFooter: settings.pdfIncludeFooter,
      });
      onNotify(
        'verified',
        `Informe PDF (${settings.pdfPaperSize === 'a4' ? 'A4' : 'Carta'}) descargado.`,
      );
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) {
        window.print();
        onNotify('neutral', 'Diálogo de impresión PDF abierto (hoja lista para guardar como PDF).');
      } else {
        onNotify(
          'dispute',
          err instanceof ApiError ? err.message : 'No fue posible descargar el PDF.',
        );
      }
    } finally {
      setDownloading(false);
    }
  };

  const handlePrintPdf = () => {
    window.print();
  };

  if (loading) {
    return (
      <div className="mx-auto max-w-[860px] space-y-4" aria-busy="true" aria-label="Cargando informe">
        <div className="h-9 w-full rounded-[var(--radius-sm)] bg-surface-raised" />
        <div className="h-[680px] rounded-[var(--radius-md)] border border-border bg-surface" />
      </div>
    );
  }

  if (error || !report) {
    return (
      <div className="max-w-lg space-y-4">
        <Button variant="ghost" size="sm" onClick={onBack} className="-ml-2.5">
          <ArrowLeft className="h-3.5 w-3.5" aria-hidden="true" />
          Volver
        </Button>
        <section
          role="alert"
          className="rounded-[var(--radius-sm)] border border-state-dispute-border bg-state-dispute-bg px-4 py-4"
        >
          <h1 className="text-base font-semibold text-ink">Informe no disponible</h1>
          <p className="mt-1 text-sm text-ink-secondary">
            {error ?? 'No hay hechos aprobados suficientes.'}
          </p>
          <div className="mt-4">
            <Button variant="secondary" size="sm" onClick={() => void loadReport()}>
              Reintentar
            </Button>
          </div>
        </section>
      </div>
    );
  }

  const paperLabel = settings.pdfPaperSize === 'a4' ? 'A4' : 'Carta';
  const zoomPercent = ZOOM_STEPS[zoomIndex] ?? 100;
  const sheetWidthClass =
    zoomPercent === 85
      ? 'max-w-[700px]'
      : zoomPercent === 115
        ? 'max-w-[920px]'
        : 'max-w-[816px]';

  const showFoliosSection = settings.pdfIncludeFolios && report.cited_folios.length > 0;
  const factsSectionNumber = report.sections.length + 1;
  const foliosSectionNumber = report.sections.length + 2;

  return (
    <div className="mx-auto max-w-[960px] space-y-4">
      {/* Dedicated PDF Viewer Toolbar */}
      <div className="no-print flex flex-wrap items-center justify-between gap-2 glass-panel rounded-[var(--radius-md)] px-3 py-2">
        <div className="flex items-center gap-2">
          <Button variant="ghost" size="sm" onClick={onBack}>
            <ArrowLeft className="h-3.5 w-3.5" aria-hidden="true" />
            Volver al expediente
          </Button>
          <span className="hidden h-4 w-px bg-border sm:inline-block" aria-hidden="true" />
          <span className="hidden font-code text-[11px] text-ink-muted tabular-nums sm:inline">
            {paperLabel} · Solo lectura
          </span>
        </div>

        <div className="grid w-full grid-cols-2 items-center gap-1.5 sm:flex sm:w-auto">
          {/* Document zoom control */}
          <div
            role="group"
            aria-label="Zoom de vista previa"
            className="hidden items-center rounded-[var(--radius-sm)] border border-pdf-toolbar-border bg-pdf-desk p-0.5 sm:inline-flex"
          >
            <button
              type="button"
              onClick={() => setZoomIndex((i) => Math.max(0, i - 1))}
              disabled={zoomIndex === 0}
              aria-label="Reducir zoom"
              className="inline-flex h-6 w-6 items-center justify-center rounded-[4px] text-ink-muted transition-colors hover:text-ink disabled:opacity-35"
            >
              <Minus className="h-3 w-3" aria-hidden="true" />
            </button>
            <span className="font-code w-11 text-center text-[11px] text-ink-secondary tabular-nums">
              {zoomPercent}%
            </span>
            <button
              type="button"
              onClick={() => setZoomIndex((i) => Math.min(ZOOM_STEPS.length - 1, i + 1))}
              disabled={zoomIndex === ZOOM_STEPS.length - 1}
              aria-label="Aumentar zoom"
              className="inline-flex h-6 w-6 items-center justify-center rounded-[4px] text-ink-muted transition-colors hover:text-ink disabled:opacity-35"
            >
              <Plus className="h-3 w-3" aria-hidden="true" />
            </button>
          </div>

          <Button
            variant={showPdfOptions ? 'secondary' : 'ghost'}
            size="sm"
            aria-expanded={showPdfOptions}
            onClick={() => setShowPdfOptions((prev) => !prev)}
          >
            <SlidersHorizontal className="h-3.5 w-3.5" aria-hidden="true" />
            Opciones PDF
          </Button>
          <Button variant="secondary" size="sm" onClick={handlePrintPdf}>
            <Printer className="h-3.5 w-3.5" aria-hidden="true" />
            Imprimir
          </Button>
          <Button
            variant="primary"
            size="sm"
            disabled={downloading}
            onClick={handleDownloadPdf}
            className="col-span-2 justify-center sm:col-span-1"
          >
            <Download className="h-3.5 w-3.5" aria-hidden="true" />
            {downloading ? 'Generando PDF…' : 'Descargar PDF'}
          </Button>
        </div>
      </div>

      {/* Expandable PDF export preferences bar */}
      {showPdfOptions ? (
        <div
          role="region"
          aria-label="Configuración de exportación PDF"
          className="no-print flex flex-wrap items-center justify-between gap-4 rounded-[var(--radius-sm)] border border-pdf-toolbar-border bg-pdf-toolbar px-4 py-2.5 text-xs"
        >
          <div className="flex flex-wrap items-center gap-5">
            <div className="flex items-center gap-2">
              <span className="text-ink-muted">Formato</span>
              <div
                role="radiogroup"
                aria-label="Formato de página"
                className="inline-flex rounded-[var(--radius-sm)] border border-border bg-surface-subtle p-0.5"
              >
                {(['letter', 'a4'] as const).map((size) => {
                  const active = settings.pdfPaperSize === size;
                  return (
                    <button
                      key={size}
                      type="button"
                      role="radio"
                      aria-checked={active}
                      tabIndex={active ? 0 : -1}
                      onClick={() => onUpdateSettings({ pdfPaperSize: size })}
                      onKeyDown={(e) => {
                        if (['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(e.key)) {
                          e.preventDefault();
                          const next = size === 'letter' ? 'a4' : 'letter';
                          onUpdateSettings({ pdfPaperSize: next });
                          const sibling = e.currentTarget.parentElement?.querySelector<HTMLButtonElement>(
                            'button[role="radio"]:not([aria-checked="true"])',
                          );
                          sibling?.focus();
                        }
                      }}
                      className={`rounded-[4px] px-2.5 py-0.5 text-[11px] font-medium transition-colors duration-[var(--duration-fast)] ${
                        active ? 'btn-platinum font-semibold' : 'text-ink-muted hover:text-ink'
                      }`}
                    >
                      {size === 'letter' ? 'Carta' : 'A4'}
                    </button>
                  );
                })}
              </div>
            </div>

            <label className="inline-flex cursor-pointer items-center gap-2 text-ink-secondary">
              <input
                type="checkbox"
                checked={settings.pdfIncludeFolios}
                onChange={(e) => onUpdateSettings({ pdfIncludeFolios: e.target.checked })}
                className="h-3.5 w-3.5 accent-pdf-accent"
              />
              <span>Incluir anexo de folios</span>
            </label>

            <label className="inline-flex cursor-pointer items-center gap-2 text-ink-secondary">
              <input
                type="checkbox"
                checked={settings.pdfIncludeFooter}
                onChange={(e) => onUpdateSettings({ pdfIncludeFooter: e.target.checked })}
                className="h-3.5 w-3.5 accent-pdf-accent"
              />
              <span>Encabezado y pie documental</span>
            </label>
          </div>

          <div className="flex items-center gap-3">
            <div className="flex items-center gap-2">
              <span className="text-ink-muted">Vista</span>
              <div className="inline-flex rounded-[var(--radius-sm)] border border-border bg-canvas p-0.5">
                {(['obsidian', 'paper'] as const).map((theme) => {
                  const active = sheetTheme === theme;
                  return (
                    <button
                      key={theme}
                      type="button"
                      onClick={() => setSheetTheme(theme)}
                      className={`rounded-[4px] px-2.5 py-0.5 text-[11px] font-medium transition-colors duration-[var(--duration-fast)] ${
                        active ? 'btn-platinum font-semibold' : 'text-ink-muted hover:text-ink'
                      }`}
                    >
                      {theme === 'obsidian' ? 'Obsidiana' : 'Papel'}
                    </button>
                  );
                })}
              </div>
            </div>
            <span className="font-code hidden text-[11px] text-ink-muted tabular-nums sm:inline">
              {paperLabel} · Márgenes 18 mm
            </span>
          </div>
        </div>
      ) : null}

      {/* Elevated dark reading desk framing the physical archival ivory sheet */}
      <div className="print-stage sm:rounded-[var(--radius-lg)] sm:border sm:border-pdf-toolbar-border sm:bg-pdf-desk/75 sm:px-8 sm:py-9">
        <article
          className={`print-report mx-auto ${sheetWidthClass} ${sheetTheme === 'obsidian' ? 'report-sheet-obsidian rounded-[var(--radius-md)]' : 'rounded-[3px] bg-paper shadow-[0_24px_64px_-16px_rgba(0,0,0,0.75)]'} border border-paper-border px-5 py-7 text-paper-ink transition-[max-width,background-color] duration-[var(--duration-normal)] sm:px-16 sm:py-16`}
        >
          {/* Classic legal-editorial double rule (obsidian + burnished bronze) */}
          <div className="mb-6 space-y-[3px] print:mb-4" aria-hidden="true">
            <div className="h-[2.5px] w-full bg-paper-ink" />
            <div className="h-[1px] w-full bg-paper-accent" />
          </div>

          <header className="border-b border-paper-border pb-7 print:pb-5">
            {settings.pdfIncludeFooter ? (
              <div className="mb-5 flex flex-wrap items-center justify-between gap-2 text-[11px] text-paper-muted">
                <span className="flex items-center gap-2 font-semibold text-paper-ink">
                  <EvidentiaLogo variant="mark" className="h-4 w-4 text-paper-ink" />
                  <span>Evidentia · Informe de reclamación</span>
                </span>
                <span className="font-code tabular-nums">
                  {report.reference_number ? `${report.reference_number} · ` : ''}
                  {paperLabel}
                </span>
              </div>
            ) : (
              <p className="text-xs font-medium text-paper-muted">Informe de reclamación</p>
            )}

            <h1 className={`font-display text-2xl font-semibold tracking-[-0.03em] leading-[1.16] text-balance sm:text-[30px] ${sheetTheme === 'obsidian' ? 'text-platinum' : 'text-paper-ink'}`}>
              {report.case_title}
            </h1>

            {/* Structured archival metadata block (no orphan line wraps) */}
            <dl className="mt-6 grid grid-cols-1 gap-x-6 gap-y-3.5 border-t border-paper-border/80 pt-5 sm:grid-cols-2 lg:grid-cols-[1.25fr_0.95fr_1.4fr_0.9fr] print:grid-cols-[1.25fr_0.95fr_1.4fr_0.9fr]">
              {report.counterparty ? (
                <div className="min-w-0">
                  <dt className="text-[11px] text-paper-muted">Contraparte</dt>
                  <dd className="mt-0.5 text-[13px] font-medium text-paper-ink">
                    {report.counterparty}
                  </dd>
                </div>
              ) : null}
              {report.reference_number ? (
                <div className="min-w-0">
                  <dt className="text-[11px] text-paper-muted">Referencia</dt>
                  <dd className="font-code mt-0.5 text-[12.5px] font-medium whitespace-nowrap text-paper-ink tabular-nums">
                    {report.reference_number}
                  </dd>
                </div>
              ) : null}
              <div className="min-w-0">
                <dt className="text-[11px] text-paper-muted">Emitido</dt>
                <dd className="mt-0.5 text-[13px] font-medium whitespace-nowrap text-paper-ink tabular-nums">
                  {formatDateTime(report.generated_at)}
                </dd>
              </div>
              <div className="min-w-0">
                <dt className="text-[11px] text-paper-muted">Alcance</dt>
                <dd className="mt-0.5 text-[13px] font-medium whitespace-nowrap text-paper-ink tabular-nums">
                  {report.approved_facts.length}{' '}
                  {report.approved_facts.length === 1 ? 'hecho' : 'hechos'} ·{' '}
                  {report.cited_folios.length}{' '}
                  {report.cited_folios.length === 1 ? 'folio' : 'folios'}
                </dd>
              </div>
            </dl>
          </header>

          {/* Narrative sections with archival Source Serif 4 body */}
          {report.sections.length > 0 ? (
            <div className="mt-8 space-y-7 print:mt-5 print:space-y-4">
              {report.sections.map((section, idx) => (
                <section key={idx} className="space-y-2.5">
                  <h2 className="print-avoid-break flex items-baseline gap-2.5 text-[15px] font-semibold tracking-[-0.015em] leading-[1.3] text-paper-ink">
                    <span className="font-code text-xs font-semibold text-paper-accent tabular-nums">
                      {String(idx + 1).padStart(2, '0')}.
                    </span>
                    <span>{section.heading}</span>
                  </h2>
                  <p className="font-doc max-w-[65ch] text-[15px] leading-[1.72] whitespace-pre-line text-pretty text-paper-secondary">
                    {section.body}
                  </p>
                  {section.folio_codes.length > 0 ? (
                    <div className="flex flex-wrap items-center gap-1.5 pt-0.5">
                      <span className="text-[11px] text-paper-muted">Soporte documental:</span>
                      {section.folio_codes.map((code) => (
                        <span
                          key={code}
                          className="font-code rounded-[3px] border border-paper-accent-border bg-paper-accent-bg px-1.5 py-0.5 text-[11px] leading-none font-medium text-paper-accent tabular-nums"
                        >
                          {code}
                        </span>
                      ))}
                    </div>
                  ) : null}
                </section>
              ))}
            </div>
          ) : null}

          {/* Approved chronological facts */}
          <section className="mt-8 space-y-4 border-t border-paper-border pt-7 print:mt-5 print:pt-5 print:space-y-2.5">
            <h2 className="flex items-baseline gap-2.5 text-[15px] font-semibold tracking-[-0.015em] leading-[1.3] text-paper-ink">
              <span className="font-code text-xs font-semibold text-paper-accent tabular-nums">
                {String(factsSectionNumber).padStart(2, '0')}.
              </span>
              <span>Hechos aprobados ({report.approved_facts.length})</span>
            </h2>
            {report.approved_facts.length === 0 ? (
              <p className="text-sm text-paper-muted">
                Aún no hay hechos aprobados en este expediente. Vuelve a la pestaña Hechos para
                validar al menos uno antes de radicar el informe.
              </p>
            ) : (
              <ol className="divide-y divide-paper-border/70">
                {report.approved_facts.map((fact, idx) => (
                  <li
                    key={fact.id}
                    className="print-avoid-break grid grid-cols-[26px_1fr] items-baseline gap-x-3 py-4 first:pt-1 last:pb-0 print:py-2.5 text-paper-ink"
                  >
                    <span className="font-code text-xs font-semibold text-paper-accent tabular-nums">
                      {String(idx + 1).padStart(2, '0')}.
                    </span>
                    <div className="min-w-0">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="text-xs font-medium text-paper-muted tabular-nums">
                          {formatDate(fact.event_date)}
                        </span>
                        {fact.citations.length > 0 ? (
                          <span className="font-code rounded-[3px] border border-paper-accent-border bg-paper-accent-bg px-1.5 py-0.5 text-[11px] leading-none font-medium text-paper-accent tabular-nums">
                            {fact.citations.map((c) => c.folio_code).join(', ')}
                          </span>
                        ) : null}
                      </div>
                      <p className="font-doc mt-1.5 max-w-[63ch] text-[15px] leading-[1.7] text-pretty text-paper-ink">
                        {fact.statement}
                      </p>
                    </div>
                  </li>
                ))}
              </ol>
            )}
          </section>

          {/* Formal cited folios annex table */}
          {showFoliosSection ? (
            <section className="mt-8 space-y-3 border-t border-paper-border pt-7 print:mt-5 print:pt-5">
              <h2 className="flex items-baseline gap-2.5 text-[15px] font-semibold tracking-[-0.015em] leading-[1.3] text-paper-ink">
                <span className="font-code text-xs font-semibold text-paper-accent tabular-nums">
                  {String(foliosSectionNumber).padStart(2, '0')}.
                </span>
                <span>Anexo de folios citados ({report.cited_folios.length})</span>
              </h2>
              <div className="overflow-x-auto print:overflow-visible rounded-[4px] border border-paper-border">
                <table className="w-full border-collapse text-left text-xs">
                  <thead>
                    <tr className="border-b border-paper-border bg-paper-subtle/75 text-[11px] font-medium text-paper-muted">
                      <th scope="col" className="w-20 px-3 py-2 font-medium">
                        Folio
                      </th>
                      <th scope="col" className="px-3 py-2 font-medium">
                        Documento
                      </th>
                      <th scope="col" className="w-36 px-3 py-2 text-right font-medium">
                        Fecha
                      </th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-paper-border">
                    {[...report.cited_folios].sort((a, b) => a.folio_code.localeCompare(b.folio_code, undefined, { numeric: true })).map((folio) => (
                      <tr key={folio.folio_id} className="print-avoid-break">
                        <td className="px-3 py-2.5 align-middle">
                          <span className="font-code inline-block rounded-[3px] border border-paper-accent-border bg-paper-accent-bg px-1.5 py-0.5 text-[11px] leading-none font-medium text-paper-accent tabular-nums">
                            {folio.folio_code}
                          </span>
                        </td>
                        <td className="px-3 py-2.5 align-middle font-medium text-paper-ink">
                          {folio.file_name}
                        </td>
                        <td className="px-3 py-2.5 text-right align-middle whitespace-nowrap text-paper-muted tabular-nums">
                          {formatDate(folio.extracted_date)}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          ) : null}

          {settings.pdfIncludeFooter ? (
            <footer className="print-avoid-break mt-10 print:mt-6 flex flex-wrap items-center justify-between gap-2 border-t border-paper-border pt-4 text-[11px] text-paper-muted">
              <span>Evidentia · Documento de reclamación en solo lectura</span>
              <span className="font-code tabular-nums">
                {report.reference_number ? `${report.reference_number} · ` : ''}
                {formatDate(report.generated_at)}
              </span>
            </footer>
          ) : null}
        </article>
      </div>
    </div>
  );
}
