"use client";

import * as React from "react";
import { ArrowLeftRight, BedDouble, Eye, LogOut, Pill, Plus, ReceiptText, Stethoscope } from "lucide-react";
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
import { formatDatetime } from "../../shared/format";
import { useInternaciones } from "../hooks/use-internaciones";
import type { InternacionResponse } from "../types/internacion.types";
import {
  EmergenciaCuentaDialog,
  EmergenciaInsumosDialog,
  EmergenciaServiciosDialog,
  type CuentaEmergenciaRef,
} from "../../emergencia";
import { InternacionDetalleDialog } from "./internacion-detalle-dialog";
import {
  AltaDialog,
  IngresoDialog,
  TrasladoDialog,
} from "./internacion-dialogs";

type Vista = "activa" | "alta";

const VISTAS: Array<{ key: Vista; label: string }> = [
  { key: "activa", label: "Internados" },
  { key: "alta", label: "Altas" },
];

export function InternacionModuleView() {
  const [vista, setVista] = React.useState<Vista>("activa");
  const [page, setPage] = React.useState(1);
  const [pageSize, setPageSize] = React.useState(10);
  const [search, setSearch] = React.useState("");

  const [ingresoOpen, setIngresoOpen] = React.useState(false);
  const [detalleId, setDetalleId] = React.useState<number | null>(null);
  // Cuenta de la emergencia de origen: sigue abierta mientras dure la internación.
  const [cuenta, setCuenta] = React.useState<{ tipo: "servicios" | "insumos" | "cuenta"; ref: CuentaEmergenciaRef } | null>(null);
  const abrirCuenta = (tipo: "servicios" | "insumos" | "cuenta", i: InternacionResponse) => {
    if (i.emergenciaId == null) return;
    setCuenta({
      tipo,
      ref: { id: i.emergenciaId, numero: i.emergenciaNumero ?? i.numero, pacienteNombre: i.pacienteNombre, admiteCargos: i.estado === "activa" },
    });
  };
  const [trasladando, setTrasladando] = React.useState<InternacionResponse | null>(null);
  const [dandoAlta, setDandoAlta] = React.useState<InternacionResponse | null>(null);

  const { data, isLoading } = useInternaciones({
    page,
    pageSize,
    search: search || undefined,
    estado: vista,
  });

  const items = React.useMemo(() => data?.items ?? [], [data]);

  return (
    <div className="flex flex-col gap-3 w-full animate-in fade-in-50 duration-300">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 bg-card px-4 py-2.5 rounded-xl border border-border/70 shadow-2xs">
        <div className="flex items-center gap-2.5">
          <div className="size-8.5 rounded-lg bg-primary/10 text-primary flex items-center justify-center border border-primary/20 shrink-0">
            <BedDouble className="size-4.5" />
          </div>
          <div>
            <h1 className="text-base font-bold tracking-tight">Internación</h1>
            <p className="text-[11px] text-muted-foreground">
              Ingresos, traslados, altas y notas de enfermería.
            </p>
          </div>
        </div>
        <div className="flex items-center gap-2 self-end sm:self-auto">
          <Button size="sm" className="h-8 px-3.5 text-xs gap-1.5" onClick={() => setIngresoOpen(true)}>
            <Plus className="size-3.5" />
            Nuevo ingreso
          </Button>
        </div>
      </div>

      <div className="flex flex-col sm:flex-row items-stretch sm:items-center justify-between gap-2.5">
        <div className="flex items-center gap-1.5">
          {VISTAS.map((v) => (
            <button
              key={v.key}
              type="button"
              onClick={() => {
                setVista(v.key);
                setPage(1);
              }}
              className={cn(
                "inline-flex items-center px-3 py-1 rounded-full text-xs font-semibold transition-all cursor-pointer",
                vista === v.key
                  ? "bg-primary text-primary-foreground shadow-xs"
                  : "bg-muted/70 text-muted-foreground hover:bg-muted hover:text-foreground"
              )}
            >
              {v.label}
            </button>
          ))}
        </div>
        <div className="w-full sm:w-72">
          <SearchInput
            value={search}
            onChange={(v) => {
              setSearch(v);
              setPage(1);
            }}
            placeholder="Buscar por paciente, HC, cama..."
            className="h-8 text-xs bg-background"
          />
        </div>
      </div>

      <>
          <div className="rounded-xl border border-border/70 bg-card overflow-x-auto">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Número</TableHead>
                  <TableHead>Paciente</TableHead>
                  <TableHead>Cama</TableHead>
                  <TableHead>Ingreso</TableHead>
                  <TableHead>{vista === "alta" ? "Alta" : "Motivo"}</TableHead>
                  <TableHead className="text-right">Acciones</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {isLoading ? (
                  Array.from({ length: 4 }).map((_, i) => (
                    <TableRow key={i}>
                      <TableCell colSpan={6}><Skeleton className="h-5 w-full" /></TableCell>
                    </TableRow>
                  ))
                ) : items.length === 0 ? (
                  <TableRow>
                    <TableCell colSpan={6} className="text-center text-sm text-muted-foreground py-8">
                      {vista === "activa" ? "No hay pacientes internados." : "No hay altas registradas."}
                    </TableCell>
                  </TableRow>
                ) : (
                  items.map((i) => (
                    <TableRow key={i.id}>
                      <TableCell className="font-mono text-xs">{i.numero}</TableCell>
                      <TableCell>
                        <div className="text-xs font-semibold">{i.pacienteNombre}</div>
                        <div className="text-[11px] text-muted-foreground">HC {i.numeroHistoriaClinica}</div>
                      </TableCell>
                      <TableCell className="text-xs">
                        {i.camaCodigo}
                        {i.camaUbicacion ? ` · ${i.camaUbicacion}` : ""}
                      </TableCell>
                      <TableCell className="text-xs">{formatDatetime(i.fechaIngreso)}</TableCell>
                      <TableCell className="text-xs max-w-64 truncate">
                        {vista === "alta" ? `${formatDatetime(i.fechaAlta)} · ${i.motivoAlta ?? ""}` : i.motivoIngreso}
                      </TableCell>
                      <TableCell className="text-right">
                        <div className="inline-flex gap-1.5">
                          <Button size="sm" variant="outline" className="h-7 px-2 text-xs gap-1" onClick={() => setDetalleId(i.id)}>
                            <Eye className="size-3.5" />
                            {i.estado === "activa" ? "Notas" : "Detalle"}
                          </Button>
                          {i.emergenciaId != null && (
                            <>
                              {i.estado === "activa" && (
                                <>
                                  <Button size="sm" variant="outline" className="h-7 px-2 text-xs gap-1" onClick={() => abrirCuenta("servicios", i)}>
                                    <Stethoscope className="size-3.5" />
                                    Servicios
                                  </Button>
                                  <Button size="sm" variant="outline" className="h-7 px-2 text-xs gap-1" onClick={() => abrirCuenta("insumos", i)}>
                                    <Pill className="size-3.5" />
                                    Insumos
                                  </Button>
                                </>
                              )}
                              <Button size="sm" variant="outline" className="h-7 px-2 text-xs gap-1" onClick={() => abrirCuenta("cuenta", i)}>
                                <ReceiptText className="size-3.5" />
                                Cuenta
                              </Button>
                            </>
                          )}
                          {i.estado === "activa" && (
                            <>
                              <Button size="sm" variant="outline" className="h-7 px-2 text-xs gap-1" onClick={() => setTrasladando(i)}>
                                <ArrowLeftRight className="size-3.5" />
                                Trasladar
                              </Button>
                              <Button size="sm" className="h-7 px-2 text-xs gap-1" onClick={() => setDandoAlta(i)}>
                                <LogOut className="size-3.5" />
                                Alta
                              </Button>
                            </>
                          )}
                        </div>
                      </TableCell>
                    </TableRow>
                  ))
                )}
              </TableBody>
            </Table>
          </div>
          <DataTablePagination
            totalItems={data?.totalItems ?? 0}
            currentPage={page}
            pageSize={pageSize}
            onPageChange={setPage}
            onPageSizeChange={(s) => {
              setPageSize(s);
              setPage(1);
            }}
            isLoading={isLoading}
            itemLabel="internaciones"
          />
      </>

      {ingresoOpen && <IngresoDialog open onOpenChange={setIngresoOpen} />}
      {cuenta?.tipo === "servicios" && (
        <EmergenciaServiciosDialog open onOpenChange={(o) => !o && setCuenta(null)} emergencia={cuenta.ref} />
      )}
      {cuenta?.tipo === "insumos" && (
        <EmergenciaInsumosDialog open onOpenChange={(o) => !o && setCuenta(null)} emergencia={cuenta.ref} />
      )}
      {cuenta?.tipo === "cuenta" && (
        <EmergenciaCuentaDialog open onOpenChange={(o) => !o && setCuenta(null)} emergencia={cuenta.ref} />
      )}
      {detalleId != null && <InternacionDetalleDialog internacionId={detalleId} onClose={() => setDetalleId(null)} />}
      {trasladando && (
        <TrasladoDialog open onOpenChange={(o) => !o && setTrasladando(null)} internacion={trasladando} />
      )}
      {dandoAlta && (
        <AltaDialog open onOpenChange={(o) => !o && setDandoAlta(null)} internacion={dandoAlta} />
      )}
    </div>
  );
}
