"use client";

import * as React from "react";
import { NotebookPen } from "lucide-react";
import { toast } from "sonner";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Button } from "@/components/ui/button";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { getApiErrorMessage } from "@/lib/api/api-error";
import { formatDatetime, resumenSignos } from "../../shared/format";
import { SignosFields } from "../../shared/signos-fields";
import { SIGNOS_VACIOS, signosAPayload } from "../../shared/signos-form";
import { useAgregarNota, useInternacion } from "../hooks/use-internaciones";

interface DetalleDialogProps {
  readonly internacionId: number;
  readonly onClose: () => void;
}

export function InternacionDetalleDialog({ internacionId, onClose }: DetalleDialogProps) {
  const { data: internacion, isLoading } = useInternacion(internacionId);
  const agregar = useAgregarNota();
  const [nota, setNota] = React.useState("");
  const [signos, setSignos] = React.useState(SIGNOS_VACIOS);

  const handleAgregar = async () => {
    if (!nota.trim()) {
      toast.error("Escriba la nota de enfermería.");
      return;
    }
    try {
      await agregar.mutateAsync({
        id: internacionId,
        data: { nota: nota.trim(), ...signosAPayload(signos) },
      });
      toast.success("Nota registrada.");
      setNota("");
      setSignos(SIGNOS_VACIOS);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <Dialog open onOpenChange={(o) => !o && onClose()}>
      <DialogContent className="sm:max-w-2xl max-h-[90vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle>
            {internacion ? `${internacion.numero} · ${internacion.pacienteNombre}` : "Internación"}
          </DialogTitle>
          <DialogDescription>
            {internacion
              ? `HC ${internacion.numeroHistoriaClinica} · Cama ${internacion.camaCodigo} · Ingreso ${formatDatetime(internacion.fechaIngreso)}`
              : "Cargando..."}
          </DialogDescription>
        </DialogHeader>

        {isLoading || !internacion ? (
          <p className="text-sm text-muted-foreground">Cargando...</p>
        ) : (
          <div className="space-y-4">
            <div className="text-sm space-y-1">
              <p><strong>Motivo de ingreso:</strong> {internacion.motivoIngreso}</p>
              {internacion.diagnostico && <p><strong>Diagnóstico:</strong> {internacion.diagnostico}</p>}
              {internacion.estado === "alta" && (
                <p><strong>Alta {formatDatetime(internacion.fechaAlta)}:</strong> {internacion.motivoAlta}</p>
              )}
            </div>

            {internacion.estado === "activa" && (
              <div className="space-y-2.5 rounded-lg border border-border/70 p-3">
                <h3 className="text-sm font-semibold flex items-center gap-1.5">
                  <NotebookPen className="size-4" />
                  Nueva nota de enfermería
                </h3>
                <div className="space-y-1">
                  <Label htmlFor="nota-texto" className="text-[11px]">Nota</Label>
                  <Textarea id="nota-texto" rows={2} maxLength={1000} value={nota} onChange={(e) => setNota(e.target.value)} />
                </div>
                <SignosFields values={signos} onChange={setSignos} />
                <div className="flex justify-end">
                  <Button size="sm" onClick={handleAgregar} disabled={agregar.isPending}>
                    Registrar nota
                  </Button>
                </div>
              </div>
            )}

            <div className="space-y-2">
              <h3 className="text-sm font-semibold">Evolución ({internacion.notas.length})</h3>
              {internacion.notas.length === 0 ? (
                <p className="text-xs text-muted-foreground">Aún no hay notas de enfermería.</p>
              ) : (
                internacion.notas.map((n) => (
                  <div key={n.id} className="rounded-lg border border-border/60 p-2.5 text-sm">
                    <div className="flex justify-between text-[11px] text-muted-foreground">
                      <span>{formatDatetime(n.fechaHora)}</span>
                      <span>{n.creadoPor}</span>
                    </div>
                    <p className="mt-1">{n.nota}</p>
                    <p className="mt-1 text-[11px] text-muted-foreground">{resumenSignos(n)}</p>
                  </div>
                ))
              )}
            </div>
          </div>
        )}
      </DialogContent>
    </Dialog>
  );
}
