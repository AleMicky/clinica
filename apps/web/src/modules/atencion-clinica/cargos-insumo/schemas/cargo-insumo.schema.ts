import { z } from "zod";

const numeroPositivo = (mensaje: string) =>
  z
    .string()
    .trim()
    .refine((v) => v !== "" && Number.isFinite(Number(v)) && Number(v) > 0, { message: mensaje });

export const insumoFilaSchema = z.object({
  productoId: z.number(),
  nombre: z.string(),
  stock: z.number(),
  cantidad: numeroPositivo("La cantidad debe ser mayor a cero"),
  precioUnitario: z
    .string()
    .trim()
    .refine((v) => v !== "" && Number.isFinite(Number(v)) && Number(v) >= 0, { message: "Precio no válido" }),
});

export const cargoInsumoSchema = z.object({
  insumos: z
    .array(insumoFilaSchema)
    .min(1, "Agregue al menos un insumo")
    .superRefine((filas, ctx) => {
      filas.forEach((f, i) => {
        if (Number(f.cantidad) > f.stock) {
          ctx.addIssue({
            code: "custom",
            path: [i, "cantidad"],
            message: `Stock disponible: ${f.stock}`,
          });
        }
      });
    }),
});
export type CargoInsumoFormValues = z.infer<typeof cargoInsumoSchema>;
export type InsumoFila = z.infer<typeof insumoFilaSchema>;

/** Convierte las filas del formulario al payload de la API. */
export function insumosAPayload(filas: InsumoFila[]) {
  return filas.map((f) => ({
    productoId: f.productoId,
    cantidad: Number(f.cantidad),
    precioUnitario: Number(f.precioUnitario),
  }));
}

export function totalInsumos(filas: InsumoFila[]): number {
  return filas.reduce((acc, f) => acc + (Number(f.cantidad) || 0) * (Number(f.precioUnitario) || 0), 0);
}
