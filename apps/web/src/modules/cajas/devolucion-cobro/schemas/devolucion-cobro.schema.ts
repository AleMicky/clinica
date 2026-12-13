import { z } from "zod";

export const createDevolucionCobroSchema = z.object({
  pago: z.string().min(1, "Seleccione la forma de pago a devolver."),
  monto: z
    .number({ error: "Ingrese el monto a devolver." })
    .gt(0, "El monto debe ser mayor a cero."),
  motivo: z
    .string()
    .trim()
    .min(3, "El motivo debe tener al menos 3 caracteres.")
    .max(500, "Máximo 500 caracteres."),
});

export type CreateDevolucionCobroFormValues = z.infer<
  typeof createDevolucionCobroSchema
>;
