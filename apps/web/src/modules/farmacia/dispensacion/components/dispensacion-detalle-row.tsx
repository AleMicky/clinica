"use client";

import { OptionSelect } from "@/components/shared/option-select";
import * as React from "react";
import {
  useForm,
  Controller,
  useWatch,
  type Control,
} from "react-hook-form";
import { Trash2, Lock, Unlock } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Badge } from "@/components/ui/badge";
import { cn } from "@/lib/utils";
import { MedicamentoAutocomplete } from "./medicamento-autocomplete";
import { type MedicamentoStockResponse, type LoteMedicamentoStockResponse } from "../types/dispensacion.types";
import {
  FormValues,
  RowIssues,
  formatBs,
  getRowDescuentoMonto,
  getRowSubtotal,
  getStockBadgeClass,
  applyMedicineSelection,
} from "./dispensacion-form.logic";

/** Evita que la rueda del mouse cambie el valor de un input numérico al hacer scroll. */
export const blurOnWheel = (e: React.WheelEvent<HTMLInputElement>) =>
  e.currentTarget.blur();

export function IssueText({ children }: { readonly children?: string }) {
  if (!children) return null;
  return (
    <p className="mt-0.5 text-[10px] leading-tight font-medium text-destructive">
      {children}
    </p>
  );
}

export interface DetalleRowProps {
  readonly index: number;
  readonly control: Control<FormValues>;
  readonly register: ReturnType<typeof useForm<FormValues>>["register"];
  readonly setValue: ReturnType<typeof useForm<FormValues>>["setValue"];
  readonly onRemove: () => void;
  readonly onSplitLots: () => void;
  readonly canRemove: boolean;
  readonly isDuplicate: boolean;
  readonly isHighlighted: boolean;
  readonly issues?: RowIssues;
  readonly showRequiredErrors: boolean;
  readonly almacenId: number;
  readonly stockMedicamentos: MedicamentoStockResponse[];
  readonly isPriceUnlocked: boolean;
  readonly onTogglePriceUnlock: () => void;
}

export function useDetalleItemState({
  index,
  control,
  setValue,
  onRemove,
  canRemove,
  issues,
  showRequiredErrors,
  stockMedicamentos,
}: Pick<
  DetalleRowProps,
  | "index"
  | "control"
  | "setValue"
  | "onRemove"
  | "canRemove"
  | "issues"
  | "showRequiredErrors"
  | "stockMedicamentos"
>) {
  const detalle = useWatch({
    control,
    name: `detalles.${index}`,
  });
  const allDetalles = useWatch({
    control,
    name: "detalles",
  });

  const currentProductoId = Number(detalle?.productoId) || 0;
  const cantidad = Number(detalle?.cantidad) || 0;
  const precioUnitario = Number(detalle?.precioUnitario) || 0;
  const descuento = Number(detalle?.descuento) || 0;
  const descuentoTipo = detalle?.descuentoTipo || "monto";
  const descMonto = getRowDescuentoMonto(detalle);
  const subtotal = getRowSubtotal(detalle);

  const selectedMed = React.useMemo(() => {
    return stockMedicamentos.find((m) => m.productoId === currentProductoId) ?? null;
  }, [stockMedicamentos, currentProductoId]);

  const lotes = selectedMed?.lotes ?? [];
  const stockDisponible = selectedMed?.stockDisponible ?? 0;

  const productoError = showRequiredErrors ? issues?.producto : undefined;
  const cantidadError =
    issues?.cantidad && (showRequiredErrors || currentProductoId > 0)
      ? issues.cantidad
      : undefined;
  const loteError = issues?.lote;
  const descuentoError = issues?.descuento;

  const handleMedicineChange = React.useCallback(
    (med: MedicamentoStockResponse | null) => {
      applyMedicineSelection({
        med,
        index,
        allDetalles,
        setValue,
        canRemove,
        onRemove,
      });
    },
    [index, allDetalles, setValue, canRemove, onRemove]
  );

  return {
    currentProductoId,
    cantidad,
    precioUnitario,
    descuento,
    descuentoTipo,
    descMonto,
    subtotal,
    selectedMed,
    lotes,
    stockDisponible,
    productoError,
    cantidadError,
    loteError,
    descuentoError,
    handleMedicineChange,
  };
}

export interface LoteCellProps {
  readonly index: number;
  readonly control: Control<FormValues>;
  readonly lotes: LoteMedicamentoStockResponse[];
  readonly currentProductoId?: number;
  readonly loteError?: string;
  readonly onSplitLots: () => void;
}

export function LoteCell({
  index,
  control,
  lotes,
  currentProductoId,
  loteError,
  onSplitLots,
}: LoteCellProps) {
  if (lotes.length === 0) {
    return (
      <td className="px-1 py-0.5 w-24">
        <span className="text-[10px] text-muted-foreground italic block text-center truncate">
          {currentProductoId ? "S/L" : "—"}
        </span>
      </td>
    );
  }

  return (
    <td className="px-1 py-0.5 w-24">
      <div className="flex items-center gap-0.5">
        <Controller
          control={control}
          name={`detalles.${index}.partidaInventarioId`}
          render={({ field }) => (
            <OptionSelect
              value={field.value ? String(field.value) : ""}
              onChange={(v) => field.onChange(v === "" ? undefined : Number(v))}
              title="Lote y fecha de vencimiento"
              size="sm"
              invalid={Boolean(loteError)}
              className={cn(
                "h-6.5 px-1 text-[10px] font-mono",
                loteError && "text-destructive font-medium"
              )}
              options={lotes.map((lt) => ({
                value: String(lt.partidaInventarioId),
                label: `${lt.lote || "S/N"} (${lt.cantidadDisponible})`,
              }))}
            />
          )}
        />
        {lotes.length > 1 && (
          <button
            type="button"
            onClick={onSplitLots}
            className="text-[9px] font-bold text-teal-700 dark:text-teal-300 hover:underline cursor-pointer shrink-0 px-0.5"
            title="Repartir lotes por FEFO"
          >
            FEFO
          </button>
        )}
      </div>
    </td>
  );
}

export interface PrecioCellProps {
  readonly index: number;
  readonly register: ReturnType<typeof useForm<FormValues>>["register"];
  readonly isPriceUnlocked: boolean;
  readonly onTogglePriceUnlock: () => void;
}

export function PrecioCell({
  index,
  register,
  isPriceUnlocked,
  onTogglePriceUnlock,
}: PrecioCellProps) {
  return (
    <td className="px-1 py-0.5 w-20 text-right">
      <div className="relative flex items-center">
        <span className="absolute left-1 text-[8px] text-muted-foreground font-mono select-none pointer-events-none">
          Bs
        </span>
        <Input
          type="number"
          step="0.01"
          min="0"
          disabled={!isPriceUnlocked}
          onWheel={blurOnWheel}
          {...register(`detalles.${index}.precioUnitario`, {
            setValueAs: (v) => (v === "" || v === null ? 0 : Number(v)),
          })}
          placeholder="0.00"
          className={cn(
            "h-6.5 text-[11px] font-mono text-right pl-4 pr-3.5 font-medium w-full [appearance:textfield] [&::-webkit-outer-spin-button]:appearance-none [&::-webkit-inner-spin-button]:appearance-none",
            !isPriceUnlocked &&
              "bg-muted/50 text-foreground cursor-not-allowed opacity-90"
          )}
        />
        <button
          type="button"
          onClick={onTogglePriceUnlock}
          title={
            isPriceUnlocked
              ? "Bloquear precio unitario"
              : "Desbloquear para modificar precio"
          }
          className={cn(
            "absolute right-0.5 p-0.5 text-muted-foreground hover:text-foreground transition-colors cursor-pointer rounded",
            isPriceUnlocked
              ? "text-teal-600 dark:text-teal-400 font-bold"
              : "text-muted-foreground/60"
          )}
        >
          {isPriceUnlocked ? (
            <Unlock className="size-2.5" />
          ) : (
            <Lock className="size-2.5" />
          )}
        </button>
      </div>
    </td>
  );
}

export interface DescuentoCellProps {
  readonly index: number;
  readonly register: ReturnType<typeof useForm<FormValues>>["register"];
  readonly setValue: ReturnType<typeof useForm<FormValues>>["setValue"];
  readonly descuentoTipo?: "monto" | "porcentaje";
  readonly descuentoError?: string;
}

export function DescuentoCell({
  index,
  register,
  setValue,
  descuentoTipo,
  descuentoError,
}: DescuentoCellProps) {
  const isPercentage = descuentoTipo === "porcentaje";

  return (
    <td className="px-1 py-0.5 w-20 text-right">
      <div className="flex items-center">
        <Input
          type="number"
          step={isPercentage ? "1" : "0.01"}
          min="0"
          max={isPercentage ? 100 : undefined}
          onWheel={blurOnWheel}
          {...register(`detalles.${index}.descuento`, {
            setValueAs: (v) => (v === "" || v === null ? 0 : Number(v)),
          })}
          placeholder="0"
          aria-invalid={Boolean(descuentoError)}
          className={cn(
            "h-6.5 text-[11px] font-mono text-right pl-1 pr-1 w-full rounded-r-none border-r-0 [appearance:textfield] [&::-webkit-outer-spin-button]:appearance-none [&::-webkit-inner-spin-button]:appearance-none",
            descuentoError &&
              "border-destructive text-destructive focus-visible:ring-destructive font-bold"
          )}
        />
        <button
          type="button"
          onClick={() => {
            setValue(
              `detalles.${index}.descuentoTipo`,
              isPercentage ? "monto" : "porcentaje"
            );
            setValue(`detalles.${index}.descuento`, 0);
          }}
          title="Alternar entre % y Bs."
          className="h-6.5 px-1 text-[9px] font-bold rounded-r-md border border-input bg-muted/40 hover:bg-muted text-foreground transition-colors cursor-pointer shrink-0"
        >
          {isPercentage ? "%" : "Bs"}
        </button>
      </div>
    </td>
  );
}

/** Fila para vista de escritorio (lg+) */
export function DetalleRow({
  index,
  almacenId,
  control,
  register,
  setValue,
  onRemove,
  onSplitLots,
  canRemove,
  isDuplicate,
  isHighlighted,
  issues,
  showRequiredErrors,
  stockMedicamentos,
  isPriceUnlocked,
  onTogglePriceUnlock,
}: DetalleRowProps) {
  const {
    currentProductoId,
    descuentoTipo,
    subtotal,
    selectedMed,
    lotes,
    stockDisponible,
    productoError,
    cantidadError,
    loteError,
    descuentoError,
    handleMedicineChange,
  } = useDetalleItemState({
    index,
    control,
    setValue,
    onRemove,
    canRemove,
    issues,
    showRequiredErrors,
    stockMedicamentos,
  });

  const hasVisibleError = Boolean(
    productoError || cantidadError || loteError || descuentoError
  );

  return (
    <tr
      id={`detalle-row-${index}`}
      className={cn(
        "group align-middle hover:bg-muted/40 transition-colors border-b border-border/40 last:border-0 h-8",
        isDuplicate && "bg-amber-500/5 hover:bg-amber-500/10",
        hasVisibleError && "bg-destructive/5 hover:bg-destructive/10",
        isHighlighted && "bg-teal-500/15 ring-1 ring-teal-500/30"
      )}
    >
      {/* Index */}
      <td className="px-1 py-0.5 text-center text-muted-foreground font-mono text-[10px] w-6 shrink-0">
        <span
          className={cn(
            "size-4.5 rounded inline-flex items-center justify-center bg-teal-500/10 text-teal-700 dark:text-teal-300 text-[9px] font-bold",
            hasVisibleError && "bg-destructive/15 text-destructive font-bold"
          )}
        >
          {index + 1}
        </span>
      </td>

      {/* Medicamento / Insumo */}
      <td className="px-1.5 py-0.5 min-w-[210px]">
        <Controller
          name={`detalles.${index}.productoId`}
          control={control}
          render={({ field, fieldState }) => (
            <MedicamentoAutocomplete
              id={`detalle-med-${index}`}
              almacenId={almacenId}
              value={field.value}
              onValueChange={(val, med) => {
                field.onChange(val || 0);
                handleMedicineChange(med ?? null);
              }}
              error={Boolean(fieldState.error) || Boolean(productoError)}
              placeholder={
                !almacenId
                  ? "Seleccione almacén..."
                  : "Buscar medicamento o insumo..."
              }
              className="h-6.5 text-[11px] font-medium"
            />
          )}
        />
      </td>

      {/* Lote */}
      <LoteCell
        index={index}
        control={control}
        lotes={lotes}
        currentProductoId={currentProductoId}
        loteError={loteError}
        onSplitLots={onSplitLots}
      />

      {/* Stock Disponible */}
      <td className="px-1 py-0.5 w-12 text-center">
        <Badge
          variant="outline"
          className={cn(
            "font-mono text-[9px] px-1 py-0 h-4.5 font-bold tabular-nums border",
            getStockBadgeClass(stockDisponible)
          )}
          title={
            (selectedMed?.stockReservado ?? 0) > 0
              ? `Físico: ${selectedMed?.stockFisico ?? stockDisponible} · Reservado: ${selectedMed?.stockReservado}`
              : undefined
          }
        >
          {stockDisponible}
        </Badge>
      </td>

      {/* Cantidad */}
      <td className="px-1 py-0.5 w-14 text-center">
        <Input
          type="number"
          step="any"
          min="1"
          onWheel={blurOnWheel}
          {...register(`detalles.${index}.cantidad`, {
            valueAsNumber: true,
          })}
          placeholder="1"
          aria-invalid={Boolean(cantidadError)}
          className={cn(
            "h-6.5 text-[11px] font-mono text-center font-bold px-1 w-11 mx-auto [appearance:textfield] [&::-webkit-outer-spin-button]:appearance-none [&::-webkit-inner-spin-button]:appearance-none",
            cantidadError &&
              "border-destructive text-destructive font-bold focus-visible:ring-destructive"
          )}
        />
      </td>

      {/* Precio Unitario */}
      <PrecioCell
        index={index}
        register={register}
        isPriceUnlocked={isPriceUnlocked}
        onTogglePriceUnlock={onTogglePriceUnlock}
      />

      {/* Descuento */}
      <DescuentoCell
        index={index}
        register={register}
        setValue={setValue}
        descuentoTipo={descuentoTipo}
        descuentoError={descuentoError}
      />

      {/* Subtotal */}
      <td className="px-1.5 py-0.5 w-20 text-right">
        <span className="font-mono text-[11px] font-bold text-teal-600 dark:text-teal-400 tabular-nums whitespace-nowrap">
          Bs.{formatBs(subtotal)}
        </span>
      </td>

      {/* Acciones */}
      <td className="px-0.5 py-0.5 text-center w-6">
        <Button
          type="button"
          variant="ghost"
          size="icon"
          onClick={onRemove}
          disabled={!canRemove}
          title={
            canRemove
              ? "Eliminar artículo de la orden"
              : "Mínimo 1 artículo requerido"
          }
          className="size-5.5 text-muted-foreground hover:text-destructive hover:bg-destructive/10 cursor-pointer disabled:opacity-20 disabled:cursor-not-allowed transition-colors rounded p-0 mx-auto"
        >
          <Trash2 className="size-3" />
          <span className="sr-only">Eliminar</span>
        </Button>
      </td>
    </tr>
  );
}
