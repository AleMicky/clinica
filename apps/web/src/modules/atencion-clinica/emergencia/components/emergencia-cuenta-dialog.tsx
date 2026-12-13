"use client";

import * as React from "react";
import Link from "next/link";
import { Banknote, Printer, ReceiptText } from "lucide-react";
import { FormDialog } from "@/components/shared";
import { Badge } from "@/components/ui/badge";
import { Button, buttonVariants } from "@/components/ui/button";
import { cn } from "@/lib/utils";
import { formatDatetime } from "../../shared/format";
import { useEmergenciaCuenta } from "../hooks/use-emergencias";
import { ESTADOS_VENTA_CUENTA, type EmergenciaResponse } from "../types/emergencia.types";
import { htmlCuenta, imprimirHtml } from "./emergencia-cuenta.logic";

interface Props {
  readonly open: boolean;
  readonly onOpenChange: (open: boolean) => void;
  readonly emergencia: Pick<EmergenciaResponse, "id" | "numero" | "pacienteNombre">;
}

const bs = (n: number) => `Bs ${n.toFixed(2)}`;

/** Detalle de lo consumido en la emergencia y su cobro: se abre desde la tarjeta y al dar el alta. */
export function EmergenciaCuentaDialog({ open, onOpenChange, emergencia }: Props) {
  const { data: cuenta, isLoading } = useEmergenciaCuenta(emergencia.id, open);

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={`Cuenta · ${emergencia.pacienteNombre}`}
      description={emergencia.numero}
      icon={ReceiptText}
      size="3xl"
      showFooter={false}
    >
      {isLoading || !cuenta ? (
        <p className="text-xs text-muted-foreground">Cargando…</p>
      ) : (
        <div className="space-y-4">
          <div className="rounded-xl border border-border/70 divide-y divide-border/60">
            {cuenta.lineas.length === 0 && (
              <p className="p-3 text-xs text-muted-foreground">Aún no hay servicios ni insumos registrados.</p>
            )}
            {cuenta.lineas.map((l) => (
              <div key={`${l.tipo}-${l.id}`} className="flex items-center justify-between gap-3 p-2.5">
                <div className="min-w-0">
                  <p className="text-xs font-semibold truncate">
                    {l.descripcion} × {l.cantidad}
                  </p>
                  <p className="text-[11px] text-muted-foreground truncate">
                    {l.tipo === "servicio" ? "Servicio" : "Insumo"}
                    {l.referencia && ` · ${l.referencia}`} · {formatDatetime(l.fecha)} · {bs(l.precioUnitario)} c/u
                  </p>
                </div>
                <p className="text-sm font-semibold shrink-0">{bs(l.total)}</p>
              </div>
            ))}
          </div>

          <div className="ml-auto w-full sm:w-64 space-y-1 text-sm">
            <div className="flex justify-between text-muted-foreground">
              <span>Servicios</span>
              <span>{bs(cuenta.totalServicios)}</span>
            </div>
            <div className="flex justify-between text-muted-foreground">
              <span>Insumos</span>
              <span>{bs(cuenta.totalInsumos)}</span>
            </div>
            <div className="flex justify-between border-t pt-1 font-bold">
              <span>Total emergencia</span>
              <span>{bs(cuenta.total)}</span>
            </div>
            {cuenta.otrosCargos > 0 && (
              <>
                <div className="flex justify-between text-muted-foreground">
                  <span>Otros cargos (internación)</span>
                  <span>{bs(cuenta.otrosCargos)}</span>
                </div>
                <div className="flex justify-between border-t pt-1 font-bold">
                  <span>Total acumulado</span>
                  <span>{bs(cuenta.total + cuenta.otrosCargos)}</span>
                </div>
              </>
            )}
          </div>

          <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-border/70 p-3">
            <div className="text-xs">
              {cuenta.ventaNumero ? (
                <>
                  <p className="font-semibold">
                    Venta {cuenta.ventaNumero}{" "}
                    {cuenta.ventaEstado && (
                      <Badge variant="outline" className="ml-1 text-[10px]">
                        {ESTADOS_VENTA_CUENTA[cuenta.ventaEstado]}
                      </Badge>
                    )}
                  </p>
                  <p className="text-muted-foreground">Enviada a caja: el cobro se registra en Caja → Cobros.</p>
                </>
              ) : cuenta.total > 0 ? (
                <p className="text-muted-foreground">
                  {cuenta.estado === "enEspera" || cuenta.estado === "enAtencion"
                    ? "La cuenta se envía a caja al dar el alta."
                    : cuenta.estado === "internado"
                      ? `Continúa en la internación ${cuenta.internacionNumero ?? ""}: la cuenta se envía a caja al darle el alta de internación.`
                      : "Sin venta generada."}
                </p>
              ) : (
                <p className="text-muted-foreground">Sin cargos: no hay nada que cobrar.</p>
              )}
            </div>
            <div className="flex gap-2">
              <Button
                type="button"
                size="sm"
                variant="outline"
                className="h-8 gap-1"
                onClick={() => imprimirHtml(htmlCuenta(cuenta))}
              >
                <Printer className="size-3.5" />
                Imprimir
              </Button>
              {cuenta.ventaNumero && (
                <Link href="/caja/cobros" className={cn(buttonVariants({ size: "sm" }), "h-8 gap-1")}>
                  <Banknote className="size-3.5" />
                  Ir a cobrar
                </Link>
              )}
            </div>
          </div>
        </div>
      )}
    </FormDialog>
  );
}
