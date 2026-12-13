import { describe, expect, it } from "vitest";
import type { CobroDetalleResponse } from "../cobro/types/cobro.types";
import { calcularPagosDevolvibles } from "./devolucion-cobro.logic";
import type { DevolucionCobroResponse } from "./types/devolucion-cobro.types";

const detalle = (
  metodoPagoId: number,
  monedaId: number,
  monto: number
): CobroDetalleResponse => ({
  id: 1,
  cobroId: 1,
  metodoPagoId,
  metodoPago: { id: metodoPagoId, codigo: "M", nombre: `Método ${metodoPagoId}` },
  monedaId,
  moneda: { id: monedaId, codigo: monedaId === 1 ? "BOB" : "USD", nombre: "Moneda" },
  monto,
  tipoCambio: 1,
  montoMonedaBase: monto,
});

const devolucion = (
  metodoPagoId: number,
  monedaId: number,
  monto: number,
  activo = true
): DevolucionCobroResponse => ({
  id: 1,
  numero: "DEV-000001",
  metodoPago: { id: metodoPagoId, codigo: "M", nombre: "M" },
  moneda: { id: monedaId, codigo: "BOB", nombre: "Boliviano" },
  fechaHora: "2026-01-01T00:00:00Z",
  monto,
  tipoCambio: 1,
  montoMonedaBase: monto,
  motivo: "x",
  activo,
});

describe("calcularPagosDevolvibles", () => {
  it("agrupa por método y moneda y resta lo devuelto", () => {
    const pagos = calcularPagosDevolvibles(
      [detalle(1, 1, 100), detalle(1, 1, 20), detalle(1, 2, 10)],
      [devolucion(1, 1, 30)]
    );

    expect(pagos.find((p) => p.key === "1-1")?.restante).toBe(90);
    expect(pagos.find((p) => p.key === "1-2")?.restante).toBe(10);
  });

  it("ignora las devoluciones anuladas", () => {
    const pagos = calcularPagosDevolvibles(
      [detalle(1, 1, 100)],
      [devolucion(1, 1, 100, false)]
    );

    expect(pagos[0].restante).toBe(100);
  });

  it("no deja restante negativo ni arrastra error de decimales", () => {
    const pagos = calcularPagosDevolvibles(
      [detalle(1, 1, 0.3)],
      [devolucion(1, 1, 0.1), devolucion(1, 1, 0.2)]
    );

    expect(pagos[0].restante).toBe(0);
  });
});
