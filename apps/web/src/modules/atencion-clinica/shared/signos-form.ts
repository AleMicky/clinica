import type { SignosVitales } from "./format";

/** Valores de los campos de signos como texto, para editarlos en un formulario. */
export interface SignosFormValues {
  temperatura: string;
  frecuenciaCardiaca: string;
  frecuenciaRespiratoria: string;
  presionSistolica: string;
  presionDiastolica: string;
  saturacionOxigeno: string;
}

export const SIGNOS_VACIOS: SignosFormValues = {
  temperatura: "",
  frecuenciaCardiaca: "",
  frecuenciaRespiratoria: "",
  presionSistolica: "",
  presionDiastolica: "",
  saturacionOxigeno: "",
};

export function signosDesde(s?: SignosVitales | null): SignosFormValues {
  if (!s) return SIGNOS_VACIOS;
  const texto = (v?: number | null) => (v == null ? "" : String(v));
  return {
    temperatura: texto(s.temperatura),
    frecuenciaCardiaca: texto(s.frecuenciaCardiaca),
    frecuenciaRespiratoria: texto(s.frecuenciaRespiratoria),
    presionSistolica: texto(s.presionSistolica),
    presionDiastolica: texto(s.presionDiastolica),
    saturacionOxigeno: texto(s.saturacionOxigeno),
  };
}

function numero(v: string): number | null {
  const t = v.trim();
  if (!t) return null;
  const n = Number(t);
  return Number.isFinite(n) ? n : null;
}

/** Convierte el formulario al payload de la API (vacío → null). */
export function signosAPayload(v: SignosFormValues): SignosVitales {
  return {
    temperatura: numero(v.temperatura),
    frecuenciaCardiaca: numero(v.frecuenciaCardiaca),
    frecuenciaRespiratoria: numero(v.frecuenciaRespiratoria),
    presionSistolica: numero(v.presionSistolica),
    presionDiastolica: numero(v.presionDiastolica),
    saturacionOxigeno: numero(v.saturacionOxigeno),
  };
}
