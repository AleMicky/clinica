"use client";

import * as React from "react";
import { CheckCircle2, ClipboardPlus, HeartPulse } from "lucide-react";
import { toast } from "sonner";
import { FormDialog } from "@/components/shared";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { getApiErrorMessage } from "@/lib/api/api-error";
import { AdmisionSelect } from "../../shared/admision-select";
import { CamaSelect } from "../../internacion/components/internacion-dialogs";
import { SignosFields } from "../../shared/signos-fields";
import { SIGNOS_VACIOS, signosAPayload, signosDesde } from "../../shared/signos-form";
import {
  useActualizarTriaje,
  useCerrarEmergencia,
  useRegistrarEmergencia,
} from "../hooks/use-emergencias";
import {
  PRIORIDADES,
  type CerrarEmergenciaRequest,
  type EmergenciaResponse,
  type PrioridadTriaje,
} from "../types/emergencia.types";

interface BaseProps {
  readonly open: boolean;
  readonly onOpenChange: (open: boolean) => void;
}

const SELECT_CLASS = "h-9 w-full rounded-md border border-input bg-background px-2 text-sm";

function PrioridadSelect({
  value,
  onChange,
}: {
  readonly value: PrioridadTriaje;
  readonly onChange: (v: PrioridadTriaje) => void;
}) {
  return (
    <select value={value} onChange={(e) => onChange(e.target.value as PrioridadTriaje)} className={SELECT_CLASS}>
      {PRIORIDADES.map((p) => (
        <option key={p.value} value={p.value}>
          {p.label}
        </option>
      ))}
    </select>
  );
}

export function NuevaEmergenciaDialog({ open, onOpenChange }: BaseProps) {
  const registrar = useRegistrarEmergencia();
  const [admisionId, setAdmisionId] = React.useState("");
  const [motivo, setMotivo] = React.useState("");
  const [prioridad, setPrioridad] = React.useState<PrioridadTriaje>("urgencia");
  const [signos, setSignos] = React.useState(SIGNOS_VACIOS);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!admisionId || !motivo.trim()) {
      toast.error("Admisión y motivo de consulta son obligatorios.");
      return;
    }
    try {
      const r = await registrar.mutateAsync({
        admisionId: Number(admisionId),
        motivoConsulta: motivo.trim(),
        prioridad,
        signos: signosAPayload(signos),
      });
      toast.success(`Emergencia ${r.numero} registrada.`);
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title="Nueva emergencia"
      description="Registre el ingreso y el triaje. El paciente debe tener una admisión."
      icon={ClipboardPlus}
      size="2xl"
      onSubmit={handleSubmit}
      isSubmitting={registrar.isPending}
      submitLabel="Registrar emergencia"
    >
      <div className="space-y-3">
        <div className="space-y-1.5">
          <Label>Admisión</Label>
          <AdmisionSelect value={admisionId} onValueChange={setAdmisionId} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="eme-motivo">Motivo de consulta</Label>
          <Textarea id="eme-motivo" rows={2} maxLength={500} value={motivo} onChange={(e) => setMotivo(e.target.value)} />
        </div>
        <div className="space-y-1.5">
          <Label>Prioridad de triaje</Label>
          <PrioridadSelect value={prioridad} onChange={setPrioridad} />
        </div>
        <div className="space-y-1.5">
          <Label>Signos vitales</Label>
          <SignosFields values={signos} onChange={setSignos} />
        </div>
      </div>
    </FormDialog>
  );
}

interface EmergenciaDialogProps extends BaseProps {
  readonly emergencia: EmergenciaResponse;
}

export function TriajeDialog({ open, onOpenChange, emergencia }: EmergenciaDialogProps) {
  const actualizar = useActualizarTriaje();
  const [prioridad, setPrioridad] = React.useState<PrioridadTriaje>(emergencia.prioridad);
  const [signos, setSignos] = React.useState(signosDesde(emergencia));

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await actualizar.mutateAsync({
        id: emergencia.id,
        data: { prioridad, signos: signosAPayload(signos) },
      });
      toast.success("Triaje actualizado.");
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={`Triaje · ${emergencia.pacienteNombre}`}
      description={`${emergencia.numero} · ${emergencia.motivoConsulta}`}
      icon={HeartPulse}
      size="2xl"
      onSubmit={handleSubmit}
      isSubmitting={actualizar.isPending}
      submitLabel="Guardar triaje"
    >
      <div className="space-y-3">
        <div className="space-y-1.5">
          <Label>Prioridad de triaje</Label>
          <PrioridadSelect value={prioridad} onChange={setPrioridad} />
        </div>
        <div className="space-y-1.5">
          <Label>Signos vitales</Label>
          <SignosFields values={signos} onChange={setSignos} />
        </div>
      </div>
    </FormDialog>
  );
}

export function CerrarEmergenciaDialog({ open, onOpenChange, emergencia }: EmergenciaDialogProps) {
  const cerrar = useCerrarEmergencia();
  const [estado, setEstado] = React.useState<CerrarEmergenciaRequest["estado"]>("alta");
  const [conducta, setConducta] = React.useState("");
  const [camaId, setCamaId] = React.useState("");
  const internar = estado === "internado";

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!conducta.trim()) {
      toast.error("Indique la conducta (indicaciones, motivo de internación o destino).");
      return;
    }
    if (internar && !camaId) {
      toast.error("Seleccione la cama para internar al paciente.");
      return;
    }
    try {
      await cerrar.mutateAsync({
        id: emergencia.id,
        data: {
          estado,
          conducta: conducta.trim(),
          camaId: internar ? Number(camaId) : null,
        },
      });
      toast.success(internar ? "Emergencia cerrada y paciente internado." : "Emergencia cerrada.");
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={`Cerrar emergencia · ${emergencia.pacienteNombre}`}
      description={emergencia.numero}
      icon={CheckCircle2}
      size="md"
      onSubmit={handleSubmit}
      isSubmitting={cerrar.isPending}
      submitLabel="Cerrar emergencia"
    >
      <div className="space-y-3">
        <div className="space-y-1.5">
          <Label htmlFor="eme-estado">Destino</Label>
          <select
            id="eme-estado"
            value={estado}
            onChange={(e) => setEstado(e.target.value as CerrarEmergenciaRequest["estado"])}
            className={SELECT_CLASS}
          >
            <option value="alta">Alta</option>
            <option value="internado">Internado</option>
            <option value="derivado">Derivado</option>
          </select>
        </div>
        {internar && (
          <div className="space-y-1.5">
            <Label>Cama de internación</Label>
            <CamaSelect value={camaId} onChange={setCamaId} />
            <p className="text-[11px] text-muted-foreground">
              Se creará la internación con el motivo de la emergencia.
            </p>
          </div>
        )}
        <div className="space-y-1.5">
          <Label htmlFor="eme-conducta">Conducta</Label>
          <Textarea id="eme-conducta" rows={3} maxLength={500} value={conducta} onChange={(e) => setConducta(e.target.value)} />
        </div>
      </div>
    </FormDialog>
  );
}
