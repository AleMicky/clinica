import { z } from "zod";

/** Convierte fecha (AAAA-MM-DD) y hora (HH:mm) locales a una fecha; inválida si falta alguna parte. */
export function combinarFechaHora(fecha: string, hora: string): Date | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(fecha) || !/^\d{2}:\d{2}$/.test(hora)) return null;
  const d = new Date(`${fecha}T${hora}:00`);
  return Number.isNaN(d.getTime()) ? null : d;
}

export const nuevaEmergenciaSchema = z.object({
  pacienteId: z.string().trim().min(1, "Seleccione el paciente"),
  fechaIngreso: z.string().min(1, "Indique la fecha de ingreso"),
  horaIngreso: z.string().min(1, "Indique la hora de ingreso"),
  motivoConsulta: z
    .string()
    .trim()
    .min(1, "El motivo de consulta es obligatorio")
    .max(500, "Máximo 500 caracteres"),
});
export type NuevaEmergenciaFormValues = z.infer<typeof nuevaEmergenciaSchema>;

/** Mensaje de error si la fecha y hora de ingreso no son válidas o son futuras; null si están bien. */
export function validarIngreso(fecha: string, hora: string, ahora: Date = new Date()): string | null {
  const d = combinarFechaHora(fecha, hora);
  if (!d) return "Fecha u hora no válida";
  return d.getTime() > ahora.getTime() + 5 * 60_000 ? "El ingreso no puede ser futuro" : null;
}

export const cerrarEmergenciaSchema = z
  .object({
    estado: z.enum(["alta", "internado", "derivado"]),
    conducta: z
      .string()
      .trim()
      .min(1, "Indique la conducta (indicaciones, motivo de internación o destino)")
      .max(500, "Máximo 500 caracteres"),
    camaId: z.string(),
  })
  .refine((v) => v.estado !== "internado" || v.camaId.trim() !== "", {
    path: ["camaId"],
    message: "Seleccione la cama para internar al paciente",
  });
export type CerrarEmergenciaFormValues = z.infer<typeof cerrarEmergenciaSchema>;

export const insumoFilaSchema = z.object({
  productoId: z.number(),
  cantidad: z.string().trim(),
  observacion: z.string().trim().max(300, "Máximo 300 caracteres"),
});
export type InsumoFilaValues = z.infer<typeof insumoFilaSchema>;

/** Un almacén común y una o varias filas de producto; la validación fina está en `construirPayloadInsumos`. */
export const nuevosInsumosSchema = z.object({
  almacenId: z.number(),
  filas: z.array(insumoFilaSchema).min(1, "Agregue al menos un producto"),
});
export type NuevosInsumosFormValues = z.infer<typeof nuevosInsumosSchema>;

export const anularInsumoSchema = z.object({
  motivoAnulacion: z.string().trim().min(1, "El motivo es obligatorio").max(300, "Máximo 300 caracteres"),
});
export type AnularInsumoFormValues = z.infer<typeof anularInsumoSchema>;
