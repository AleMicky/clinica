import { describe, expect, it } from "vitest";

import type {
  DispensacionResponse,
  LoteMedicamentoStockResponse,
  MedicamentoStockResponse,
} from "../types/dispensacion.types";
import {
  buildDispensacionPayload,
  buildSplitLotRows,
  computeDuplicateProductIds,
  consolidateDuplicateDetalles,
  getOrderValidationError,
  getRowDescuentoMonto,
  getRowSubtotal,
  hasIssues,
  validateDetalleRow,
  validateRowCantidad,
  validateRowDescuento,
  validateRowLote,
  type FormDetalle,
  type FormValues,
} from "./dispensacion-form.logic";

function lote(
  partidaInventarioId: number,
  cantidadDisponible: number,
  fechaVencimiento?: string,
): LoteMedicamentoStockResponse {
  return { partidaInventarioId, lote: `L${partidaInventarioId}`, cantidadDisponible, fechaVencimiento };
}

function medicamento(
  productoId: number,
  lotes: LoteMedicamentoStockResponse[],
  stockDisponible = lotes.reduce((s, l) => s + l.cantidadDisponible, 0),
): MedicamentoStockResponse {
  return { productoId, codigo: `P${productoId}`, nombre: `Producto ${productoId}`, stockDisponible, precioReferencial: 5, lotes };
}

function detalle(partial: Partial<FormDetalle> = {}): FormDetalle {
  return { productoId: 1, cantidad: 1, precioUnitario: 10, descuento: 0, ...partial };
}

describe("importes de una fila", () => {
  it("el descuento en monto se respeta y nunca es negativo", () => {
    expect(getRowDescuentoMonto(detalle({ descuento: 3, descuentoTipo: "monto" }))).toBe(3);
    expect(getRowDescuentoMonto(detalle({ descuento: -5 }))).toBe(0);
    expect(getRowDescuentoMonto(undefined)).toBe(0);
  });

  it("el descuento en porcentaje se calcula sobre el subtotal bruto", () => {
    const d = detalle({ cantidad: 4, precioUnitario: 25, descuento: 10, descuentoTipo: "porcentaje" });

    expect(getRowDescuentoMonto(d)).toBe(10);
    expect(getRowSubtotal(d)).toBe(90);
  });

  it("el subtotal nunca baja de cero", () => {
    expect(getRowSubtotal(detalle({ cantidad: 1, precioUnitario: 10, descuento: 50 }))).toBe(0);
  });
});

describe("validaciones de fila", () => {
  it("exige cantidad positiva y respeta el stock efectivo", () => {
    expect(validateRowCantidad(0, 10, true)).toMatch(/mayor a 0/);
    expect(validateRowCantidad(1, 0, true)).toMatch(/Sin existencias/);
    expect(validateRowCantidad(11, 10, true)).toMatch(/Supera el stock/);
    expect(validateRowCantidad(10, 10, true)).toBeUndefined();
    expect(validateRowCantidad(999, 0, false)).toBeUndefined();
  });

  it("valida el lote elegido contra su stock más lo que ya tenía reservado", () => {
    const med = medicamento(1, [lote(7, 3)]);

    expect(validateRowLote(5, 7, med, 0)).toMatch(/solo tiene 3/);
    expect(validateRowLote(5, 7, med, 2)).toBeUndefined();
    expect(validateRowLote(1, undefined, med, 0)).toBeUndefined();
    expect(validateRowLote(1, 7, medicamento(1, [lote(7, 0)]), 0)).toMatch(/no tiene existencias/);
  });

  it("valida el descuento según su tipo", () => {
    expect(validateRowDescuento(101, "porcentaje", 1, 10)).toMatch(/entre 0% y 100%/);
    expect(validateRowDescuento(50, "porcentaje", 1, 10)).toBeUndefined();
    expect(validateRowDescuento(-1, "monto", 1, 10)).toMatch(/negativo/);
    expect(validateRowDescuento(11, "monto", 1, 10)).toMatch(/supera el subtotal bruto/);
    expect(validateRowDescuento(10, "monto", 1, 10)).toBeUndefined();
  });

  it("combina las validaciones de una fila completa", () => {
    const stock = [medicamento(1, [lote(7, 5)])];

    expect(hasIssues(validateDetalleRow(detalle({ cantidad: 2 }), 1, stock, false))).toBe(false);
    expect(validateDetalleRow(detalle(), 0, stock, false).producto).toMatch(/almacén/);
    expect(validateDetalleRow(detalle({ productoId: 0 }), 1, stock, false).producto).toMatch(/medicamento/);
    expect(validateDetalleRow(detalle({ cantidad: 9 }), 1, stock, false).cantidad).toMatch(/Supera/);
  });

  it("al editar suma lo que la propia dispensación ya reservó", () => {
    const stock = [medicamento(1, [lote(7, 2)], 2)];
    const existente = { detalles: [{ productoId: 1, partidaInventarioId: 7, cantidad: 3 }] } as DispensacionResponse;

    expect(validateDetalleRow(detalle({ cantidad: 5, partidaInventarioId: 7 }), 1, stock, false).cantidad).toMatch(/Supera/);
    expect(validateDetalleRow(detalle({ cantidad: 5, partidaInventarioId: 7 }), 1, stock, true, existente)).toEqual({
      producto: undefined,
      cantidad: undefined,
      lote: undefined,
      descuento: undefined,
    });
  });
});

describe("productos repetidos", () => {
  it("detecta los productos que aparecen más de una vez", () => {
    const ids = computeDuplicateProductIds([detalle({ productoId: 1 }), detalle({ productoId: 2 }), detalle({ productoId: 1 })]);

    expect([...ids]).toEqual([1]);
    expect(computeDuplicateProductIds([detalle({ productoId: 0 }), detalle({ productoId: 0 })]).size).toBe(0);
  });

  it("consolida sumando cantidades y descuentos y descarta filas sin producto", () => {
    const resultado = consolidateDuplicateDetalles([
      detalle({ productoId: 1, cantidad: 2, descuento: 1 }),
      detalle({ productoId: 2, cantidad: 1 }),
      detalle({ productoId: 1, cantidad: 3, descuento: 20, descuentoTipo: "porcentaje", precioUnitario: 10 }),
      detalle({ productoId: 0 }),
    ]);

    expect(resultado.map((d) => d.productoId)).toEqual([1, 2]);
    expect(resultado[0].cantidad).toBe(5);
    expect(resultado[0].descuento).toBe(1 + 6); // 1 en monto + 20% de (3 × 10)
    expect(resultado[0].descuentoTipo).toBe("monto");
  });
});

describe("reparto por lotes", () => {
  it("reparte la cantidad entre lotes del que vence primero al último", () => {
    const med = medicamento(1, [lote(2, 4, "2027-06-01"), lote(1, 3, "2026-01-01"), lote(3, 10, undefined)]);

    const { rows, error } = buildSplitLotRows(detalle({ cantidad: 6, precioUnitario: 0 }), [med]);

    expect(error).toBeUndefined();
    expect(rows.map((r) => [r.partidaInventarioId, r.cantidad])).toEqual([
      [1, 3],
      [2, 3],
    ]);
    expect(rows[0].precioUnitario).toBe(5); // sin precio propio usa el referencial
  });

  it("no reparte si hay un solo lote ni si se pide más del stock", () => {
    expect(buildSplitLotRows(detalle(), [medicamento(1, [lote(1, 5)])]).rows).toEqual([]);

    const exceso = buildSplitLotRows(detalle({ cantidad: 99 }), [medicamento(1, [lote(1, 2), lote(2, 2)])]);
    expect(exceso.rows).toEqual([]);
    expect(exceso.error).toMatch(/supera el stock total/);
  });
});

describe("payload de la orden", () => {
  const base: FormValues = {
    tipo: "VentaAmbulatoria",
    fecha: "2026-03-01T10:30",
    almacenId: 2,
    isWalkIn: false,
    pacienteId: 9,
    admisionId: 4,
    clienteNombre: " Ignorado ",
    medicoId: 0,
    observaciones: "  nota  ",
    detalles: [detalle({ cantidad: 2, precioUnitario: 10, descuento: 10, descuentoTipo: "porcentaje", indicaciones: " c/8h " })],
  };

  it("un paciente registrado envía paciente y admisión, no datos de mostrador", () => {
    const payload = buildDispensacionPayload(base);

    expect(payload.pacienteId).toBe(9);
    expect(payload.admisionId).toBe(4);
    expect(payload.clienteNombre).toBeUndefined();
    expect(payload.medicoId).toBeUndefined();
    expect(payload.observaciones).toBe("nota");
    expect(payload.detalles[0]).toMatchObject({ cantidad: 2, descuento: 2, indicaciones: "c/8h" });
  });

  it("una venta de mostrador envía el cliente y omite paciente y admisión", () => {
    const payload = buildDispensacionPayload({ ...base, isWalkIn: true, clienteNombre: "  Ana  ", clienteDocumento: " 123 " });

    expect(payload.pacienteId).toBeUndefined();
    expect(payload.admisionId).toBeUndefined();
    expect(payload.clienteNombre).toBe("Ana");
    expect(payload.clienteDocumento).toBe("123");
  });
});

describe("validación de la orden", () => {
  const valores = { detalles: [detalle()] } as FormValues;
  const ok = { values: valores, isEditMode: false, isAlmacenRequiredAndMissing: false, isPacienteRequiredAndMissing: false, hasAnyRowIssues: false };

  it("devuelve null cuando todo está en orden", () => {
    expect(getOrderValidationError(ok)).toBeNull();
  });

  it("informa el primer problema en orden de prioridad", () => {
    expect(getOrderValidationError({ ...ok, isAlmacenRequiredAndMissing: true })).toMatch(/almacén/);
    expect(getOrderValidationError({ ...ok, values: { ...valores, detalles: [] } })).toMatch(/al menos un medicamento/);
    expect(getOrderValidationError({ ...ok, isPacienteRequiredAndMissing: true })).toMatch(/paciente/);
    expect(getOrderValidationError({ ...ok, hasAnyRowIssues: true })).toMatch(/filas con errores/);
  });

  it("no deja modificar una dispensación que ya no está pendiente de pago", () => {
    const error = getOrderValidationError({
      ...ok,
      isEditMode: true,
      dispensacionExistente: { estado: "Entregado" } as DispensacionResponse,
    });

    expect(error).toMatch(/No se puede modificar/);
  });
});
