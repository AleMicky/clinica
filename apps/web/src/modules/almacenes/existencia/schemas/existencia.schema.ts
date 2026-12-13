import { z } from "zod";

export const existenciaSchema = z.object({
  almacenId: z
    .number({ message: "El almacén es obligatorio" })
    .min(1, "El almacén es obligatorio"),
  productoId: z
    .number({ message: "El producto es obligatorio" })
    .min(1, "El producto es obligatorio"),
});

export type ExistenciaFormValues = z.infer<typeof existenciaSchema>;
