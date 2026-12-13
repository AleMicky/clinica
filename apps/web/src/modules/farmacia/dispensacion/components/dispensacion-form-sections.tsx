"use client";

import { OptionSelect } from "@/components/shared/option-select";
import { useForm, Controller, type Control } from "react-hook-form";
import {
  Plus,
  Warehouse,
  Loader2,
  AlertTriangle,
  Layers,
  FileText,
  Clock,
  Check,
  Hash,
  User,
  Stethoscope,
  ShoppingBag,
  ShieldCheck,
  Calendar,
  ArrowLeft,
} from "lucide-react";
import { Button } from "@/components/ui/button";
import { Autocomplete, type AutocompleteOption } from "@/components/ui/autocomplete";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Badge } from "@/components/ui/badge";
import { cn } from "@/lib/utils";
import { type DispensacionResponse, type TipoDispensacion, isEstadoPendientePago } from "../types/dispensacion.types";
import {
  FormValues,
  formatBs,
  getDispensacionEstadoLabel,
  getTipoDispensacionLabel,
  getDispensacionEstadoBadgeClass,
  AdmisionOptionItem,
} from "./dispensacion-form.logic";
import {
  IssueText,
} from "./dispensacion-detalle-row";

export interface DispensacionPageHeaderProps {
  readonly isEditMode: boolean;
  readonly orderIdentifier: string;
  readonly selectedTipo: TipoDispensacion;
  readonly dispensacionExistente?: DispensacionResponse;
  readonly onBack: () => void;
}

export function DispensacionPageHeader({
  isEditMode,
  orderIdentifier,
  selectedTipo,
  dispensacionExistente,
  onBack,
}: Readonly<DispensacionPageHeaderProps>) {
  return (
    <>
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3.5 bg-card border border-border/60 rounded-xl p-3.5 sm:p-4 shadow-2xs">
        <div className="flex items-start sm:items-center gap-3 min-w-0">
          <Button
            type="button"
            variant="ghost"
            size="icon"
            onClick={onBack}
            className="size-8.5 rounded-lg border border-border/60 hover:bg-muted text-muted-foreground hover:text-foreground cursor-pointer shrink-0 mt-0.5 sm:mt-0"
            title="Volver al listado"
          >
            <ArrowLeft className="size-4" />
          </Button>

          <div className="min-w-0 flex-1">
            <div className="flex items-center gap-2 flex-wrap">
              <h1 className="text-base sm:text-lg font-bold tracking-tight text-foreground">
                {isEditMode
                  ? `Editar Dispensación: ${orderIdentifier}`
                  : "Nueva Dispensación y Venta de Farmacia"}
              </h1>
              <Badge
                variant="outline"
                className="text-[10px] h-5 px-2 font-semibold text-teal-700 dark:text-teal-300 border-teal-500/30 bg-teal-500/10 shrink-0 gap-1"
              >
                <ShoppingBag className="size-2.5" />
                <span>{getTipoDispensacionLabel(selectedTipo)}</span>
              </Badge>
              {isEditMode && dispensacionExistente ? (
                <Badge
                  variant="outline"
                  className={cn(
                    "text-[10px] h-5 px-2 font-semibold shrink-0 gap-1",
                    getDispensacionEstadoBadgeClass(dispensacionExistente.estado)
                  )}
                >
                  <Clock className="size-2.5" />
                  <span>
                    {getDispensacionEstadoLabel(dispensacionExistente.estado)}
                  </span>
                </Badge>
              ) : (
                <Badge
                  variant="outline"
                  className="text-[10px] h-5 px-2 font-medium text-amber-700 dark:text-amber-300 border-amber-500/30 bg-amber-500/10 shrink-0 gap-1"
                >
                  <Clock className="size-2.5" />
                  <span>Pase a Cobro en Caja</span>
                </Badge>
              )}
            </div>
            <p className="text-xs text-muted-foreground leading-normal mt-0.5">
              {isEditMode
                ? "Actualización de medicamentos, lotes y cantidades de la orden antes de su cobro final."
                : "Emisión con control FEFO de lotes, cálculo automático de importes y ticket para cobro en caja central."}
            </p>
          </div>
        </div>
      </div>

      {isEditMode &&
        dispensacionExistente &&
        !isEstadoPendientePago(dispensacionExistente.estado) && (
          <div className="p-3.5 rounded-xl bg-amber-500/10 border border-amber-500/30 flex items-start gap-3 text-amber-800 dark:text-amber-300">
            <AlertTriangle className="size-5 shrink-0 mt-0.5" />
            <div className="space-y-0.5 text-xs">
              <p className="font-bold">
                Esta orden se encuentra en estado &quot;{dispensacionExistente.estado}&quot;
              </p>
              <p className="text-muted-foreground">
                Solo las dispensaciones en estado <strong>Pendiente de Pago</strong> pueden ser modificadas. Una vez pagada o entregada, el inventario y cobro han sido procesados.
              </p>
            </div>
          </div>
        )}
    </>
  );
}

export interface DispensacionFooterSummaryProps {
  readonly totalItemsCount: number;
  readonly totalCantidad: number;
  readonly totalDescuento: number;
  readonly calculatedTotal: number;
  readonly isEditMode: boolean;
  readonly isSaving: boolean;
  readonly canSave: boolean;
  readonly isEditableState: boolean;
  readonly onCancel: () => void;
  readonly onSaveAndNew: () => void;
  readonly onSaveAndClose: () => void;
}

export function DispensacionFooterSummary({
  totalItemsCount,
  totalCantidad,
  totalDescuento,
  calculatedTotal,
  isEditMode,
  isSaving,
  canSave,
  isEditableState,
  onCancel,
  onSaveAndNew,
  onSaveAndClose,
}: Readonly<DispensacionFooterSummaryProps>) {
  return (
    <div className="rounded-xl bg-card border border-border/50 p-3.5 sm:p-5 flex flex-col gap-4 shadow-xs">
      <div className="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-3 pb-3.5 border-b border-border/30">
        <div className="flex items-center gap-3 text-muted-foreground text-xs flex-wrap">
          <span>
            Líneas: <strong className="text-foreground">{totalItemsCount}</strong>
          </span>
          <span>•</span>
          <span>
            Unidades:{" "}
            <strong className="text-teal-600 dark:text-teal-400 font-mono font-semibold">
              {totalCantidad.toLocaleString("es-ES")}
            </strong>
          </span>
          {totalDescuento > 0 && (
            <>
              <span>•</span>
              <span className="text-amber-600 dark:text-amber-400 font-medium">
                Descuento Total: Bs. {formatBs(totalDescuento)}
              </span>
            </>
          )}
          <span>•</span>
          <span className="font-medium text-muted-foreground flex items-center gap-1.5">
            <ShieldCheck className="size-3.5 text-teal-600" />
            Control FEFO automático
          </span>
        </div>

        <div className="flex items-center gap-3 w-full sm:w-auto justify-between sm:justify-end">
          <span className="text-xs text-muted-foreground font-medium">
            Total a Cobrar:
          </span>
          <div className="bg-teal-500/10 border border-teal-500/20 px-3.5 py-1.5 rounded-lg flex items-center">
            <span className="text-xl font-bold text-teal-600 dark:text-teal-400 font-mono tabular-nums">
              Bs. {formatBs(calculatedTotal)}
            </span>
          </div>
        </div>
      </div>

      <div className="flex flex-col sm:flex-row items-stretch sm:items-center justify-between gap-3">
        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={onCancel}
          disabled={isSaving}
          className="w-full sm:w-auto h-8 px-4 text-xs cursor-pointer order-2 sm:order-1 text-muted-foreground hover:text-foreground"
        >
          Cancelar
        </Button>

        <div className="flex flex-col-reverse sm:flex-row items-stretch sm:items-center gap-2 sm:gap-2.5 justify-end order-1 sm:order-2">
          {!isEditMode && (
            <Button
              type="button"
              variant="outline"
              size="sm"
              disabled={isSaving || !canSave}
              onClick={onSaveAndNew}
              className="w-full sm:w-auto h-8 px-4 text-xs text-teal-700 dark:text-teal-300 border-teal-500/30 hover:bg-teal-500/10 font-medium cursor-pointer gap-1.5"
            >
              {isSaving ? (
                <Loader2 className="size-3.5 animate-spin" />
              ) : (
                <Plus className="size-3.5" />
              )}
              <span>Guardar y Nueva Venta</span>
            </Button>
          )}

          <Button
            type="button"
            size="sm"
            disabled={isSaving || !canSave || !isEditableState}
            onClick={onSaveAndClose}
            className="w-full sm:w-auto h-8 px-5 text-xs bg-teal-600 hover:bg-teal-700 text-white font-medium gap-1.5 cursor-pointer shadow-xs transition-all"
            title={
              !isEditableState
                ? "Solo se pueden editar órdenes en estado Pendiente de Pago"
                : "Guardar orden (Ctrl + Enter)"
            }
          >
            {isSaving ? (
              <>
                <Loader2 className="size-3.5 animate-spin" />
                <span>Guardando...</span>
              </>
            ) : (
              <>
                <Check className="size-3.5" />
                <span>{isEditMode ? "Guardar Cambios" : "Guardar"}</span>
                <kbd className="hidden sm:inline-block ml-1 text-[9px] px-1 py-0.2 rounded bg-teal-800 text-white font-mono opacity-90">
                  Ctrl+↵
                </kbd>
              </>
            )}
          </Button>
        </div>
      </div>
    </div>
  );
}

export interface DispensacionDatosGeneralesSectionProps {
  readonly control: Control<FormValues>;
  readonly register: ReturnType<typeof useForm<FormValues>>["register"];
  readonly setValue: ReturnType<typeof useForm<FormValues>>["setValue"];
  readonly isWalkIn: boolean;
  readonly selectedTipo: TipoDispensacion;
  readonly watchedPacienteId?: number;
  readonly watchedAdmisionId?: number;
  readonly attemptedSubmit: boolean;
  readonly isAlmacenRequiredAndMissing: boolean;
  readonly isPacienteRequiredAndMissing: boolean;
  readonly almacenOptions: AutocompleteOption[];
  readonly pacienteOptions: AutocompleteOption[];
  readonly admisionOptions: AutocompleteOption[];
  readonly medicoOptions: AutocompleteOption[];
  readonly admisionesItems: AdmisionOptionItem[];
  readonly loadingPacientes: boolean;
  readonly loadingAdmisiones: boolean;
  readonly loadingMedicos: boolean;
  readonly onPacienteSearchChange: (val: string) => void;
  readonly onAdmisionSearchChange: (val: string) => void;
  readonly onMedicoSearchChange: (val: string) => void;
}

export function DispensacionDatosGeneralesSection({
  control,
  register,
  setValue,
  isWalkIn,
  selectedTipo,
  watchedPacienteId,
  watchedAdmisionId,
  attemptedSubmit,
  isAlmacenRequiredAndMissing,
  isPacienteRequiredAndMissing,
  almacenOptions,
  pacienteOptions,
  admisionOptions,
  medicoOptions,
  admisionesItems,
  loadingPacientes,
  loadingAdmisiones,
  loadingMedicos,
  onPacienteSearchChange,
  onAdmisionSearchChange,
  onMedicoSearchChange,
}: Readonly<DispensacionDatosGeneralesSectionProps>) {
  return (
    <div className="p-4 sm:p-5 rounded-xl bg-card border border-border/50 flex flex-col gap-4 shadow-xs">
      <div className="flex items-center justify-between pb-2 border-b border-border/30">
        <span className="font-semibold text-foreground text-xs uppercase tracking-wider flex items-center gap-2">
          <Layers className="size-4 text-teal-600" />
          1. Datos de Emisión y Destinatario
        </span>
        <span className="text-[11px] text-muted-foreground">
          <span className="text-destructive font-bold">*</span> Campos obligatorios
        </span>
      </div>

      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3.5">
        <div className="space-y-1 sm:col-span-1">
          <Label
            htmlFor="almacenId"
            className="text-xs font-medium leading-none flex items-center gap-1"
          >
            <Warehouse className="size-3 text-muted-foreground" />
            Almacén Emisor <span className="text-destructive">*</span>
          </Label>
          <Controller
            name="almacenId"
            control={control}
            render={({ field }) => (
              <Autocomplete
                id="almacenId"
                value={
                  field.value && Number(field.value) > 0
                    ? String(field.value)
                    : ""
                }
                onValueChange={(v) => field.onChange(v ? Number(v) : 0)}
                options={almacenOptions}
                allowCustomValue={false}
                placeholder="Seleccionar almacén..."
                className={cn(
                  "h-8 text-xs",
                  attemptedSubmit &&
                    isAlmacenRequiredAndMissing &&
                    "border-destructive focus-visible:ring-destructive"
                )}
              />
            )}
          />
          {attemptedSubmit && isAlmacenRequiredAndMissing && (
            <p className="text-[11px] text-destructive">
              Debe seleccionar un almacén emisor.
            </p>
          )}
        </div>

        <div className="space-y-1 sm:col-span-1">
          <Label
            htmlFor="tipo"
            className="text-xs font-medium leading-none flex items-center gap-1"
          >
            <FileText className="size-3 text-muted-foreground" />
            Tipo de Dispensación <span className="text-destructive">*</span>
          </Label>
          <Controller
            control={control}
            name="tipo"
            render={({ field }) => (
              <OptionSelect
                id="tipo"
                value={field.value}
                onChange={field.onChange}
                options={[
                  { value: "VentaAmbulatoria", label: "Venta Mostrador (Ticket a Caja)" },
                  { value: "Hospitalaria", label: "Hospitalización (Cargo Internación)" },
                  { value: "Urgencia", label: "Urgencias (Atención Inmediata)" },
                ]}
              />
            )}
          />
        </div>

        <div className="space-y-1 sm:col-span-2 lg:col-span-1">
          <Label
            htmlFor="fecha"
            className="text-xs font-medium leading-none flex items-center gap-1"
          >
            <Calendar className="size-3 text-muted-foreground" />
            Fecha y Hora <span className="text-destructive">*</span>
          </Label>
          <Input
            id="fecha"
            type="datetime-local"
            {...register("fecha")}
            className="h-8 text-xs font-mono bg-background"
          />
        </div>

        <div className="space-y-1 sm:col-span-2 lg:col-span-1">
          <Label className="text-xs font-medium leading-none flex items-center gap-1">
            <User className="size-3 text-muted-foreground" />
            Modalidad de Atención
          </Label>
          <div
            role="radiogroup"
            aria-label="Modalidad de cliente"
            className="flex items-center gap-1 bg-muted/50 p-0.5 rounded-lg border border-border/40 h-8"
          >
            <button
              type="button"
              role="radio"
              aria-checked={isWalkIn}
              onClick={() => setValue("isWalkIn", true)}
              className={cn(
                "flex-1 h-7 text-xs rounded-md font-medium transition-colors flex items-center justify-center gap-1.5 cursor-pointer",
                isWalkIn
                  ? "bg-background text-teal-700 dark:text-teal-300 font-semibold shadow-xs"
                  : "text-muted-foreground hover:text-foreground"
              )}
            >
              <User className="size-3.5 shrink-0" />
              <span className="truncate">Particular / Mostrador</span>
            </button>
            <button
              type="button"
              role="radio"
              aria-checked={!isWalkIn}
              onClick={() => setValue("isWalkIn", false)}
              className={cn(
                "flex-1 h-7 text-xs rounded-md font-medium transition-colors flex items-center justify-center gap-1.5 cursor-pointer",
                !isWalkIn
                  ? "bg-background text-teal-700 dark:text-teal-300 font-semibold shadow-xs"
                  : "text-muted-foreground hover:text-foreground"
              )}
            >
              <FileText className="size-3.5 shrink-0" />
              <span className="truncate">Paciente con HC</span>
            </button>
          </div>
        </div>

        {isWalkIn ? (
          <>
            <div className="space-y-1 sm:col-span-1">
              <Label
                htmlFor="clienteNombre"
                className="text-xs font-medium leading-none flex items-center gap-1"
              >
                Nombre del Cliente (Opcional)
              </Label>
              <Input
                id="clienteNombre"
                {...register("clienteNombre")}
                placeholder="Ej. Juan Pérez (o Venta Mostrador)"
                className="h-8 text-xs bg-background"
              />
            </div>

            <div className="space-y-1 sm:col-span-1">
              <Label
                htmlFor="clienteDocumento"
                className="text-xs font-medium leading-none flex items-center gap-1"
              >
                <Hash className="size-3 text-muted-foreground" />
                C.I. / NIT (Opcional)
              </Label>
              <Input
                id="clienteDocumento"
                {...register("clienteDocumento")}
                placeholder="Ej. 1234567 LP"
                className="h-8 text-xs font-mono bg-background"
              />
            </div>
          </>
        ) : (
          <>
            <div className="space-y-1 sm:col-span-1">
              <Label
                htmlFor="pacienteId"
                className="text-xs font-medium leading-none flex items-center gap-1"
              >
                Paciente de la Clínica <span className="text-destructive">*</span>
              </Label>
              <Controller
                name="pacienteId"
                control={control}
                render={({ field }) => (
                  <Autocomplete
                    id="pacienteId"
                    value={field.value ? String(field.value) : ""}
                    onValueChange={(v) => {
                      field.onChange(v ? Number(v) : undefined);
                      setValue("admisionId", undefined);
                    }}
                    onSearchChange={onPacienteSearchChange}
                    isLoading={loadingPacientes}
                    options={pacienteOptions}
                    allowCustomValue={false}
                    error={attemptedSubmit && isPacienteRequiredAndMissing}
                    placeholder="Buscar por nombre, C.I. o N° de HC..."
                    emptyText="No se encontró el paciente."
                    className="h-8 text-xs"
                  />
                )}
              />
              {attemptedSubmit && isPacienteRequiredAndMissing && (
                <IssueText>
                  Debe seleccionar un paciente registrado con historia clínica.
                </IssueText>
              )}
            </div>

            <div className="space-y-1 sm:col-span-1">
              <Label
                htmlFor="admisionId"
                className="text-xs font-medium leading-none flex items-center justify-between gap-1"
              >
                <span>
                  Admisión Vinculada{" "}
                  {selectedTipo === "Hospitalaria"
                    ? "(Cargo a Cuenta)"
                    : "(Opcional)"}
                </span>
                {watchedAdmisionId &&
                  (selectedTipo === "Hospitalaria" ||
                    selectedTipo === "Urgencia") && (
                    <span className="text-[10px] font-semibold text-emerald-600 dark:text-emerald-400">
                      ✓ Autoriza entrega
                    </span>
                  )}
              </Label>
              <Controller
                name="admisionId"
                control={control}
                render={({ field }) => (
                  <Autocomplete
                    id="admisionId"
                    value={field.value ? String(field.value) : ""}
                    onValueChange={(v) => {
                      const admId = v ? Number(v) : undefined;
                      field.onChange(admId);
                      if (admId && !watchedPacienteId) {
                        const found = admisionesItems.find(
                          (a) => a.id === admId
                        );
                        const pacId = found?.pacienteId ?? found?.paciente?.id;
                        if (pacId) {
                          setValue("pacienteId", pacId);
                        }
                      }
                    }}
                    onSearchChange={onAdmisionSearchChange}
                    isLoading={loadingAdmisiones}
                    options={admisionOptions}
                    allowCustomValue={false}
                    placeholder="Sin admisión / buscar N° ADM..."
                    emptyText="No hay admisiones activas para este filtro."
                    className="h-8 text-xs"
                  />
                )}
              />
            </div>
          </>
        )}

        <div className="space-y-1 sm:col-span-1">
          <Label
            htmlFor="medicoId"
            className="text-xs font-medium leading-none flex items-center gap-1"
          >
            <Stethoscope className="size-3 text-muted-foreground" />
            Médico Prescriptor (Opcional)
          </Label>
          <Controller
            name="medicoId"
            control={control}
            render={({ field }) => (
              <Autocomplete
                id="medicoId"
                value={field.value ? String(field.value) : ""}
                onValueChange={(v) => field.onChange(v ? Number(v) : undefined)}
                onSearchChange={onMedicoSearchChange}
                isLoading={loadingMedicos}
                options={medicoOptions}
                allowCustomValue={false}
                placeholder="Sin médico / buscar..."
                emptyText="No se encontró el médico."
                className="h-8 text-xs"
              />
            )}
          />
        </div>

        <div className="space-y-1 sm:col-span-1 lg:col-span-2">
          <Label
            htmlFor="observaciones"
            className="text-xs font-medium leading-none"
          >
            Observación / Indicaciones
          </Label>
          <Input
            id="observaciones"
            {...register("observaciones")}
            placeholder="Notas para el ticket de cobro y despacho..."
            className="h-8 text-xs bg-background"
          />
        </div>
      </div>
    </div>
  );
}
