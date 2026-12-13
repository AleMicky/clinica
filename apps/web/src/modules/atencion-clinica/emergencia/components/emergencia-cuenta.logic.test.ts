import { describe, expect, it } from "vitest";
import { escaparHtml, htmlCuenta } from "./emergencia-cuenta.logic";
import type { EmergenciaCuentaResponse } from "../types/emergencia.types";

const cuenta: EmergenciaCuentaResponse = {
  emergenciaId: 1,
  numero: "EME-000001",
  pacienteNombre: "Pedro <b>Paciente</b>",
  numeroHistoriaClinica: "HC-1",
  estado: "alta",
  fechaHoraIngreso: "2026-12-13T10:00:00Z",
  lineas: [
    { tipo: "servicio", id: 1, descripcion: "Consulta", referencia: "Dr. Pérez", cantidad: 1, precioUnitario: 120, descuento: 0, total: 120, fecha: "2026-12-13T10:05:00Z" },
    { tipo: "insumo", id: 2, descripcion: "Suero", referencia: "Farmacia", cantidad: 3, precioUnitario: 10, descuento: 0, total: 30, fecha: "2026-12-13T10:10:00Z" },
  ],
  totalServicios: 120,
  totalInsumos: 30,
  total: 150,
  internacionActiva: false,
  otrosCargos: 0,
  ventaNumero: "VTA-000001",
  ventaEstado: "pendiente",
};

describe("htmlCuenta", () => {
  it("incluye líneas, totales y la venta a cobrar", () => {
    const html = htmlCuenta(cuenta);
    expect(html).toContain("Suero");
    expect(html).toContain("150.00");
    expect(html).toContain("VTA-000001");
    expect(html).toContain("Pendiente");
  });

  it("escapa el texto dinámico", () => {
    expect(htmlCuenta(cuenta)).not.toContain("<b>Paciente</b>");
    expect(escaparHtml(`<a href="x">&'`)).toBe("&lt;a href=&quot;x&quot;&gt;&amp;&#39;");
  });

  it("suma los otros cargos de la internación en el total acumulado", () => {
    const html = htmlCuenta({ ...cuenta, otrosCargos: 80, internacionNumero: "INT-000001", internacionActiva: true });
    expect(html).toContain("TOTAL ACUMULADO");
    expect(html).toContain("230.00");
    expect(html).toContain("INT-000001");
  });

  it("avisa cuando no hay cargos", () => {
    expect(htmlCuenta({ ...cuenta, lineas: [], total: 0, ventaNumero: null })).toContain("Sin cargos registrados");
  });
});
