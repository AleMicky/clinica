"use client";

import * as React from "react";
import { Ban, CheckCircle2, Landmark, Plus, RefreshCw } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { DataTablePagination, SearchInput } from "@/components/shared";
import { cn } from "@/lib/utils";
import { useLiquidaciones } from "../hooks/use-liquidaciones";
import type {
  EstadoLiquidacion,
  LiquidacionResponse,
} from "../types/liquidacion.types";
import {
  AnularLiquidacionDialog,
  LiquidarDialog,
  NuevaLiquidacionDialog,
} from "./liquidacion-dialogs";
import { formatCurrency, formatDatetime } from "./liquidacion-format";

type Filtro = "todas" | EstadoLiquidacion;

const FILTROS: Array<{ key: Filtro; label: string }> = [
  { key: "todas", label: "Todas" },
  { key: "pendiente", label: "Pendientes" },
  { key: "liquidada", label: "Liquidadas" },
  { key: "anulada", label: "Anuladas" },
];

const ESTADO_STYLES: Record<EstadoLiquidacion, { label: string; className: string }> = {
  pendiente: {
    label: "Pendiente",
    className: "bg-amber-500/10 text-amber-700 dark:text-amber-400 border-amber-500/30",
  },
  liquidada: {
    label: "Liquidada",
    className: "bg-emerald-500/10 text-emerald-700 dark:text-emerald-400 border-emerald-500/30",
  },
  anulada: {
    label: "Anulada",
    className: "bg-rose-500/10 text-rose-700 dark:text-rose-400 border-rose-500/30",
  },
};

export function LiquidacionModuleView() {
  const [page, setPage] = React.useState(1);
  const [pageSize, setPageSize] = React.useState(10);
  const [search, setSearch] = React.useState("");
  const [debouncedSearch, setDebouncedSearch] = React.useState("");
  const [filtro, setFiltro] = React.useState<Filtro>("todas");

  const [nuevaOpen, setNuevaOpen] = React.useState(false);
  const [liquidando, setLiquidando] = React.useState<LiquidacionResponse | null>(null);
  const [anulando, setAnulando] = React.useState<LiquidacionResponse | null>(null);

  React.useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedSearch(search);
      setPage(1);
    }, 300);
    return () => clearTimeout(timer);
  }, [search]);

  const { data, isLoading, refetch, isFetching } = useLiquidaciones({
    page,
    pageSize,
    search: debouncedSearch || undefined,
    estado: filtro === "todas" ? undefined : filtro,
  });

  const items = React.useMemo(() => data?.items ?? [], [data]);
  const totalItems = data?.totalItems ?? 0;

  return (
    <div className="flex flex-col gap-3 w-full animate-in fade-in-50 duration-300">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 bg-card px-4 py-2.5 rounded-xl border border-border/70 shadow-2xs">
        <div className="flex items-center gap-2.5">
          <div className="size-8.5 rounded-lg bg-primary/10 text-primary flex items-center justify-center border border-primary/20 shrink-0">
            <Landmark className="size-4.5" />
          </div>
          <div>
            <h1 className="text-base font-bold text-foreground tracking-tight">
              Liquidaciones de Caja
            </h1>
            <p className="text-[11px] text-muted-foreground">
              Entrega a tesorería del efectivo de turnos cerrados y arqueados.
            </p>
          </div>
        </div>
        <div className="flex items-center gap-2 self-end sm:self-auto">
          <Button
            variant="outline"
            size="sm"
            onClick={() => refetch()}
            disabled={isFetching}
            className="h-8 px-2.5 text-xs gap-1.5"
          >
            <RefreshCw className={cn("size-3.5", isFetching && "animate-spin")} />
            <span className="hidden md:inline">Actualizar</span>
          </Button>
          <Button size="sm" onClick={() => setNuevaOpen(true)} className="h-8 px-3.5 text-xs gap-1.5">
            <Plus className="size-3.5" />
            Nueva liquidación
          </Button>
        </div>
      </div>

      <div className="flex flex-col sm:flex-row items-stretch sm:items-center justify-between gap-2.5">
        <div className="flex items-center gap-1.5 overflow-x-auto">
          {FILTROS.map((f) => (
            <button
              key={f.key}
              type="button"
              onClick={() => {
                setFiltro(f.key);
                setPage(1);
              }}
              className={cn(
                "inline-flex items-center px-3 py-1 rounded-full text-xs font-semibold transition-all cursor-pointer",
                filtro === f.key
                  ? "bg-primary text-primary-foreground shadow-xs"
                  : "bg-muted/70 text-muted-foreground hover:bg-muted hover:text-foreground"
              )}
            >
              {f.label}
            </button>
          ))}
        </div>
        <div className="w-full sm:w-72">
          <SearchInput
            value={search}
            onChange={setSearch}
            placeholder="Buscar por número, caja..."
            className="h-8 text-xs bg-background"
          />
        </div>
      </div>

      <div className="rounded-xl border border-border/70 bg-card overflow-x-auto">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Número</TableHead>
              <TableHead>Caja / Cajero</TableHead>
              <TableHead>Cierre del turno</TableHead>
              <TableHead className="text-right">Arqueado</TableHead>
              <TableHead className="text-right">Recibido</TableHead>
              <TableHead className="text-right">Diferencia</TableHead>
              <TableHead>Estado</TableHead>
              <TableHead className="text-right">Acciones</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {isLoading ? (
              Array.from({ length: 4 }).map((_, i) => (
                <TableRow key={i}>
                  <TableCell colSpan={8}>
                    <Skeleton className="h-5 w-full" />
                  </TableCell>
                </TableRow>
              ))
            ) : items.length === 0 ? (
              <TableRow>
                <TableCell colSpan={8} className="text-center text-sm text-muted-foreground py-8">
                  No hay liquidaciones para el filtro seleccionado.
                </TableCell>
              </TableRow>
            ) : (
              items.map((l) => {
                const estado = ESTADO_STYLES[l.estado];
                const diferencia = Number(l.diferencia ?? 0);
                return (
                  <TableRow key={l.id}>
                    <TableCell className="font-mono text-xs">{l.numero}</TableCell>
                    <TableCell>
                      <div className="text-xs font-semibold">{l.cajaNombre}</div>
                      <div className="text-[11px] text-muted-foreground">
                        {l.cajeroNombre || "Sin cajero"}
                      </div>
                    </TableCell>
                    <TableCell className="text-xs">{formatDatetime(l.fechaHoraCierre)}</TableCell>
                    <TableCell className="text-right text-xs">{formatCurrency(l.montoArqueado)}</TableCell>
                    <TableCell className="text-right text-xs">
                      {l.montoRecibido == null ? "-" : formatCurrency(l.montoRecibido)}
                    </TableCell>
                    <TableCell
                      className={cn(
                        "text-right text-xs font-semibold",
                        l.diferencia != null && Math.abs(diferencia) >= 0.001 && "text-rose-600"
                      )}
                    >
                      {l.diferencia == null ? "-" : formatCurrency(diferencia)}
                    </TableCell>
                    <TableCell>
                      <Badge variant="outline" className={cn("text-[10px]", estado.className)}>
                        {estado.label}
                      </Badge>
                    </TableCell>
                    <TableCell className="text-right">
                      <div className="inline-flex gap-1.5">
                        {l.estado === "pendiente" && (
                          <Button size="sm" className="h-7 px-2 text-xs gap-1" onClick={() => setLiquidando(l)}>
                            <CheckCircle2 className="size-3.5" />
                            Liquidar
                          </Button>
                        )}
                        {l.estado !== "anulada" && (
                          <Button
                            size="sm"
                            variant="outline"
                            className="h-7 px-2 text-xs gap-1 text-rose-600"
                            onClick={() => setAnulando(l)}
                          >
                            <Ban className="size-3.5" />
                            Anular
                          </Button>
                        )}
                      </div>
                    </TableCell>
                  </TableRow>
                );
              })
            )}
          </TableBody>
        </Table>
      </div>

      <DataTablePagination
        totalItems={totalItems}
        currentPage={page}
        pageSize={pageSize}
        onPageChange={setPage}
        onPageSizeChange={(size) => {
          setPageSize(size);
          setPage(1);
        }}
        isLoading={isLoading}
        itemLabel="liquidaciones"
      />

      {nuevaOpen && <NuevaLiquidacionDialog open onOpenChange={setNuevaOpen} />}
      {liquidando && (
        <LiquidarDialog
          open
          onOpenChange={(o) => !o && setLiquidando(null)}
          liquidacion={liquidando}
        />
      )}
      {anulando && (
        <AnularLiquidacionDialog
          open
          onOpenChange={(o) => !o && setAnulando(null)}
          liquidacion={anulando}
        />
      )}
    </div>
  );
}
