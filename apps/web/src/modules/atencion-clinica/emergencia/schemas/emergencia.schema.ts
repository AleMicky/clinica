import { z } from "zod";

export const nuevaEmergenciaSchema = z.object({
  pacienteId: z.string().trim().min(1, "Seleccione el paciente"),
  motivoConsulta: z
    .string()
    .trim()
    .min(1, "El motivo de consulta es obligatorio")
    .max(500, "Máximo 500 caracteres"),
});
export type NuevaEmergenciaFormValues = z.infer<typeof nuevaEmergenciaSchema>;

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
