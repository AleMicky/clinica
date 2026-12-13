"use client";

import * as React from "react";
import { Ban, Plus, Search, Stethoscope, Trash2 } from "lucide-react";
import { toast } from "sonner";
import { FormDialog } from "@/components/shared";
import { OptionSelect } from "@/components/shared/option-select";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { getApiErrorMessage } from "@/lib/api/api-error";
import { useCategoriasServicio } from "@/modules/servicios/categoria-servicio/hooks/use-categoria-servicio";
import { useServiciosTarifario } from "@/modules/servicios/servicio/hooks/use-servicio";
import type { ServicioTarifarioResponse } from "@/modules/servicios/servicio/types/servicio.types";
import { formatDatetime } from "../../shared/format";
import {
  useAnularEmergenciaServicio,
  useEmergenciaServicios,
  useRegistrarEmergenciaServicios,
} from "../hooks/use-emergencias";
import type { CuentaEmergenciaRef, EmergenciaServicioResponse } from "../types/emergencia.types";
import {
  construirPayloadServicios,
  totalCarrito,
  totalFila,
  type ServicioCarritoItem,
} from "./emergencia-servicios.logic";

interface Props {
  readonly open: boolean;
  readonly onOpenChange: (open: boolean) => void;
  readonly emergencia: CuentaEmergenciaRef;
}

const bs = (n: number) => `Bs ${n.toFixed(2)}`;

export function EmergenciaServiciosDialog({ open, onOpenChange, emergencia }: Props) {
  const admite = emergencia.admiteCargos;
  const { data: registrados, isLoading } = useEmergenciaServicios(emergencia.id, open);
  const registrar = useRegistrarEmergenciaServicios(emergencia.id);
  const [anulando, setAnulando] = React.useState<EmergenciaServicioResponse | null>(null);

  const [categoriaId, setCategoriaId] = React.useState<number | null>(null);
  const [busqueda, setBusqueda] = React.useState("");
  const [carrito, setCarrito] = React.useState<ServicioCarritoItem[]>([]);
  const [medicos, setMedicos] = React.useState<Record<number, { value: string; label: string }[]>>({});

  const { data: categoriasData } = useCategoriasServicio({ pageSize: 100 });
  const categorias = React.useMemo(() => categoriasData?.items ?? [], [categoriasData]);
  const categoriaActiva = categoriaId ?? categorias[0]?.id ?? 0;

  const { data: serviciosData, isLoading: cargandoServicios } = useServiciosTarifario(
    categoriaActiva,
    undefined,
    undefined,
    admite && categoriaActiva > 0,
  );
  const servicios = React.useMemo<ServicioTarifarioResponse[]>(() => {
    const lista = Array.isArray(serviciosData) ? serviciosData : (serviciosData?.items ?? []);
    const q = busqueda.trim().toLowerCase();
    return q ? lista.filter((s) => `${s.codigo} ${s.nombre}`.toLowerCase().includes(q)) : lista;
  }, [serviciosData, busqueda]);

  const yaRegistrados = React.useMemo(
    () => new Set((registrados ?? []).filter((s) => s.estado === "registrado").map((s) => s.servicioId)),
    [registrados],
  );
  const enCarrito = React.useMemo(() => new Set(carrito.map((c) => c.servicioId)), [carrito]);

  const agregar = (s: ServicioTarifarioResponse) => {
    if (yaRegistrados.has(s.id)) {
      toast.error("Ese servicio ya está en la cuenta: anúlelo primero si desea cambiarlo.");
      return;
    }
    if (enCarrito.has(s.id)) return;
    setCarrito((c) => [
      ...c,
      { servicioId: s.id, nombre: s.nombre, precio: String(s.precio ?? 0), cantidad: "1", medicoId: "" },
    ]);
    setMedicos((m) => ({
      ...m,
      [s.id]: [
        { value: "", label: "Sin médico" },
        ...(s.medicos ?? []).map((md) => ({ value: String(md.medicoId), label: md.nombreMedico })),
      ],
    }));
  };

  const editar = (servicioId: number, cambios: Partial<ServicioCarritoItem>) =>
    setCarrito((c) => c.map((i) => (i.servicioId === servicioId ? { ...i, ...cambios } : i)));

  const quitar = (servicioId: number) => setCarrito((c) => c.filter((i) => i.servicioId !== servicioId));

  const onRegistrar = async () => {
    const r = construirPayloadServicios(carrito);
    if (!r.ok) {
      toast.error(r.mensaje);
      return;
    }
    try {
      await registrar.mutateAsync(r.payload);
      toast.success("Servicios registrados en la cuenta de la emergencia.");
      setCarrito([]);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <>
      <FormDialog
        open={open}
        onOpenChange={onOpenChange}
        title={`Servicios · ${emergencia.pacienteNombre}`}
        description={`${emergencia.numero} · se suman a la cuenta y se cobran al dar el alta`}
        icon={Stethoscope}
        size="4xl"
        showFooter={false}
      >
        <div className="space-y-4">
          {admite && (
            <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
              <div className="space-y-2">
                <div className="flex gap-2">
                  <div className="w-44 shrink-0">
                    <OptionSelect
                      value={String(categoriaActiva || "")}
                      onChange={(v) => setCategoriaId(Number(v))}
                      options={categorias.map((c) => ({ value: String(c.id), label: c.nombre }))}
                      placeholder="Categoría"
                    />
                  </div>
                  <div className="relative flex-1">
                    <Search className="absolute left-2.5 top-2.5 size-3.5 text-muted-foreground" />
                    <Input
                      className="pl-8"
                      placeholder="Buscar servicio…"
                      value={busqueda}
                      onChange={(e) => setBusqueda(e.target.value)}
                    />
                  </div>
                </div>
                <div className="rounded-xl border border-border/70 divide-y divide-border/60 max-h-64 overflow-y-auto">
                  {cargandoServicios && <p className="p-3 text-xs text-muted-foreground">Cargando…</p>}
                  {!cargandoServicios && servicios.length === 0 && (
                    <p className="p-3 text-xs text-muted-foreground">Sin servicios en esta categoría.</p>
                  )}
                  {servicios.map((s) => {
                    const agregado = enCarrito.has(s.id) || yaRegistrados.has(s.id);
                    return (
                      <div key={s.id} className="flex items-center justify-between gap-2 p-2">
                        <div className="min-w-0">
                          <p className="text-xs font-semibold truncate">{s.nombre}</p>
                          <p className="text-[11px] text-muted-foreground">
                            {s.codigo} · {bs(Number(s.precio ?? 0))}
                          </p>
                        </div>
                        <Button
                          type="button"
                          size="sm"
                          variant="outline"
                          className="h-7 px-2 text-xs gap-1"
                          disabled={agregado}
                          onClick={() => agregar(s)}
                        >
                          <Plus className="size-3.5" />
                          {agregado ? "Agregado" : "Agregar"}
                        </Button>
                      </div>
                    );
                  })}
                </div>
              </div>

              <div className="space-y-2">
                <Label>A registrar</Label>
                {carrito.length === 0 ? (
                  <p className="text-xs text-muted-foreground rounded-xl border border-dashed p-3">
                    Elija servicios de la lista: el precio sale del tarifario y puede ajustarse.
                  </p>
                ) : (
                  <div className="space-y-2 max-h-64 overflow-y-auto pr-1">
                    {carrito.map((i) => (
                      <div key={i.servicioId} className="rounded-xl border border-border/70 p-2 space-y-1.5">
                        <div className="flex items-center justify-between gap-2">
                          <p className="text-xs font-semibold truncate">{i.nombre}</p>
                          <Button
                            type="button"
                            size="icon"
                            variant="ghost"
                            className="size-6"
                            aria-label="Quitar servicio"
                            onClick={() => quitar(i.servicioId)}
                          >
                            <Trash2 className="size-3.5" />
                          </Button>
                        </div>
                        <div className="grid grid-cols-3 gap-1.5">
                          <Input
                            aria-label="Cantidad"
                            inputMode="decimal"
                            value={i.cantidad}
                            onChange={(e) => editar(i.servicioId, { cantidad: e.target.value })}
                          />
                          <Input
                            aria-label="Precio unitario"
                            inputMode="decimal"
                            value={i.precio}
                            onChange={(e) => editar(i.servicioId, { precio: e.target.value })}
                          />
                          <p className="text-xs font-medium self-center text-right">{bs(totalFila(i))}</p>
                        </div>
                        {(medicos[i.servicioId]?.length ?? 0) > 1 && (
                          <OptionSelect
                            value={i.medicoId}
                            onChange={(v) => editar(i.servicioId, { medicoId: v })}
                            options={medicos[i.servicioId]}
                            size="sm"
                          />
                        )}
                      </div>
                    ))}
                  </div>
                )}
                <div className="flex items-center justify-between gap-2">
                  <p className="text-sm font-bold">Total {bs(totalCarrito(carrito))}</p>
                  <Button
                    type="button"
                    size="sm"
                    className="h-8"
                    disabled={carrito.length === 0 || registrar.isPending}
                    onClick={onRegistrar}
                  >
                    {carrito.length > 1 ? `Registrar ${carrito.length} servicios` : "Registrar servicio"}
                  </Button>
                </div>
              </div>
            </div>
          )}
          {!admite && (
            <p className="text-xs text-muted-foreground">
              La cuenta está cerrada: ya no se pueden registrar servicios.
            </p>
          )}

          <div className="rounded-xl border border-border/70 divide-y divide-border/60">
            {isLoading && <p className="p-3 text-xs text-muted-foreground">Cargando…</p>}
            {!isLoading && (registrados ?? []).length === 0 && (
              <p className="p-3 text-xs text-muted-foreground">Aún no se registraron servicios.</p>
            )}
            {(registrados ?? []).map((s) => (
              <div key={s.id} className="flex items-center justify-between gap-3 p-2.5">
                <div className="min-w-0">
                  <p className="text-xs font-semibold truncate">
                    {s.servicioNombre} × {s.cantidad} · {bs(s.total)}
                  </p>
                  <p className="text-[11px] text-muted-foreground truncate">
                    {formatDatetime(s.fecha)}
                    {s.medicoNombre && ` · ${s.medicoNombre}`}
                    {s.observacion && ` · ${s.observacion}`}
                  </p>
                </div>
                <div className="flex items-center gap-2 shrink-0">
                  <Badge variant="outline" className="text-[10px]">
                    {s.estado === "anulado" ? "Anulado" : "Registrado"}
                  </Badge>
                  {s.estado === "registrado" && (
                    <Button
                      type="button"
                      size="sm"
                      variant="outline"
                      className="h-7 px-2 text-xs gap-1"
                      onClick={() => setAnulando(s)}
                    >
                      <Ban className="size-3.5" />
                      Anular
                    </Button>
                  )}
                </div>
              </div>
            ))}
          </div>
        </div>
      </FormDialog>
      {anulando && (
        <AnularServicioDialog
          open
          onOpenChange={(o) => !o && setAnulando(null)}
          emergenciaId={emergencia.id}
          servicio={anulando}
        />
      )}
    </>
  );
}

function AnularServicioDialog({
  open,
  onOpenChange,
  emergenciaId,
  servicio,
}: {
  readonly open: boolean;
  readonly onOpenChange: (open: boolean) => void;
  readonly emergenciaId: number;
  readonly servicio: EmergenciaServicioResponse;
}) {
  const anular = useAnularEmergenciaServicio(emergenciaId);
  const [motivo, setMotivo] = React.useState("");
  const [error, setError] = React.useState<string | null>(null);

  const onSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!motivo.trim()) {
      setError("El motivo es obligatorio");
      return;
    }
    try {
      await anular.mutateAsync({ servicioId: servicio.id, data: { motivoAnulacion: motivo.trim() } });
      toast.success("Servicio anulado y retirado de la cuenta.");
      onOpenChange(false);
    } catch (err) {
      toast.error(getApiErrorMessage(err));
    }
  };

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title="Anular servicio"
      description={`${servicio.servicioNombre ?? ""} × ${servicio.cantidad}: se retira de la cuenta`}
      icon={Ban}
      size="md"
      onSubmit={onSubmit}
      isSubmitting={anular.isPending}
      submitLabel="Anular servicio"
      submitVariant="destructive"
    >
      <div className="space-y-1.5">
        <Label htmlFor="srv-motivo">
          Motivo <span className="text-destructive">*</span>
        </Label>
        <Textarea
          id="srv-motivo"
          rows={3}
          maxLength={300}
          value={motivo}
          aria-invalid={Boolean(error)}
          onChange={(e) => {
            setMotivo(e.target.value);
            setError(null);
          }}
        />
        {error && <p className="text-[11px] text-destructive">{error}</p>}
      </div>
    </FormDialog>
  );
}
