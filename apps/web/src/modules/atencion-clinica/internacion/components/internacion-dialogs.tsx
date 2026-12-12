"use client";

import * as React from "react";
import { ArrowLeftRight, BedDouble, LogOut, Plus } from "lucide-react";
import { toast } from "sonner";
import { FormDialog } from "@/components/shared";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { getApiErrorMessage } from "@/lib/api/api-error";
import { AdmisionSelect } from "../../shared/admision-select";
import {
  useAltaInternacion,
  useCamas,
  useGuardarCama,
  useIngresarInternacion,
  useTrasladarInternacion,
} from "../hooks/use-internaciones";
import type {
  CamaResponse,
  EstadoCama,
  InternacionResponse,
} from "../types/internacion.types";

interface BaseProps {
  readonly open: boolean;
  readonly onOpenChange: (open: boolean) => void;
}

const SELECT_CLASS = "h-9 w-full rounded-md border border-input bg-background px-2 text-sm";

export function CamaSelect({
  value,
  onChange,
  excluirId,
}: {
  readonly value: string;
  readonly onChange: (v: string) => void;
  readonly excluirId?: number;
}) {
  const { data: camas = [], isLoading } = useCamas("disponible");
  const disponibles = camas.filter((c) => c.id !== excluirId);
  return (
    <select
      value={value}
      onChange={(e) => onChange(e.target.value)}
      disabled={isLoading}
      className={SELECT_CLASS}
    >
      <option value="">
        {disponibles.length === 0 && !isLoading ? "No hay camas disponibles" : "Seleccione una cama"}
      </option>
      {disponibles.map((c) => (
        <option key={c.id} value={c.id}>
          {c.codigo}
          {c.ubicacion ? ` · ${c.ubicacion}` : ""}
        </option>
      ))}
    </select>
  );
}

export function IngresoDialog({ open, onOpenChange }: BaseProps) {
  const ingresar = useIngresarInternacion();
  const [admisionId, setAdmisionId] = React.useState("");
  const [camaId, setCamaId] = React.useState("");
  const [motivo, setMotivo] = React.useState("");
  const [diagnostico, setDiagnostico] = React.useState("");

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!admisionId || !camaId || !motivo.trim()) {
      toast.error("Admisión, cama y motivo de ingreso son obligatorios.");
      return;
    }
    try {
      const r = await ingresar.mutateAsync({
        admisionId: Number(admisionId),
        camaId: Number(camaId),
        motivoIngreso: motivo.trim(),
        diagnostico: diagnostico.trim() || null,
      });
      toast.success(`Internación ${r.numero} registrada.`);
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title="Nuevo ingreso a internación"
      description="El paciente debe tener una admisión registrada en Recepción."
      icon={Plus}
      size="lg"
      onSubmit={handleSubmit}
      isSubmitting={ingresar.isPending}
      submitLabel="Registrar ingreso"
    >
      <div className="space-y-3">
        <div className="space-y-1.5">
          <Label>Admisión</Label>
          <AdmisionSelect value={admisionId} onValueChange={setAdmisionId} />
        </div>
        <div className="space-y-1.5">
          <Label>Cama</Label>
          <CamaSelect value={camaId} onChange={setCamaId} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="int-motivo">Motivo de ingreso</Label>
          <Textarea id="int-motivo" rows={2} maxLength={500} value={motivo} onChange={(e) => setMotivo(e.target.value)} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="int-diag">Diagnóstico</Label>
          <Input id="int-diag" maxLength={500} value={diagnostico} onChange={(e) => setDiagnostico(e.target.value)} />
        </div>
      </div>
    </FormDialog>
  );
}

interface InternacionDialogProps extends BaseProps {
  readonly internacion: InternacionResponse;
}

export function TrasladoDialog({ open, onOpenChange, internacion }: InternacionDialogProps) {
  const trasladar = useTrasladarInternacion();
  const [camaId, setCamaId] = React.useState("");

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!camaId) {
      toast.error("Seleccione la cama de destino.");
      return;
    }
    try {
      await trasladar.mutateAsync({ id: internacion.id, camaId: Number(camaId) });
      toast.success("Paciente trasladado.");
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={`Trasladar a ${internacion.pacienteNombre}`}
      description={`Cama actual: ${internacion.camaCodigo}`}
      icon={ArrowLeftRight}
      size="md"
      onSubmit={handleSubmit}
      isSubmitting={trasladar.isPending}
      submitLabel="Trasladar"
    >
      <div className="space-y-1.5">
        <Label>Cama de destino</Label>
        <CamaSelect value={camaId} onChange={setCamaId} excluirId={internacion.camaId} />
      </div>
    </FormDialog>
  );
}

export function AltaDialog({ open, onOpenChange, internacion }: InternacionDialogProps) {
  const alta = useAltaInternacion();
  const [motivo, setMotivo] = React.useState("");

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!motivo.trim()) {
      toast.error("El motivo del alta es obligatorio.");
      return;
    }
    try {
      await alta.mutateAsync({ id: internacion.id, motivoAlta: motivo.trim() });
      toast.success("Alta registrada. La cama quedó disponible.");
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={`Dar de alta a ${internacion.pacienteNombre}`}
      description={`Internación ${internacion.numero} · cama ${internacion.camaCodigo}`}
      icon={LogOut}
      size="md"
      onSubmit={handleSubmit}
      isSubmitting={alta.isPending}
      submitLabel="Registrar alta"
    >
      <div className="space-y-1.5">
        <Label htmlFor="alta-motivo">Motivo del alta</Label>
        <Textarea id="alta-motivo" rows={3} maxLength={500} value={motivo} onChange={(e) => setMotivo(e.target.value)} />
      </div>
    </FormDialog>
  );
}

interface CamaDialogProps extends BaseProps {
  readonly cama?: CamaResponse | null;
}

export function CamaDialog({ open, onOpenChange, cama }: CamaDialogProps) {
  const guardar = useGuardarCama();
  const [codigo, setCodigo] = React.useState(cama?.codigo ?? "");
  const [ubicacion, setUbicacion] = React.useState(cama?.ubicacion ?? "");
  const [estado, setEstado] = React.useState<EstadoCama>(cama?.estado ?? "disponible");
  const ocupada = cama?.estado === "ocupada";

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!codigo.trim()) {
      toast.error("El código de la cama es obligatorio.");
      return;
    }
    try {
      await guardar.mutateAsync({
        id: cama?.id,
        data: { codigo: codigo.trim(), ubicacion: ubicacion.trim() || null, estado },
      });
      toast.success(cama ? "Cama actualizada." : "Cama creada.");
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={cama ? `Editar cama ${cama.codigo}` : "Nueva cama"}
      icon={BedDouble}
      size="md"
      onSubmit={handleSubmit}
      isSubmitting={guardar.isPending}
      submitLabel="Guardar"
    >
      <div className="space-y-3">
        <div className="space-y-1.5">
          <Label htmlFor="cama-codigo">Código</Label>
          <Input id="cama-codigo" maxLength={20} value={codigo} onChange={(e) => setCodigo(e.target.value)} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="cama-ubic">Ubicación</Label>
          <Input id="cama-ubic" maxLength={100} placeholder="Piso, sala o servicio" value={ubicacion} onChange={(e) => setUbicacion(e.target.value)} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="cama-estado">Estado</Label>
          <select
            id="cama-estado"
            value={estado}
            onChange={(e) => setEstado(e.target.value as EstadoCama)}
            disabled={ocupada}
            className={SELECT_CLASS}
          >
            {ocupada && <option value="ocupada">Ocupada (por una internación)</option>}
            <option value="disponible">Disponible</option>
            <option value="mantenimiento">En mantenimiento</option>
          </select>
        </div>
      </div>
    </FormDialog>
  );
}
