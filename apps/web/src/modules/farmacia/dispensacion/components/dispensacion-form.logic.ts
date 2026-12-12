import { useForm } from "react-hook-form";
import { toast } from "sonner";
import { type AutocompleteOption } from "@/components/ui/autocomplete";
import { formatDate } from "@/lib/utils";
import {
  type CreateDispensacionRequest,
  type DispensacionResponse,
  type DispensacionDetalleResponse,
  type TipoDispensacion,
  type MedicamentoStockResponse,
  isEstadoPendientePago,
  isEstadoPagado,
  isEstadoEntregado,
  isEstadoAnulado,
} from "../types/dispensacion.types";

export interface FormDetalle {
  productoId: number;
  partidaInventarioId?: number;
  cantidad: number;
  precioUnitario: number;
  descuento: number;
  descuentoTipo?: "monto" | "porcentaje";
  indicaciones?: string;
}

export interface FormValues {
  tipo: TipoDispensacion;
  fecha: string;
  almacenId: number;
  isWalkIn: boolean;
  pacienteId?: number;
  admisionId?: number;
  clienteNombre?: string;
  clienteDocumento?: string;
  medicoId?: number;
  observaciones?: string;
  detalles: FormDetalle[];
}

/** Problemas detectados en una fila. Cualquier mensaje presente bloquea la emisión. */
export interface RowIssues {
  producto?: string;
  cantidad?: string;
  lote?: string;
  descuento?: string;
}

export function hasIssues(issues?: RowIssues): boolean {
  return Boolean(
    issues &&
    (issues.producto ||
      issues.cantidad ||
      issues.lote ||
      issues.descuento)
  );
}

export function formatBs(value: number): string {
  return (Number(value) || 0).toLocaleString("es-ES", {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  });
}

export function validateRowProducto(
  pid: number,
  selectedAlmacenId: number
): string | undefined {
  if (!selectedAlmacenId) {
    return "Seleccione un almacén emisor primero";
  }
  if (!pid || pid <= 0) {
    return "Seleccione un medicamento";
  }
  return undefined;
}

export function validateRowCantidad(
  cant: number,
  effectiveStock: number,
  hasMed: boolean
): string | undefined {
  if (!cant || cant <= 0) {
    return "Cantidad debe ser mayor a 0";
  }
  if (hasMed) {
    if (effectiveStock <= 0) {
      return "Sin existencias en este almacén (Stock: 0)";
    }
    if (cant > effectiveStock) {
      return `Supera el stock total disponible (${effectiveStock} unids)`;
    }
  }
  return undefined;
}

export function validateRowLote(
  cant: number,
  partidaId: number | undefined,
  med: MedicamentoStockResponse | undefined,
  previouslyReservedLot: number
): string | undefined {
  if (!med || !partidaId) return undefined;

  const chosenLot = med.lotes.find(
    (l) => l.partidaInventarioId === Number(partidaId)
  );
  if (!chosenLot) return undefined;

  const effectiveLotStock = chosenLot.cantidadDisponible + previouslyReservedLot;
  if (effectiveLotStock <= 0) {
    return `El lote ${chosenLot.lote || "S/N"} no tiene existencias`;
  }
  if (cant > effectiveLotStock) {
    return `El lote seleccionado solo tiene ${effectiveLotStock} unids`;
  }
  return undefined;
}

export function validateRowDescuento(
  desc: number,
  descTipo: string,
  cant: number,
  precio: number
): string | undefined {
  if (descTipo === "porcentaje") {
    if (desc < 0 || desc > 100) {
      return "El porcentaje debe estar entre 0% y 100%";
    }
    return undefined;
  }

  const subtotalBruto = cant * precio;
  if (desc < 0) {
    return "El descuento no puede ser negativo";
  }
  if (desc > subtotalBruto && subtotalBruto > 0) {
    return `Descuento supera el subtotal bruto (Bs. ${formatBs(subtotalBruto)})`;
  }
  return undefined;
}

export function getPreviouslyReservedQuantity(
  detalles: DispensacionDetalleResponse[] | undefined,
  predicate: (d: DispensacionDetalleResponse) => boolean
): number {
  if (!detalles) return 0;
  return detalles
    .filter(predicate)
    .reduce((sum, item) => sum + item.cantidad, 0);
}

export function validateDetalleRow(
  detalle: FormDetalle,
  selectedAlmacenId: number,
  stockMedicamentos: MedicamentoStockResponse[],
  isEditMode: boolean,
  dispensacionExistente?: DispensacionResponse
): RowIssues {
  const pid = Number(detalle?.productoId) || 0;
  const cant = Number(detalle?.cantidad) || 0;
  const precio = Number(detalle?.precioUnitario) || 0;
  const desc = Number(detalle?.descuento) || 0;
  const descTipo = detalle?.descuentoTipo || "monto";
  const med = stockMedicamentos.find((m) => m.productoId === pid);

  const prevReservedProd = isEditMode
    ? getPreviouslyReservedQuantity(
        dispensacionExistente?.detalles,
        (d) => d.productoId === pid
      )
    : 0;
  const effectiveStock = med ? med.stockDisponible + prevReservedProd : 0;

  const prevReservedLot =
    isEditMode && detalle?.partidaInventarioId
      ? getPreviouslyReservedQuantity(
          dispensacionExistente?.detalles,
          (d) => d.partidaInventarioId === Number(detalle.partidaInventarioId)
        )
      : 0;

  return {
    producto: validateRowProducto(pid, selectedAlmacenId),
    cantidad: validateRowCantidad(cant, effectiveStock, Boolean(med)),
    lote: validateRowLote(cant, detalle?.partidaInventarioId, med, prevReservedLot),
    descuento: validateRowDescuento(desc, descTipo, cant, precio),
  };
}

export function getLocalCurrentDateTime(): string {
  const now = new Date();
  const offset = now.getTimezoneOffset() * 60000;
  return new Date(now.getTime() - offset).toISOString().slice(0, 16);
}

export function getRowDescuentoMonto(d?: FormDetalle): number {
  if (!d) return 0;
  const cant = Number(d.cantidad) || 0;
  const precio = Number(d.precioUnitario) || 0;
  const desc = Number(d.descuento) || 0;
  if (d.descuentoTipo === "porcentaje") {
    return Math.max(0, (cant * precio * desc) / 100);
  }
  return Math.max(0, desc);
}

export function getRowSubtotal(d?: FormDetalle): number {
  if (!d) return 0;
  const cant = Number(d.cantidad) || 0;
  const precio = Number(d.precioUnitario) || 0;
  const descMonto = getRowDescuentoMonto(d);
  return Math.max(0, cant * precio - descMonto);
}

export function buildDispensacionPayload(
  values: FormValues
): CreateDispensacionRequest {
  const fechaIso = values.fecha
    ? new Date(values.fecha).toISOString()
    : new Date().toISOString();

  const detalles = values.detalles.map((d) => ({
    productoId: Number(d.productoId),
    partidaInventarioId: d.partidaInventarioId
      ? Number(d.partidaInventarioId)
      : undefined,
    cantidad: Number(d.cantidad),
    precioUnitario: Number(d.precioUnitario),
    descuento: Number(getRowDescuentoMonto(d).toFixed(2)),
    indicaciones: d.indicaciones?.trim(),
  }));

  return {
    tipo: values.tipo,
    fecha: fechaIso,
    almacenId: Number(values.almacenId),
    pacienteId:
      !values.isWalkIn && values.pacienteId
        ? Number(values.pacienteId)
        : undefined,
    admisionId:
      !values.isWalkIn && values.admisionId
        ? Number(values.admisionId)
        : undefined,
    clienteNombre: values.isWalkIn ? values.clienteNombre?.trim() : undefined,
    clienteDocumento: values.isWalkIn
      ? values.clienteDocumento?.trim()
      : undefined,
    medicoId: values.medicoId ? Number(values.medicoId) : undefined,
    observaciones: values.observaciones?.trim(),
    detalles,
  };
}

export function getStockBadgeClass(stock: number): string {
  if (stock > 10) {
    return "bg-emerald-500/10 text-emerald-700 dark:text-emerald-300 border-emerald-500/30";
  }
  if (stock > 0) {
    return "bg-amber-500/10 text-amber-700 dark:text-amber-300 border-amber-500/30";
  }
  return "bg-destructive/10 text-destructive border-destructive/30 font-bold";
}

export function getDispensacionEstadoLabel(estado?: string | number | null): string {
  if (isEstadoPendientePago(estado)) return "Pendiente de Pago (Editable)";
  if (isEstadoPagado(estado)) return "Pagado";
  if (isEstadoEntregado(estado)) return "Entregado";
  if (isEstadoAnulado(estado)) return "Anulado";
  return String(estado ?? "");
}

export function getTipoDispensacionLabel(tipo: TipoDispensacion): string {
  if (tipo === "VentaAmbulatoria" || tipo === "ventaAmbulatoria") {
    return "Venta Mostrador";
  }
  if (tipo === "Hospitalaria" || tipo === "hospitalaria") {
    return "Hospitalaria";
  }
  return "Urgencia";
}

export interface ApplyMedicineSelectionParams {
  med: MedicamentoStockResponse | null;
  index: number;
  allDetalles?: FormValues["detalles"];
  setValue: ReturnType<typeof useForm<FormValues>>["setValue"];
  canRemove: boolean;
  onRemove: () => void;
}

export function applyMedicineSelection({
  med,
  index,
  allDetalles,
  setValue,
  canRemove,
  onRemove,
}: ApplyMedicineSelectionParams) {
  if (!med) {
    setValue(`detalles.${index}.productoId`, 0);
    setValue(`detalles.${index}.partidaInventarioId`, undefined);
    setValue(`detalles.${index}.precioUnitario`, 0);
    setValue(`detalles.${index}.descuento`, 0);
    return;
  }

  // Prevenir duplicidad de medicamentos en la orden
  const existingIndex = allDetalles?.findIndex(
    (d, i) => i !== index && Number(d?.productoId) === med.productoId
  );

  if (existingIndex !== undefined && existingIndex !== -1) {
    const currentQty = Number(allDetalles?.[existingIndex]?.cantidad) || 0;
    setValue(`detalles.${existingIndex}.cantidad`, currentQty + 1);
    toast.info(
      `"${med.nombre}" ya existe en la orden (fila #${existingIndex + 1}). Se sumó +1 a su cantidad (Total: ${currentQty + 1}).`
    );
    if (canRemove) {
      onRemove();
    } else {
      setValue(`detalles.${index}.productoId`, 0);
      setValue(`detalles.${index}.partidaInventarioId`, undefined);
      setValue(`detalles.${index}.precioUnitario`, 0);
      setValue(`detalles.${index}.descuento`, 0);
    }
    return;
  }

  setValue(`detalles.${index}.productoId`, med.productoId);
  setValue(`detalles.${index}.precioUnitario`, med.precioReferencial);
  setValue(`detalles.${index}.descuento`, 0);

  const lot = med.lotes[0];
  setValue(`detalles.${index}.partidaInventarioId`, lot?.partidaInventarioId);
}

export function getDispensacionEstadoBadgeClass(estado?: string | number | null): string {
  if (isEstadoPendientePago(estado)) {
    return "text-amber-700 dark:text-amber-300 border-amber-500/30 bg-amber-500/10";
  }
  if (isEstadoPagado(estado)) {
    return "text-blue-700 dark:text-blue-300 border-blue-500/30 bg-blue-500/10";
  }
  if (isEstadoEntregado(estado)) {
    return "text-emerald-700 dark:text-emerald-300 border-emerald-500/30 bg-emerald-500/10";
  }
  if (isEstadoAnulado(estado)) {
    return "text-rose-700 dark:text-rose-300 border-rose-500/30 bg-rose-500/10";
  }
  return "";
}

export function mapDispensacionToFormValues(
  dispensacionExistente: DispensacionResponse
): FormValues {
  const isWalkIn = !dispensacionExistente.pacienteId;
  const formattedDate = dispensacionExistente.fecha
    ? new Date(
        new Date(dispensacionExistente.fecha).getTime() -
          new Date().getTimezoneOffset() * 60000
      )
        .toISOString()
        .slice(0, 16)
    : getLocalCurrentDateTime();

  const detalles: FormDetalle[] =
    dispensacionExistente.detalles.length > 0
      ? dispensacionExistente.detalles.map((d) => ({
          productoId: d.productoId,
          partidaInventarioId: d.partidaInventarioId ?? undefined,
          cantidad: d.cantidad,
          precioUnitario: d.precioUnitario,
          descuento: d.descuento,
          descuentoTipo: "monto",
          indicaciones: d.indicaciones ?? "",
        }))
      : [
          {
            productoId: 0,
            cantidad: 1,
            precioUnitario: 0,
            descuento: 0,
            descuentoTipo: "monto",
          },
        ];

  return {
    tipo: dispensacionExistente.tipo,
    fecha: formattedDate,
    almacenId: dispensacionExistente.almacenId,
    isWalkIn,
    pacienteId: dispensacionExistente.pacienteId ?? undefined,
    admisionId: dispensacionExistente.admisionId ?? undefined,
    clienteNombre: dispensacionExistente.clienteNombre ?? "",
    clienteDocumento: dispensacionExistente.clienteDocumento ?? "",
    medicoId: dispensacionExistente.medicoId ?? undefined,
    observaciones: dispensacionExistente.observaciones ?? "",
    detalles,
  };
}

export function computeDuplicateProductIds(detalles: FormDetalle[]): Set<number> {
  const counts = new Map<number, number>();
  for (const d of detalles) {
    const pid = Number(d?.productoId);
    if (pid > 0) {
      counts.set(pid, (counts.get(pid) || 0) + 1);
    }
  }
  const duplicates = new Set<number>();
  counts.forEach((count, pid) => {
    if (count > 1) duplicates.add(pid);
  });
  return duplicates;
}

export function consolidateDuplicateDetalles(detalles: FormDetalle[]): FormDetalle[] {
  const consolidatedMap = new Map<number, FormDetalle>();
  const orderOfProducts: number[] = [];

  for (const d of detalles) {
    const pid = Number(d?.productoId);
    if (!pid || pid <= 0) continue;

    const existing = consolidatedMap.get(pid);
    if (!existing) {
      consolidatedMap.set(pid, { ...d });
      orderOfProducts.push(pid);
    } else {
      existing.cantidad =
        (Number(existing.cantidad) || 0) + (Number(d.cantidad) || 0);
      existing.descuento =
        getRowDescuentoMonto(existing) + getRowDescuentoMonto(d);
      existing.descuentoTipo = "monto";
    }
  }

  return orderOfProducts.map((pid) => consolidatedMap.get(pid)!);
}

export function buildSplitLotRows(
  item: FormDetalle | undefined,
  stockMedicamentos: MedicamentoStockResponse[]
): { error?: string; rows: FormDetalle[] } {
  if (!item) return { rows: [] };

  const med = stockMedicamentos.find(
    (m) => m.productoId === Number(item.productoId)
  );
  if (!med || med.lotes.length <= 1) return { rows: [] };

  let requestedTotal = Number(item.cantidad) || 0;
  if (requestedTotal > med.stockDisponible) {
    return {
      error: `La cantidad (${requestedTotal}) supera el stock total disponible (${med.stockDisponible}).`,
      rows: [],
    };
  }

  const sortedLots = [...med.lotes].sort((a, b) => {
    const timeA = a.fechaVencimiento
      ? new Date(a.fechaVencimiento).getTime()
      : 9999999999999;
    const timeB = b.fechaVencimiento
      ? new Date(b.fechaVencimiento).getTime()
      : 9999999999999;
    return timeA - timeB;
  });

  const splitRows: FormDetalle[] = [];
  for (const lot of sortedLots) {
    if (requestedTotal <= 0) break;
    const availableInLot = Number(lot.cantidadDisponible) || 0;
    if (availableInLot <= 0) continue;

    const take = Math.min(requestedTotal, availableInLot);
    splitRows.push({
      productoId: med.productoId,
      partidaInventarioId: lot.partidaInventarioId,
      cantidad: take,
      precioUnitario: Number(item.precioUnitario) || med.precioReferencial,
      descuento: 0,
      descuentoTipo: "monto",
      indicaciones: item.indicaciones,
    });
    requestedTotal -= take;
  }

  return { rows: splitRows };
}

export interface ValidateOrderParams {
  values: FormValues;
  isEditMode: boolean;
  dispensacionExistente?: DispensacionResponse;
  isAlmacenRequiredAndMissing: boolean;
  isPacienteRequiredAndMissing: boolean;
  hasAnyRowIssues: boolean;
}

export function getOrderValidationError({
  values,
  isEditMode,
  dispensacionExistente,
  isAlmacenRequiredAndMissing,
  isPacienteRequiredAndMissing,
  hasAnyRowIssues,
}: ValidateOrderParams): string | null {
  if (
    isEditMode &&
    dispensacionExistente &&
    !isEstadoPendientePago(dispensacionExistente.estado)
  ) {
    return `No se puede modificar una dispensación en estado "${dispensacionExistente.estado}".`;
  }

  if (isAlmacenRequiredAndMissing) {
    return "Debe seleccionar un almacén emisor.";
  }

  if (values.detalles.length === 0) {
    return "Debe agregar al menos un medicamento a la orden.";
  }

  if (isPacienteRequiredAndMissing) {
    return "Debe seleccionar un paciente registrado con historia clínica.";
  }

  if (hasAnyRowIssues) {
    return "Existen filas con errores de stock, lotes o descuentos. Corríjalos para continuar.";
  }

  return null;
}

export function checkIsFormDirty(
  detalles: FormDetalle[],
  clienteNombre?: string,
  clienteDocumento?: string,
  observaciones?: string,
  pacienteId?: number
): boolean {
  const hasProducts = detalles.some(
    (d) => Number(d?.productoId) > 0 || (Number(d?.cantidad) || 0) > 1
  );
  const hasMultipleRows = detalles.length > 1;
  const hasClientText =
    Boolean(clienteNombre?.trim()) || Boolean(clienteDocumento?.trim());
  const hasObs = Boolean(observaciones?.trim());
  const hasPatient = Boolean(pacienteId);
  return (
    hasProducts || hasMultipleRows || hasClientText || hasObs || hasPatient
  );
}

export interface AdmisionOptionItem {
  id: number;
  numero: string;
  fechaHora: string;
  pacienteId?: number;
  pacienteNombre?: string | null;
  convenioNombre?: string | null;
  paciente?: {
    id?: number;
    persona?: {
      nombres?: string;
      apellidoPaterno?: string;
    };
  } | null;
}

export function buildAdmisionOptions(
  items: AdmisionOptionItem[],
  watchedPacienteId?: number
): AutocompleteOption[] {
  const filtered = watchedPacienteId
    ? items.filter(
        (a) =>
          a.pacienteId === Number(watchedPacienteId) ||
          a.paciente?.id === Number(watchedPacienteId)
      )
    : items;

  return filtered.map((a) => {
    const pacNom =
      a.pacienteNombre ||
      (a.paciente?.persona
        ? `${a.paciente.persona.nombres} ${a.paciente.persona.apellidoPaterno}`
        : "Paciente");
    const convenioText = a.convenioNombre
      ? ` · Convenio: ${a.convenioNombre}`
      : "";
    return {
      value: String(a.id),
      label: `${a.numero} · ${pacNom}`,
      description: `Fecha: ${formatDate(a.fechaHora)}${convenioText}`,
    };
  });
}
