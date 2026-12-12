"use client";

import * as React from "react";
import { BedSingle, Pencil, Plus } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { cn } from "@/lib/utils";
import { useCamas } from "../hooks/use-internaciones";
import type { CamaResponse, EstadoCama } from "../types/internacion.types";
import { CamaDialog } from "./internacion-dialogs";

type Filtro = "todas" | EstadoCama;

const FILTROS: Array<{ key: Filtro; label: string }> = [
  { key: "todas", label: "Todas" },
  { key: "disponible", label: "Disponibles" },
  { key: "ocupada", label: "Ocupadas" },
  { key: "mantenimiento", label: "Mantenimiento" },
];

const CAMA_ESTILO: Record<EstadoCama, { label: string; className: string }> = {
  disponible: { label: "Disponible", className: "bg-emerald-500/10 text-emerald-700 dark:text-emerald-400 border-emerald-500/30" },
  ocupada: { label: "Ocupada", className: "bg-rose-500/10 text-rose-700 dark:text-rose-400 border-rose-500/30" },
  mantenimiento: { label: "Mantenimiento", className: "bg-amber-500/10 text-amber-700 dark:text-amber-400 border-amber-500/30" },
};

export function CamaModuleView() {
  const [filtro, setFiltro] = React.useState<Filtro>("todas");
  const [dialog, setDialog] = React.useState<{ cama: CamaResponse | null } | null>(null);

  const { data, isLoading } = useCamas();
  const camas = React.useMemo(() => data ?? [], [data]);

  const conteo = React.useMemo(() => {
    const c: Record<EstadoCama, number> = { disponible: 0, ocupada: 0, mantenimiento: 0 };
    camas.forEach((x) => {
      c[x.estado] += 1;
    });
    return c;
  }, [camas]);

  const visibles = filtro === "todas" ? camas : camas.filter((c) => c.estado === filtro);

  return (
    <div className="flex flex-col gap-3 w-full animate-in fade-in-50 duration-300">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 bg-card px-4 py-2.5 rounded-xl border border-border/70 shadow-2xs">
        <div className="flex items-center gap-2.5">
          <div className="size-8.5 rounded-lg bg-primary/10 text-primary flex items-center justify-center border border-primary/20 shrink-0">
            <BedSingle className="size-4.5" />
          </div>
          <div>
            <h1 className="text-base font-bold tracking-tight">Camas</h1>
            <p className="text-[11px] text-muted-foreground">
              {camas.length} registradas · {conteo.disponible} disponibles · {conteo.ocupada} ocupadas ·{" "}
              {conteo.mantenimiento} en mantenimiento
            </p>
          </div>
        </div>
        <Button
          size="sm"
          className="h-8 px-3.5 text-xs gap-1.5 self-end sm:self-auto"
          onClick={() => setDialog({ cama: null })}
        >
          <Plus className="size-3.5" />
          Nueva cama
        </Button>
      </div>

      <div className="flex items-center gap-1.5 overflow-x-auto">
        {FILTROS.map((f) => (
          <button
            key={f.key}
            type="button"
            onClick={() => setFiltro(f.key)}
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

      <div className="grid grid-cols-2 md:grid-cols-4 lg:grid-cols-6 gap-2.5">
        {isLoading ? (
          Array.from({ length: 6 }).map((_, i) => <Skeleton key={i} className="h-20 rounded-xl" />)
        ) : visibles.length === 0 ? (
          <p className="col-span-full text-center text-sm text-muted-foreground py-8">
            {camas.length === 0 ? "Aún no hay camas registradas." : "No hay camas con ese estado."}
          </p>
        ) : (
          visibles.map((c) => {
            const estilo = CAMA_ESTILO[c.estado];
            return (
              <button
                key={c.id}
                type="button"
                onClick={() => setDialog({ cama: c })}
                className="rounded-xl border border-border/70 bg-card p-3 text-left hover:border-primary/40 transition-colors cursor-pointer"
              >
                <div className="flex items-center justify-between">
                  <span className="font-bold text-sm">{c.codigo}</span>
                  <Pencil className="size-3 text-muted-foreground" />
                </div>
                <p className="text-[11px] text-muted-foreground truncate">{c.ubicacion || "Sin ubicación"}</p>
                <Badge variant="outline" className={cn("mt-2 text-[10px]", estilo.className)}>
                  {estilo.label}
                </Badge>
              </button>
            );
          })
        )}
      </div>

      {dialog && <CamaDialog open onOpenChange={(o) => !o && setDialog(null)} cama={dialog.cama} />}
    </div>
  );
}
