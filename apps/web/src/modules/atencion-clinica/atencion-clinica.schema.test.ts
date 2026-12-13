import { describe, expect, it } from "vitest";
import { cerrarEmergenciaSchema, nuevaEmergenciaSchema, validarIngreso } from "./emergencia/schemas/emergencia.schema";
import { altaSchema, camaSchema, ingresoSchema } from "./internacion/schemas/internacion.schema";

describe("schemas de atención clínica", () => {
  it("ingreso exige admisión, cama y motivo", () => {
    const r = ingresoSchema.safeParse({ admisionId: "", camaId: "", motivoIngreso: " ", diagnostico: "" });
    expect(r.success).toBe(false);
    expect(ingresoSchema.safeParse({ admisionId: "1", camaId: "2", motivoIngreso: "Dolor", diagnostico: "" }).success).toBe(true);
  });

  it("alta y cama exigen texto", () => {
    expect(altaSchema.safeParse({ motivoAlta: "  " }).success).toBe(false);
    expect(camaSchema.safeParse({ codigo: "", ubicacion: "", estado: "disponible" }).success).toBe(false);
    expect(camaSchema.safeParse({ codigo: "C-1", ubicacion: "", estado: "disponible" }).success).toBe(true);
  });

  it("emergencia exige paciente y motivo", () => {
    const base = { pacienteId: "", fechaIngreso: "2026-12-13", horaIngreso: "10:30", motivoConsulta: "Trauma" };
    expect(nuevaEmergenciaSchema.safeParse(base).success).toBe(false);
    expect(nuevaEmergenciaSchema.safeParse({ ...base, pacienteId: "4" }).success).toBe(true);
    expect(nuevaEmergenciaSchema.safeParse({ ...base, pacienteId: "4", motivoConsulta: " " }).success).toBe(false);
    expect(nuevaEmergenciaSchema.safeParse({ ...base, pacienteId: "4", horaIngreso: "" }).success).toBe(false);
  });

  it("el ingreso no puede ser futuro ni inválido", () => {
    const ahora = new Date(2026, 11, 13, 12, 0);
    expect(validarIngreso("2026-12-13", "11:00", ahora)).toBeNull();
    expect(validarIngreso("2026-12-14", "09:00", ahora)).not.toBeNull();
    expect(validarIngreso("", "09:00", ahora)).not.toBeNull();
  });

  it("cerrar como internado exige cama", () => {
    const base = { conducta: "Internar", estado: "internado" as const };
    expect(cerrarEmergenciaSchema.safeParse({ ...base, camaId: "" }).success).toBe(false);
    expect(cerrarEmergenciaSchema.safeParse({ ...base, camaId: "3" }).success).toBe(true);
    expect(cerrarEmergenciaSchema.safeParse({ conducta: "Casa", estado: "alta", camaId: "" }).success).toBe(true);
  });
});
