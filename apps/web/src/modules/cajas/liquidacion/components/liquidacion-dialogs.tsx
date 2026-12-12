"use client";

import * as React from "react";
import { Ban, CheckCircle2, Plus } from "lucide-react";
import { toast } from "sonner";
import { FormDialog } from "@/components/shared";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { getApiErrorMessage } from "@/lib/api/api-error";
import {
  useAnularLiquidacion,
  useCrearLiquidacion,
  useLiquidarLiquidacion,
  useTurnosPorLiquidar,
} from "../hooks/use-liquidaciones";
import type { LiquidacionResponse } from "../types/liquidacion.types";
import { formatCurrency, formatDatetime } from "./liquidacion-format";

interface DialogBaseProps {
  readonly open: boolean;
  readonly onOpenChange: (open: boolean) => void;
}

export function NuevaLiquidacionDialog({ open, onOpenChange }: DialogBaseProps) {
  const { data: turnos = [], isLoading } = useTurnosPorLiquidar(open);
  const crear = useCrearLiquidacion();
  const [turnoId, setTurnoId] = React.useState("");
  const [observacion, setObservacion] = React.useState("");

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!turnoId) {
      toast.error("Seleccione un turno de caja.");
      return;
    }
    try {
      const liq = await crear.mutateAsync({
        turnoCajaId: Number(turnoId),
        observacion: observacion.trim() || null,
      });
      toast.success(`Liquidación ${liq.numero} creada.`);
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title="Nueva liquidación"
      description="Seleccione un turno cerrado y arqueado pendiente de liquidar."
      icon={Plus}
      size="lg"
      onSubmit={handleSubmit}
      isSubmitting={crear.isPending}
      submitLabel="Crear liquidación"
    >
      <div className="space-y-3">
        <div className="space-y-1.5">
          <Label htmlFor="liq-turno">Turno de caja</Label>
          <select
            id="liq-turno"
            value={turnoId}
            onChange={(e) => setTurnoId(e.target.value)}
            disabled={isLoading}
            className="h-9 w-full rounded-md border border-input bg-background px-2 text-sm"
          >
            <option value="">
              {isLoading
                ? "Cargando..."
                : turnos.length === 0
                  ? "No hay turnos pendientes de liquidar"
                  : "Seleccione un turno"}
            </option>
            {turnos.map((t) => (
              <option key={t.turnoCajaId} value={t.turnoCajaId}>
                {t.cajaNombre} · {t.cajeroNombre || "Sin cajero"} ·{" "}
                {formatDatetime(t.fechaHoraCierre)} · {formatCurrency(t.montoArqueado)}
              </option>
            ))}
          </select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="liq-obs">Observación</Label>
          <Textarea
            id="liq-obs"
            value={observacion}
            onChange={(e) => setObservacion(e.target.value)}
            maxLength={500}
            rows={3}
          />
        </div>
      </div>
    </FormDialog>
  );
}

interface LiquidarDialogProps extends DialogBaseProps {
  readonly liquidacion: LiquidacionResponse;
}

export function LiquidarDialog({ open, onOpenChange, liquidacion }: LiquidarDialogProps) {
  const liquidar = useLiquidarLiquidacion();
  const [monto, setMonto] = React.useState(String(liquidacion.montoArqueado));
  const [observacion, setObservacion] = React.useState("");

  const montoNum = Number(monto);
  const diferencia = Number.isFinite(montoNum) ? montoNum - liquidacion.montoArqueado : 0;

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!Number.isFinite(montoNum) || montoNum < 0) {
      toast.error("Ingrese un monto recibido válido.");
      return;
    }
    try {
      await liquidar.mutateAsync({
        id: liquidacion.id,
        data: { montoRecibido: montoNum, observacion: observacion.trim() || null },
      });
      toast.success(`Liquidación ${liquidacion.numero} confirmada.`);
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={`Liquidar ${liquidacion.numero}`}
      description={`${liquidacion.cajaNombre} · ${liquidacion.cajeroNombre || "Sin cajero"}`}
      icon={CheckCircle2}
      size="md"
      onSubmit={handleSubmit}
      isSubmitting={liquidar.isPending}
      submitLabel="Confirmar liquidación"
    >
      <div className="space-y-3">
        <p className="text-sm text-muted-foreground">
          Monto arqueado: <strong>{formatCurrency(liquidacion.montoArqueado)}</strong>
        </p>
        <div className="space-y-1.5">
          <Label htmlFor="liq-monto">Monto recibido</Label>
          <Input
            id="liq-monto"
            type="number"
            min={0}
            step="0.01"
            value={monto}
            onChange={(e) => setMonto(e.target.value)}
          />
          <p className="text-xs text-muted-foreground">
            Diferencia: <strong>{formatCurrency(diferencia)}</strong>
          </p>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="liq-obs2">Observación</Label>
          <Textarea
            id="liq-obs2"
            value={observacion}
            onChange={(e) => setObservacion(e.target.value)}
            maxLength={500}
            rows={2}
          />
        </div>
      </div>
    </FormDialog>
  );
}

interface AnularDialogProps extends DialogBaseProps {
  readonly liquidacion: LiquidacionResponse;
}

export function AnularLiquidacionDialog({ open, onOpenChange, liquidacion }: AnularDialogProps) {
  const anular = useAnularLiquidacion();
  const [motivo, setMotivo] = React.useState("");

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!motivo.trim()) {
      toast.error("El motivo de anulación es obligatorio.");
      return;
    }
    try {
      await anular.mutateAsync({ id: liquidacion.id, data: { motivo: motivo.trim() } });
      toast.success(`Liquidación ${liquidacion.numero} anulada.`);
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={`Anular ${liquidacion.numero}`}
      description="El turno quedará disponible para volver a liquidarse."
      icon={Ban}
      size="md"
      onSubmit={handleSubmit}
      isSubmitting={anular.isPending}
      submitLabel="Anular"
      submitVariant="destructive"
    >
      <div className="space-y-1.5">
        <Label htmlFor="liq-motivo">Motivo</Label>
        <Textarea
          id="liq-motivo"
          value={motivo}
          onChange={(e) => setMotivo(e.target.value)}
          maxLength={500}
          rows={3}
        />
      </div>
    </FormDialog>
  );
}
