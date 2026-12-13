export function formatDatetime(value?: string | null): string {
  if (!value) return "-";
  const d = new Date(value);
  if (Number.isNaN(d.getTime())) return "-";
  return d.toLocaleString("es-BO", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
    hour12: false,
  });
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
}

export interface SignosVitales {
  temperatura?: number | null;
  frecuenciaCardiaca?: number | null;
  frecuenciaRespiratoria?: number | null;
  presionSistolica?: number | null;
  presionDiastolica?: number | null;
  saturacionOxigeno?: number | null;
}

/** Resumen corto de los signos registrados, p. ej. "36.8 °C · FC 80 · PA 120/80 · SpO₂ 97%". */
export function resumenSignos(s: SignosVitales): string {
  const partes: string[] = [];
  if (s.temperatura != null) partes.push(`${s.temperatura} °C`);
  if (s.frecuenciaCardiaca != null) partes.push(`FC ${s.frecuenciaCardiaca}`);
  if (s.frecuenciaRespiratoria != null) partes.push(`FR ${s.frecuenciaRespiratoria}`);
  if (s.presionSistolica != null && s.presionDiastolica != null) {
    partes.push(`PA ${s.presionSistolica}/${s.presionDiastolica}`);
  }
  if (s.saturacionOxigeno != null) partes.push(`SpO₂ ${s.saturacionOxigeno}%`);
  return partes.length ? partes.join(" · ") : "Sin signos registrados";
}
