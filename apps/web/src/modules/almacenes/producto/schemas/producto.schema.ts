import { z } from "zod";

export const productoSchema = z
  .object({
    codigo: z
      .string()
      .min(1, "El código es obligatorio")
      .max(20, "El código no puede superar los 20 caracteres")
      .toUpperCase(),
    nombre: z
      .string()
      .min(1, "El nombre es obligatorio")
      .max(150, "El nombre no puede superar los 150 caracteres"),
    descripcion: z
      .string()
      .max(500, "La descripción no puede superar los 500 caracteres")
      .optional()
      .nullable(),
    categoriaProductoId: z
      .number({ message: "La categoría de producto es obligatoria" })
      .int()
      .positive("La categoría de producto es obligatoria"),
    marcaId: z
      .number()
      .int()
      .positive("La marca seleccionada no es válida")
      .optional()
      .nullable(),
    proveedorId: z
      .number()
      .int()
      .positive("El proveedor seleccionado no es válido")
      .optional()
      .nullable(),
    unidadMedidaId: z
      .number({ message: "La unidad de medida es obligatoria" })
      .int()
      .positive("La unidad de medida es obligatoria"),
    controlaVencimiento: z.boolean(),
    precioVenta: z
      .number({ message: "El precio de venta debe ser un número" })
      .min(0, "El precio de venta no puede ser negativo"),
    porcentajeVenta: z
      .number({ message: "El porcentaje debe ser un número" })
      .min(0, "El porcentaje no puede ser negativo")
      .max(10000, "El porcentaje no puede superar 10000"),
    stockMinimo: z
      .number({ message: "El stock mínimo es obligatorio" })
      .min(0, "El stock mínimo no puede ser negativo"),
    stockMaximo: z
      .number()
      .min(0, "El stock máximo no puede ser negativo")
      .optional()
      .nullable(),
  })
  .refine(
    (data) => {
      if (data.stockMaximo !== null && data.stockMaximo !== undefined) {
        return data.stockMinimo <= data.stockMaximo;
      }
      return true;
    },
    {
      message: "El stock mínimo no puede ser mayor que el stock máximo",
      path: ["stockMaximo"],
    }
  );

export type ProductoFormValues = z.infer<typeof productoSchema>;
