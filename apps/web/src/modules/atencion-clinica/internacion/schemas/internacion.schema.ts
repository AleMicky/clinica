import { z } from "zod";

const requerido = (mensaje: string) => z.string().trim().min(1, mensaje);

export const ingresoSchema = z.object({
  admisionId: requerido("Seleccione la admisión"),
  camaId: requerido("Seleccione una cama"),
  motivoIngreso: requerido("El motivo de ingreso es obligatorio").max(500, "Máximo 500 caracteres"),
  diagnostico: z.string().trim().max(500, "Máximo 500 caracteres"),
});
export type IngresoFormValues = z.infer<typeof ingresoSchema>;

export const trasladoSchema = z.object({
  camaId: requerido("Seleccione la cama de destino"),
});
export type TrasladoFormValues = z.infer<typeof trasladoSchema>;

export const altaSchema = z.object({
  motivoAlta: requerido("El motivo del alta es obligatorio").max(500, "Máximo 500 caracteres"),
});
export type AltaFormValues = z.infer<typeof altaSchema>;

export const camaSchema = z.object({
  codigo: requerido("El código de la cama es obligatorio").max(20, "Máximo 20 caracteres"),
  ubicacion: z.string().trim().max(100, "Máximo 100 caracteres"),
  estado: z.enum(["disponible", "ocupada", "mantenimiento"]),
});
export type CamaFormValues = z.infer<typeof camaSchema>;
