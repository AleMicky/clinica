"use client";

import * as React from "react";
import { CalendarDays, CheckCircle2, ClipboardPlus, HeartPulse, Pill, Play, ReceiptText, Siren, Stethoscope } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Skeleton } from "@/components/ui/skeleton";
import { DataTablePagination, SearchInput } from "@/components/shared";
import { cn } from "@/lib/utils";
import { useAuth } from "@/providers/auth-provider";
import { toast } from "sonner";
import { getApiErrorMessage } from "@/lib/api/api-error";
import { formatDatetime } from "../../shared/format";
import { useEmergencias, useIniciarAtencion } from "../hooks/use-emergencias";
import {
  ESTADOS_EMERGENCIA,
  type EmergenciaResponse,
} from "../types/emergencia.types";
import {
  CerrarEmergenciaDialog,
  NuevaEmergenciaDialog,
} from "./emergencia-dialogs";
import { cuentaRefDeEmergencia } from "./emergencia-insumos.logic";
import { EmergenciaCuentaDialog } from "./emergencia-cuenta-dialog";
import { EmergenciaInsumosDialog } from "./emergencia-insumos-dialog";
import { EmergenciaServiciosDialog } from "./emergencia-servicios-dialog";

type Vista = "cola" | "historial";

function isoLocal(d: Date): string {
  const p = (n: number) => String(n).padStart(2, "0");
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`;
}

const PRESETS: { label: string; rango: () => [string, string] }[] = [
  { label: "Hoy", rango: () => [isoLocal(new Date()), isoLocal(new Date())] },
  {
    label: "Ayer",
    rango: () => {
      const y = new Date();
      y.setDate(y.getDate() - 1);
      return [isoLocal(y), isoLocal(y)];
    },
  },
  {
    label: "Este mes",
    rango: () => {
      const n = new Date();
      return [isoLocal(new Date(n.getFullYear(), n.getMonth(), 1)), isoLocal(n)];
    },
  },
  { label: "Todo", rango: () => ["", ""] },
];

function minutosEnEspera(desde: string): number {
  return Math.max(0, Math.floor((Date.now() - new Date(desde).getTime()) / 60000));
}

export function EmergenciaModuleView() {
  const [vista, setVista] = React.useState<Vista>("cola");
  const [page, setPage] = React.useState(1);
  const [pageSize, setPageSize] = React.useState(10);
  const [search, setSearch] = React.useState("");
  const [fechaDesde, setFechaDesde] = React.useState("");
  const [fechaHasta, setFechaHasta] = React.useState("");

  // Admin ve todo por defecto; el resto el servidor lo limita a su sesión.
  const { hasAnyRole } = useAuth();
  const esAdmin = hasAnyRole(["ADMINISTRADOR", "ADMIN"]);
  const [soloPropio, setSoloPropio] = React.useState(false);

  const [nuevaOpen, setNuevaOpen] = React.useState(false);
  const [cerrando, setCerrando] = React.useState<EmergenciaResponse | null>(null);
  const [insumosDe, setInsumosDe] = React.useState<EmergenciaResponse | null>(null);
  const [serviciosDe, setServiciosDe] = React.useState<EmergenciaResponse | null>(null);
  const [cuentaDe, setCuentaDe] = React.useState<EmergenciaResponse | null>(null);

  const aplicarRango = (desde: string, hasta: string) => {
    setFechaDesde(desde);
    setFechaHasta(hasta);
    setPage(1);
  };

  const iniciar = useIniciarAtencion();
  const esCola = vista === "cola";

  const { data, isLoading } = useEmergencias({
    page,
    pageSize,
    search: search || undefined,
    soloActivas: esCola,
    soloPropio: esAdmin && soloPropio ? true : undefined,
    fechaDesde: !esCola && fechaDesde ? fechaDesde : undefined,
    fechaHasta: !esCola && fechaHasta ? fechaHasta : undefined,
  });
  const items = React.useMemo(() => data?.items ?? [], [data]);

  const handleIniciar = async (e: EmergenciaResponse) => {
    try {
      await iniciar.mutateAsync(e.id);
      toast.success(`Atención iniciada: ${e.pacienteNombre}.`);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <div className="flex flex-col gap-3 w-full animate-in fade-in-50 duration-300">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 bg-card px-4 py-2.5 rounded-xl border border-border/70 shadow-2xs">
        <div className="flex items-center gap-2.5">
          <div className="size-8.5 rounded-lg bg-red-500/10 text-red-600 flex items-center justify-center border border-red-500/20 shrink-0">
            <Siren className="size-4.5" />
          </div>
          <div>
            <h1 className="text-base font-bold tracking-tight">Emergencias</h1>
            <p className="text-[11px] text-muted-foreground">
              Atención de pacientes. La cola se ordena por hora de llegada.
            </p>
          </div>
        </div>
        <Button size="sm" className="h-8 px-3.5 text-xs gap-1.5 self-end sm:self-auto" onClick={() => setNuevaOpen(true)}>
          <ClipboardPlus className="size-3.5" />
          Nueva emergencia
        </Button>
      </div>

      <div className="flex flex-col sm:flex-row items-stretch sm:items-center justify-between gap-2.5">
        <div className="flex items-center gap-1.5">
          {(["cola", "historial"] as const).map((v) => (
            <button
              key={v}
              type="button"
              onClick={() => {
                setVista(v);
                setPage(1);
              }}
              className={cn(
                "inline-flex items-center px-3 py-1 rounded-full text-xs font-semibold transition-all cursor-pointer",
                vista === v
                  ? "bg-primary text-primary-foreground shadow-xs"
                  : "bg-muted/70 text-muted-foreground hover:bg-muted hover:text-foreground"
              )}
            >
              {v === "cola" ? "Cola activa" : "Historial"}
            </button>
          ))}
        </div>
        <div className="flex flex-wrap items-center gap-2">
        {esAdmin && (
          <div className="inline-flex items-center gap-1 p-0.5 bg-muted/40 rounded-xl">
            {([false, true] as const).map((propio) => (
              <button
                key={String(propio)}
                type="button"
                onClick={() => {
                  setSoloPropio(propio);
                  setPage(1);
                }}
                className={cn(
                  "px-2.5 py-1 rounded-lg text-[11px] font-semibold transition-all cursor-pointer",
                  soloPropio === propio
                    ? "bg-primary text-primary-foreground shadow-xs"
                    : "text-muted-foreground hover:text-foreground"
                )}
              >
                {propio ? "Mis registros" : "Todos"}
              </button>
            ))}
          </div>
        )}
        <div className="w-full sm:w-72">
          <SearchInput
            value={search}
            onChange={(v) => {
              setSearch(v);
              setPage(1);
            }}
            placeholder="Buscar por paciente, HC, motivo..."
            className="h-8 text-xs bg-background"
          />
        </div>
        </div>
      </div>

      {!esCola && (
        <div className="flex flex-wrap items-center gap-2 bg-card px-3 py-2 rounded-xl border border-border/70 shadow-2xs">
          <CalendarDays className="size-3.5 text-primary" />
          <span className="text-[11px] font-semibold text-muted-foreground">Período:</span>
          <div className="inline-flex items-center gap-1 p-0.5 bg-muted/40 rounded-xl">
            {PRESETS.map((p) => {
              const [d, h] = p.rango();
              const activo = fechaDesde === d && fechaHasta === h;
              return (
                <button
                  key={p.label}
                  type="button"
                  onClick={() => aplicarRango(d, h)}
                  className={cn(
                    "px-2.5 py-1 rounded-lg text-[11px] font-semibold transition-all cursor-pointer",
                    activo ? "bg-primary text-primary-foreground shadow-xs" : "text-muted-foreground hover:text-foreground"
                  )}
                >
                  {p.label}
                </button>
              );
            })}
          </div>
          <div className="flex items-center gap-1.5 sm:ml-auto">
            <Input
              type="date"
              aria-label="Fecha desde"
              value={fechaDesde}
              max={fechaHasta || undefined}
              onChange={(e) => aplicarRango(e.target.value, fechaHasta)}
              className="h-8 w-36 text-xs bg-background"
            />
            <span className="text-xs text-muted-foreground">a</span>
            <Input
              type="date"
              aria-label="Fecha hasta"
              value={fechaHasta}
              min={fechaDesde || undefined}
              onChange={(e) => aplicarRango(fechaDesde, e.target.value)}
              className="h-8 w-36 text-xs bg-background"
            />
          </div>
        </div>
      )}

      {isLoading ? (
        <div className="space-y-2">
          {Array.from({ length: 3 }).map((_, i) => <Skeleton key={i} className="h-24 rounded-xl" />)}
        </div>
      ) : items.length === 0 ? (
        <div className="flex flex-col items-center justify-center p-10 text-center rounded-2xl border-2 border-dashed border-border/70 bg-card/50 gap-2">
          <HeartPulse className="size-6 text-muted-foreground" />
          <p className="text-sm text-muted-foreground">
            {esCola ? "No hay pacientes en espera ni en atención." : "No hay emergencias registradas."}
          </p>
        </div>
      ) : (
        <div className="space-y-2.5">
          {items.map((e) => {
            const activa = e.estado === "enEspera" || e.estado === "enAtencion";
            return (
              <div
                key={e.id}
                className="p-3.5 rounded-xl border border-border/70 bg-card flex flex-col lg:flex-row lg:items-center justify-between gap-3"
              >
                <div className="flex items-start gap-3 min-w-0 flex-1">
                  <div className="size-10 rounded-xl flex items-center justify-center shrink-0 border bg-red-500/10 text-red-600 border-red-500/20">
                    <HeartPulse className="size-5" />
                  </div>
                  <div className="min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="text-sm font-bold">{e.pacienteNombre}</span>
                      <span className="text-[11px] text-muted-foreground">HC {e.numeroHistoriaClinica}</span>
                      <Badge variant="outline" className="text-[10px]">
                        {ESTADOS_EMERGENCIA[e.estado]}
                      </Badge>
                    </div>
                    <p className="text-xs text-foreground/80 truncate">{e.motivoConsulta}</p>
                    <p className="text-[11px] text-muted-foreground">
                      {e.numero} · Ingreso {formatDatetime(e.fechaHoraIngreso)}
                      {activa && ` · ${minutosEnEspera(e.fechaHoraIngreso)} min`}
                    </p>
                    {!activa && e.conducta && (
                      <p className="text-[11px] text-muted-foreground">
                        Conducta: {e.conducta}
                        {e.internacionNumero && ` · Internación ${e.internacionNumero}`}
                      </p>
                    )}
                  </div>
                </div>

                <div className="flex flex-wrap gap-1.5 shrink-0">
                  <Button size="sm" variant="outline" className="h-7 px-2 text-xs gap-1" onClick={() => setServiciosDe(e)}>
                    <Stethoscope className="size-3.5" />
                    Servicios
                  </Button>
                  <Button size="sm" variant="outline" className="h-7 px-2 text-xs gap-1" onClick={() => setInsumosDe(e)}>
                    <Pill className="size-3.5" />
                    Insumos
                  </Button>
                  <Button size="sm" variant="outline" className="h-7 px-2 text-xs gap-1" onClick={() => setCuentaDe(e)}>
                    <ReceiptText className="size-3.5" />
                    Cuenta
                  </Button>
                  {activa && (
                    <>
                    {e.estado === "enEspera" ? (
                      <Button size="sm" className="h-7 px-2 text-xs gap-1" disabled={iniciar.isPending} onClick={() => handleIniciar(e)}>
                        <Play className="size-3.5" />
                        Iniciar atención
                      </Button>
                    ) : (
                      <Button size="sm" className="h-7 px-2 text-xs gap-1" onClick={() => setCerrando(e)}>
                        <CheckCircle2 className="size-3.5" />
                        Cerrar
                      </Button>
                    )}
                    </>
                  )}
                </div>
              </div>
            );
          })}
        </div>
      )}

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
        itemLabel="emergencias"
      />

      {nuevaOpen && <NuevaEmergenciaDialog open onOpenChange={setNuevaOpen} />}
      {serviciosDe && (
        <EmergenciaServiciosDialog open onOpenChange={(o) => !o && setServiciosDe(null)} emergencia={cuentaRefDeEmergencia(serviciosDe)} />
      )}
      {cuentaDe && (
        <EmergenciaCuentaDialog open onOpenChange={(o) => !o && setCuentaDe(null)} emergencia={cuentaDe} />
      )}
      {insumosDe && (
        <EmergenciaInsumosDialog open onOpenChange={(o) => !o && setInsumosDe(null)} emergencia={cuentaRefDeEmergencia(insumosDe)} />
      )}
      {cerrando && (
        <CerrarEmergenciaDialog
          open
          onOpenChange={(o) => !o && setCerrando(null)}
          emergencia={cerrando}
          // Con el alta o la derivación se muestra el detalle de la cuenta, listo para cobrar.
          onCerrada={(estado) => estado !== "internado" && setCuentaDe(cerrando)}
        />
      )}
    </div>
  );
}
