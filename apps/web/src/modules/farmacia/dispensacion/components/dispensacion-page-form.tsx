"use client";

import * as React from "react";
import { useRouter } from "next/navigation";
import { useForm, useFieldArray, useWatch } from "react-hook-form";
import { toast } from "sonner";
import { getApiErrorMessage } from "@/lib/api/api-error";
import {
  Plus,
  Package,
  Loader2,
  AlertTriangle,
  Sparkles,
  Search,
  RotateCcw,
} from "lucide-react";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Button } from "@/components/ui/button";
import { Autocomplete, type AutocompleteOption } from "@/components/ui/autocomplete";
import { Badge } from "@/components/ui/badge";
import {
  useCreateDispensacion,
  useUpdateDispensacion,
  useDispensacion,
  useMedicamentosStock,
} from "../hooks/use-dispensacion";
import { getMedicineBrand } from "./medicamento-autocomplete";
import { DispensacionCobrarDialog } from "./dispensacion-cobrar-dialog";
import { DispensacionEntregarDialog } from "./dispensacion-entregar-dialog";
import { useAlmacenes } from "@/modules/almacenes/almacen/hooks/use-almacen";
import { usePacientes } from "@/modules/recepcion/pacientes/hooks/use-pacientes";
import { useAdmisiones } from "@/modules/recepcion/admisiones/hooks/use-admisiones";
import { useMedicos } from "@/modules/recursos-humanos/medico";
import { type DispensacionResponse, isEstadoPendientePago, isEstadoPagado } from "../types/dispensacion.types";
import {
  FormValues,
  hasIssues,
  validateDetalleRow,
  getLocalCurrentDateTime,
  getRowDescuentoMonto,
  getRowSubtotal,
  buildDispensacionPayload,
  mapDispensacionToFormValues,
  computeDuplicateProductIds,
  consolidateDuplicateDetalles,
  buildSplitLotRows,
  getOrderValidationError,
  checkIsFormDirty,
  buildAdmisionOptions,
} from "./dispensacion-form.logic";
import {
  DetalleRow,
} from "./dispensacion-detalle-row";
import {
  DispensacionPageHeader,
  DispensacionFooterSummary,
  DispensacionDatosGeneralesSection,
} from "./dispensacion-form-sections";

function useDebouncedValue(value: string, delay = 250): string {
  const [debounced, setDebounced] = React.useState("");

  React.useEffect(() => {
    const timer = setTimeout(() => {
      setDebounced(value.trim());
    }, delay);
    return () => clearTimeout(timer);
  }, [value, delay]);

  return debounced;
}

interface DispensacionPageFormProps {
  readonly dispensacionId?: number;
  readonly id?: number;
}

export function DispensacionPageForm({
  dispensacionId,
  id,
}: Readonly<DispensacionPageFormProps> = {}) {
  const router = useRouter();
  const editId = dispensacionId ?? id;
  const isEditMode = Boolean(editId && editId > 0);

  const { data: dispensacionExistente, isLoading: loadingExistente } =
    useDispensacion(editId ?? 0);

  const { data: almacenesData } = useAlmacenes({ pageSize: 50 });
  const almacenes = React.useMemo(() => almacenesData?.items ?? [], [almacenesData]);

  const [pacienteSearch, setPacienteSearch] = React.useState("");
  const debouncedPacienteSearch = useDebouncedValue(pacienteSearch);

  const { data: pacientesData, isLoading: loadingPacientes } = usePacientes({
    search: debouncedPacienteSearch || undefined,
    pageSize: 50,
  });

  const [medicoSearch, setMedicoSearch] = React.useState("");
  const debouncedMedicoSearch = useDebouncedValue(medicoSearch);

  const { data: medicosData, isLoading: loadingMedicos } = useMedicos({
    search: debouncedMedicoSearch || undefined,
    pageSize: 50,
  });

  const [admisionSearch, setAdmisionSearch] = React.useState("");
  const debouncedAdmisionSearch = useDebouncedValue(admisionSearch);

  const { data: admisionesData, isLoading: loadingAdmisiones } = useAdmisiones({
    search: debouncedAdmisionSearch || undefined,
    pageSize: 50,
  });

  const almacenOptions = React.useMemo<AutocompleteOption[]>(
    () =>
      almacenes.map((alm) => ({
        value: String(alm.id),
        label: `${alm.nombre} (${alm.codigo})`,
      })),
    [almacenes]
  );

  const pacienteOptions = React.useMemo<AutocompleteOption[]>(
    () =>
      (pacientesData?.items ?? []).map((p) => ({
        value: String(p.id),
        label: `${p.persona.nombres} ${p.persona.apellidoPaterno}`,
        description: `C.I. ${p.persona.numeroDocumento} · HC ${p.numeroHistoriaClinica}`,
      })),
    [pacientesData]
  );

  const medicoOptions = React.useMemo<AutocompleteOption[]>(
    () =>
      (medicosData?.items ?? []).map((m) => ({
        value: String(m.id),
        label: `Dr(a). ${m.empleado?.persona?.nombres ?? ""} ${m.empleado?.persona?.apellidoPaterno ?? ""
          }`.trim(),
      })),
    [medicosData]
  );

  const createMutation = useCreateDispensacion();
  const updateMutation = useUpdateDispensacion();

  const {
    register,
    handleSubmit,
    control,
    setValue,
    reset,
    formState: { isSubmitting },
  } = useForm<FormValues>({
    defaultValues: {
      tipo: "VentaAmbulatoria",
      fecha: getLocalCurrentDateTime(),
      almacenId: 0,
      isWalkIn: true,
      clienteNombre: "",
      clienteDocumento: "",
      observaciones: "",
      detalles: [
        {
          productoId: 0,
          cantidad: 1,
          precioUnitario: 0,
          descuento: 0,
          descuentoTipo: "monto",
        },
      ],
    },
  });

  // Si estamos en modo edición, poblar el formulario con la orden existente
  const loadedDispensacionIdRef = React.useRef<number | null>(null);

  React.useEffect(() => {
    if (
      isEditMode &&
      dispensacionExistente &&
      loadedDispensacionIdRef.current !== dispensacionExistente.id
    ) {
      reset(mapDispensacionToFormValues(dispensacionExistente));
      loadedDispensacionIdRef.current = dispensacionExistente.id;
    }
  }, [
    isEditMode,
    dispensacionExistente,
    reset,
  ]);

  const { fields, append, remove, insert } = useFieldArray({
    control,
    name: "detalles",
  });

  const selectedAlmacenId = Number(useWatch({ control, name: "almacenId" })) || 0;
  const isWalkIn = useWatch({ control, name: "isWalkIn" });
  const selectedTipo = useWatch({ control, name: "tipo" });
  const watchedPacienteId = useWatch({ control, name: "pacienteId" });
  const watchedAdmisionId = useWatch({ control, name: "admisionId" });
  const rawDetalles = useWatch({
    control,
    name: "detalles",
  });
  const watchedDetalles = React.useMemo(() => rawDetalles ?? [], [rawDetalles]);

  // Si se cambia a Hospitalaria, cambiar automáticamente a modalidad Paciente con HC
  React.useEffect(() => {
    if (selectedTipo === "Hospitalaria" && isWalkIn) {
      setValue("isWalkIn", false);
    }
  }, [selectedTipo, isWalkIn, setValue]);

  const admisionOptions = React.useMemo<AutocompleteOption[]>(
    () => buildAdmisionOptions(admisionesData?.items ?? [], watchedPacienteId),
    [admisionesData, watchedPacienteId]
  );

  // Estados de control
  const [attemptedSubmit, setAttemptedSubmit] = React.useState(false);
  const [showConfirmClose, setShowConfirmClose] = React.useState(false);
  const [createdForCobro, setCreatedForCobro] =
    React.useState<DispensacionResponse | null>(null);
  const [createdForEntrega, setCreatedForEntrega] =
    React.useState<DispensacionResponse | null>(null);
  const [highlightedRowIndex, setHighlightedRowIndex] = React.useState<
    number | null
  >(null);
  const [unlockedPriceRows, setUnlockedPriceRows] = React.useState<
    Record<number, boolean>
  >({});

  // Existencias en el almacén seleccionado
  const { data: stockMedicamentos = [], isLoading: loadingStock } =
    useMedicamentosStock(selectedAlmacenId);

  const quickAddOptions = React.useMemo<AutocompleteOption[]>(
    () =>
      stockMedicamentos.map((med) => ({
        value: String(med.productoId),
        label: med.nombre,
        description: `${med.codigo} · Marca: ${getMedicineBrand(med)} · Bs. ${med.precioReferencial
          } · Stock ${med.stockDisponible}`,
      })),
    [stockMedicamentos]
  );
  const [quickAddKey, setQuickAddKey] = React.useState(0);

  // Verificar si hay datos cargados para evitar pérdida accidental
  const clienteNombreWatch = useWatch({ control, name: "clienteNombre" });
  const clienteDocumentoWatch = useWatch({ control, name: "clienteDocumento" });
  const observacionesWatch = useWatch({ control, name: "observaciones" });
  const isFormDirty = React.useMemo(
    () =>
      checkIsFormDirty(
        watchedDetalles,
        clienteNombreWatch,
        clienteDocumentoWatch,
        observacionesWatch,
        watchedPacienteId
      ),
    [watchedDetalles, clienteNombreWatch, clienteDocumentoWatch, observacionesWatch, watchedPacienteId]
  );

  const handleBackNavigation = React.useCallback(() => {
    if (isFormDirty) {
      setShowConfirmClose(true);
    } else {
      router.push("/farmacia/dispensaciones");
    }
  }, [isFormDirty, router]);

  // Cálculos de totales
  const totalItemsCount = watchedDetalles.length;
  const totalCantidad = watchedDetalles.reduce(
    (acc, curr) => acc + (Number(curr?.cantidad) || 0),
    0
  );
  const totalDescuento = watchedDetalles.reduce(
    (acc, curr) => acc + getRowDescuentoMonto(curr),
    0
  );
  const calculatedTotal = React.useMemo(() => {
    return watchedDetalles.reduce((acc, curr) => {
      return acc + getRowSubtotal(curr);
    }, 0);
  }, [watchedDetalles]);

  // Comprobar medicamentos duplicados
  const duplicateProductIds = React.useMemo(
    () => computeDuplicateProductIds(watchedDetalles),
    [watchedDetalles]
  );

  const hasDuplicates = duplicateProductIds.size > 0;

  // Validación de problemas por fila
  const rowsIssues = React.useMemo(() => {
    return watchedDetalles.map((detalle) =>
      validateDetalleRow(
        detalle,
        selectedAlmacenId,
        stockMedicamentos,
        isEditMode,
        dispensacionExistente
      )
    );
  }, [
    watchedDetalles,
    stockMedicamentos,
    selectedAlmacenId,
    isEditMode,
    dispensacionExistente,
  ]);

  const hasAnyRowIssues = rowsIssues.some((issue) => hasIssues(issue));
  const isAlmacenRequiredAndMissing =
    !selectedAlmacenId || Number(selectedAlmacenId) <= 0;
  const isPacienteRequiredAndMissing =
    !isWalkIn && (!watchedPacienteId || Number(watchedPacienteId) <= 0);

  // Agregar rápido sin duplicar (+1 a existente)
  const handleAddMedicineQuick = (productoId: number) => {
    const med = stockMedicamentos.find((m) => m.productoId === productoId);
    if (!med) return;

    const existingIndex = watchedDetalles.findIndex(
      (d) => Number(d?.productoId) === productoId
    );

    if (existingIndex !== -1) {
      const currentQty = Number(watchedDetalles[existingIndex]?.cantidad) || 0;
      setValue(`detalles.${existingIndex}.cantidad`, currentQty + 1);
      setHighlightedRowIndex(existingIndex);
      toast.info(`Se sumó +1 a "${med.nombre}" (Total: ${currentQty + 1})`);
      setTimeout(() => setHighlightedRowIndex(null), 1200);
      return;
    }

    const lot = med.lotes[0];

    if (
      fields.length === 1 &&
      (!watchedDetalles[0]?.productoId ||
        Number(watchedDetalles[0]?.productoId) === 0)
    ) {
      setValue("detalles.0.productoId", med.productoId);
      setValue("detalles.0.partidaInventarioId", lot?.partidaInventarioId);
      setValue("detalles.0.cantidad", 1);
      setValue("detalles.0.precioUnitario", med.precioReferencial);
      setValue("detalles.0.descuento", 0);
      setValue("detalles.0.descuentoTipo", "monto");
      setHighlightedRowIndex(0);
      setTimeout(() => setHighlightedRowIndex(null), 1200);
      return;
    }

    append({
      productoId: med.productoId,
      partidaInventarioId: lot?.partidaInventarioId,
      cantidad: 1,
      precioUnitario: med.precioReferencial,
      descuento: 0,
      descuentoTipo: "monto",
      indicaciones: "",
    });

    setHighlightedRowIndex(fields.length);
    setTimeout(() => setHighlightedRowIndex(null), 1200);
  };

  const handleAddRow = React.useCallback(() => {
    const newIdx = fields.length;
    append({
      productoId: 0,
      cantidad: 1,
      precioUnitario: 0,
      descuento: 0,
      descuentoTipo: "monto",
    });

    setTimeout(() => {
      const el = document.getElementById(`detalle-med-${newIdx}`);
      if (el) {
        el.focus();
      } else {
        const row = document.getElementById(`detalle-row-${newIdx}`);
        const btn = row?.querySelector("button, input") as HTMLElement | null;
        btn?.focus();
      }
    }, 80);
  }, [append, fields.length]);

  const handleConsolidateDuplicates = () => {
    const newDetalles = consolidateDuplicateDetalles(watchedDetalles);
    if (newDetalles.length === 0) return;

    setValue("detalles", newDetalles);
    toast.success("Medicamentos duplicados consolidados correctamente.");
  };

  const handleSplitLots = (rowIndex: number) => {
    const { error, rows } = buildSplitLotRows(
      watchedDetalles[rowIndex],
      stockMedicamentos
    );
    if (error) {
      toast.error(error);
      return;
    }
    if (rows.length === 0) return;

    setValue(`detalles.${rowIndex}`, rows[0]);

    for (let i = 1; i < rows.length; i++) {
      insert(rowIndex + i, rows[i]);
    }

    toast.success(
      `Cantidad repartida en ${rows.length} lotes por vencimiento (FEFO).`
    );
  };

  const handleClearAllRows = () => {
    reset((prev) => ({
      ...prev,
      detalles: [
        {
          productoId: 0,
          cantidad: 1,
          precioUnitario: 0,
          descuento: 0,
          descuentoTipo: "monto",
        },
      ],
    }));
  };

  const handlePayAndDeliver = (res: DispensacionResponse) => {
    if (isEstadoPagado(res.estado)) {
      toast.success(
        `Dispensación "${res.numero}" autorizada con cargo a Admisión ${res.admisionNumero || ""}. Confirme la entrega física.`
      );
      setCreatedForEntrega(res);
      return;
    }
    toast.success(
      `Dispensación "${res.numero}" emitida y stock reservado. Complete el cobro y despacho a continuación.`
    );
    setCreatedForCobro(res);
  };

  const handleResetForNewOrder = () => {
    setAttemptedSubmit(false);
    reset({
      tipo: "VentaAmbulatoria",
      fecha: getLocalCurrentDateTime(),
      almacenId: selectedAlmacenId,
      isWalkIn: true,
      pacienteId: undefined,
      admisionId: undefined,
      clienteNombre: "",
      clienteDocumento: "",
      observaciones: "",
      detalles: [
        {
          productoId: 0,
          cantidad: 1,
          precioUnitario: 0,
          descuento: 0,
          descuentoTipo: "monto",
        },
      ],
    });
    toast.info("Formulario reiniciado para una nueva atención.");
  };

  const handlePostSaveSuccess = (
    res: DispensacionResponse,
    action: "close" | "new_order" | "pay_and_deliver"
  ) => {
    if (action === "pay_and_deliver") {
      handlePayAndDeliver(res);
      return;
    }

    const message = isEstadoPagado(res.estado)
      ? `Dispensación "${res.numero}" emitida con cargo a Admisión ${res.admisionNumero || ""} y lista para entrega.`
      : `Dispensación "${res.numero}" emitida con stock reservado y enviada a Cobros de Caja.`;
    toast.success(message);

    if (action === "new_order") {
      handleResetForNewOrder();
    } else {
      router.push("/farmacia/dispensaciones");
    }
  };

  // Guardado y emisión de la orden
  const handleSaveOrder = async (
    values: FormValues,
    action: "close" | "new_order" | "pay_and_deliver"
  ) => {
    setAttemptedSubmit(true);

    const validationError = getOrderValidationError({
      values,
      isEditMode,
      dispensacionExistente,
      isAlmacenRequiredAndMissing,
      isPacienteRequiredAndMissing,
      hasAnyRowIssues,
    });

    if (validationError) {
      toast.error(validationError);
      return;
    }

    try {
      const payload = buildDispensacionPayload(values);

      if (isEditMode && editId) {
        const res = await updateMutation.mutateAsync({
          id: editId,
          data: payload,
        });
        toast.success(
          `Dispensación "${res.numero}" actualizada correctamente con stock reservado recalculado.`
        );
        router.push("/farmacia/dispensaciones");
        return;
      }

      const res = await createMutation.mutateAsync(payload);
      handlePostSaveSuccess(res, action);
    } catch (error: unknown) {
      toast.error(getApiErrorMessage(error));
    }
  };

  const handleSaveOrderRef = React.useRef(handleSaveOrder);
  React.useEffect(() => {
    handleSaveOrderRef.current = handleSaveOrder;
  });

  // Atajos de teclado: F2 para agregar fila, Ctrl+Enter / Cmd+Enter para emitir
  React.useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === "F2") {
        e.preventDefault();
        handleAddRow();
      } else if (e.key === "Enter" && (e.ctrlKey || e.metaKey)) {
        e.preventDefault();
        void handleSubmit((vals) =>
          handleSaveOrderRef.current(vals, "close")
        )();
      }
    };

    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  }, [handleAddRow, handleSubmit]);

  const isSaving =
    createMutation.isPending || updateMutation.isPending || isSubmitting;

  const renderDetallesRows = () => {
    if (loadingStock) {
      return (
        <tr>
          <td
            colSpan={9}
            className="px-3 py-6 text-center text-muted-foreground text-xs"
          >
            <div className="flex flex-col items-center justify-center gap-1.5">
              <Loader2 className="size-4 animate-spin text-teal-600" />
              <span className="font-medium text-xs">
                Cargando existencias...
              </span>
            </div>
          </td>
        </tr>
      );
    }

    if (fields.length === 0) {
      return (
        <tr>
          <td
            colSpan={9}
            className="px-3 py-8 text-center text-muted-foreground text-xs"
          >
            <div className="flex flex-col items-center justify-center gap-2">
              <Search className="size-6 text-muted-foreground/50" />
              <div className="space-y-0.5">
                <span className="font-semibold text-xs text-foreground">
                  Busca o escanea un medicamento
                </span>
                <p className="text-[11px] text-muted-foreground">
                  Usa el buscador rápido de arriba o presiona{" "}
                  <kbd className="px-1 py-0.5 rounded bg-muted font-mono text-[10px] border">
                    F2
                  </kbd>{" "}
                  para agregar una línea.
                </p>
              </div>
              <Button
                type="button"
                size="sm"
                variant="outline"
                onClick={handleAddRow}
                className="h-8 text-xs px-3 gap-1.5 text-teal-600 border-teal-500/30 hover:bg-teal-500/10 cursor-pointer"
              >
                <Plus className="size-3.5" />
                <span>Agregar Medicamento</span>
              </Button>
            </div>
          </td>
        </tr>
      );
    }

    return fields.map((field, idx) => {
      const currentProdId = Number(watchedDetalles[idx]?.productoId);
      const isDup = Boolean(
        currentProdId > 0 && duplicateProductIds.has(currentProdId)
      );

      return (
        <DetalleRow
          key={field.id}
          index={idx}
          almacenId={selectedAlmacenId}
          control={control}
          register={register}
          setValue={setValue}
          onRemove={() => remove(idx)}
          onSplitLots={() => handleSplitLots(idx)}
          canRemove={fields.length > 1}
          isDuplicate={isDup}
          isHighlighted={highlightedRowIndex === idx}
          issues={rowsIssues[idx]}
          showRequiredErrors={attemptedSubmit}
          stockMedicamentos={stockMedicamentos}
          isPriceUnlocked={unlockedPriceRows[idx] ?? true}
          onTogglePriceUnlock={() => {
            setUnlockedPriceRows((prev) => ({
              ...prev,
              [idx]: !(prev[idx] ?? true),
            }));
          }}
        />
      );
    });
  };

  if (isEditMode && loadingExistente) {
    return (
      <div className="flex flex-col items-center justify-center min-h-[350px] gap-3">
        <Loader2 className="size-8 animate-spin text-teal-600" />
        <p className="text-sm font-medium text-muted-foreground">
          Cargando datos de la dispensación...
        </p>
      </div>
    );
  }

  const orderIdentifier =
    dispensacionExistente?.numero || (editId ? `#${editId}` : "");

  return (
    <div className="flex flex-col gap-4 w-full max-w-7xl mx-auto pb-12">
      <DispensacionPageHeader
        isEditMode={isEditMode}
        orderIdentifier={orderIdentifier}
        selectedTipo={selectedTipo}
        dispensacionExistente={dispensacionExistente}
        onBack={handleBackNavigation}
      />

      {/* CUERPO DEL FORMULARIO */}
      <form
        id="dispensacion-page-form"
        onSubmit={(e) => {
          e.preventDefault();
          void handleSubmit((vals) => handleSaveOrder(vals, "close"))();
        }}
        className="flex flex-col gap-4 text-xs"
      >
        {/* SECCIÓN 1: DATOS GENERALES Y DESTINATARIO */}
        <DispensacionDatosGeneralesSection
          control={control}
          register={register}
          setValue={setValue}
          isWalkIn={isWalkIn}
          selectedTipo={selectedTipo}
          watchedPacienteId={watchedPacienteId}
          watchedAdmisionId={watchedAdmisionId}
          attemptedSubmit={attemptedSubmit}
          isAlmacenRequiredAndMissing={isAlmacenRequiredAndMissing}
          isPacienteRequiredAndMissing={isPacienteRequiredAndMissing}
          almacenOptions={almacenOptions}
          pacienteOptions={pacienteOptions}
          admisionOptions={admisionOptions}
          medicoOptions={medicoOptions}
          admisionesItems={admisionesData?.items ?? []}
          loadingPacientes={loadingPacientes}
          loadingAdmisiones={loadingAdmisiones}
          loadingMedicos={loadingMedicos}
          onPacienteSearchChange={setPacienteSearch}
          onAdmisionSearchChange={setAdmisionSearch}
          onMedicoSearchChange={setMedicoSearch}
        />

        {/* SECCIÓN 2: MEDICAMENTOS E INSUMOS */}
        <div className="p-4 sm:p-5 rounded-xl bg-card border border-border/50 flex flex-col gap-4 shadow-xs">
          <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 pb-2 border-b border-border/30">
            <div className="flex items-center gap-2 shrink-0 flex-wrap">
              <Package className="size-4 text-teal-600" />
              <span className="text-xs font-bold text-foreground uppercase tracking-wider whitespace-nowrap">
                2. Medicamentos e Insumos a Dispensar
              </span>
              <Badge
                variant="secondary"
                className="text-[11px] h-5 px-2 font-mono font-medium whitespace-nowrap shrink-0"
              >
                {totalItemsCount} {totalItemsCount === 1 ? "artículo" : "artículos"}
              </Badge>
            </div>

            <div className="flex flex-col sm:flex-row items-stretch sm:items-center gap-2 w-full sm:w-auto">
              {/* Buscador Rápido (+1 a existente) */}
              <div className="w-full sm:w-64 md:w-72">
                <Autocomplete
                  key={quickAddKey}
                  value=""
                  disabled={!selectedAlmacenId}
                  onValueChange={(v) => {
                    if (!v) return;
                    handleAddMedicineQuick(Number(v));
                    setQuickAddKey((k) => k + 1);
                  }}
                  options={quickAddOptions}
                  allowCustomValue={false}
                  isLoading={loadingStock}
                  placeholder={
                    !selectedAlmacenId
                      ? "Seleccione un almacén primero..."
                      : "➕ Agregar medicamento rápido..."
                  }
                  emptyText={
                    !selectedAlmacenId
                      ? "Seleccione un almacén primero."
                      : "Sin medicamentos con stock."
                  }
                  className="h-8 text-xs border-teal-500/30 bg-teal-500/5 placeholder:text-teal-700/70 dark:placeholder:text-teal-300/70"
                />
              </div>

              <div className="flex items-center gap-2 justify-end shrink-0">
                {fields.length > 1 && (
                  <Button
                    type="button"
                    size="sm"
                    variant="ghost"
                    onClick={handleClearAllRows}
                    className="h-8 text-xs px-2 text-muted-foreground hover:text-destructive cursor-pointer shrink-0"
                  >
                    <RotateCcw className="size-3 mr-1" />
                    Reiniciar
                  </Button>
                )}

                <Button
                  type="button"
                  size="sm"
                  variant="outline"
                  onClick={handleAddRow}
                  title="Atajo: F2"
                  className="h-8 text-xs px-3 gap-1.5 text-teal-600 border-teal-500/30 hover:bg-teal-500/5 cursor-pointer font-medium whitespace-nowrap shrink-0"
                >
                  <Plus className="size-3.5" />
                  <span>Agregar Línea</span>
                  <kbd className="hidden sm:inline-block ml-1 text-[9px] px-1 py-0.2 rounded bg-muted/80 text-muted-foreground font-mono">
                    F2
                  </kbd>
                </Button>
              </div>
            </div>
          </div>

          {/* Alerta de duplicados con consolidación en un clic */}
          {hasDuplicates && (
            <div className="p-2.5 rounded-lg bg-amber-500/10 border border-amber-500/25 text-amber-800 dark:text-amber-300 text-xs flex flex-col sm:flex-row sm:items-center justify-between gap-2">
              <div className="flex items-center gap-2">
                <AlertTriangle className="size-4 shrink-0 text-amber-600 dark:text-amber-400" />
                <span className="leading-tight">
                  Hay medicamentos repetidos en la orden. Puedes consolidar sus cantidades para evitar duplicados en el ticket.
                </span>
              </div>
              <Button
                type="button"
                size="sm"
                variant="outline"
                onClick={handleConsolidateDuplicates}
                className="w-full sm:w-auto h-7 text-[11px] px-2.5 border-amber-500/40 text-amber-700 dark:text-amber-300 hover:bg-amber-500/20 font-semibold gap-1 cursor-pointer shrink-0"
              >
                <Sparkles className="size-3" />
                <span>Consolidar duplicados</span>
              </Button>
            </div>
          )}

          {/* LISTA ULTRA COMPACTA: ADAPTABLE A PANTALLAS PEQUEÑAS Y APTA PARA 20+ ITEMS */}
          <div className="rounded-xl border border-border/40 bg-card overflow-x-auto max-h-[480px] overflow-y-auto shadow-2xs">
            <table className="w-full min-w-[680px] table-fixed text-left text-xs border-collapse">
              <thead className="sticky top-0 z-10 bg-muted/95 backdrop-blur border-b border-border/40 text-muted-foreground font-semibold text-[10px] uppercase tracking-wider">
                <tr className="h-7">
                  <th className="px-1 py-1 w-6 text-center whitespace-nowrap">#</th>
                  <th className="px-1.5 py-1 min-w-[210px] whitespace-nowrap">
                    Medicamento / Insumo *
                  </th>
                  <th className="px-1 py-1 w-24 whitespace-nowrap">Lote</th>
                  <th className="px-1 py-1 w-12 text-center whitespace-nowrap">Stock</th>
                  <th className="px-1 py-1 w-14 text-center whitespace-nowrap">Cant. *</th>
                  <th className="px-1 py-1 w-20 text-right whitespace-nowrap">
                    P. Unit.
                  </th>
                  <th className="px-1 py-1 w-20 text-right whitespace-nowrap">
                    Desc.
                  </th>
                  <th className="px-1.5 py-1 w-20 text-right whitespace-nowrap">
                    Subtotal
                  </th>
                  <th className="px-0.5 py-1 w-6 text-center whitespace-nowrap">
                    <span className="sr-only">Acciones</span>
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border/40">
                {renderDetallesRows()}
              </tbody>
            </table>
          </div>
        </div>

        {/* FOOTER UNIFICADO DE TOTALES Y ACCIONES */}
        <DispensacionFooterSummary
          totalItemsCount={totalItemsCount}
          totalCantidad={totalCantidad}
          totalDescuento={totalDescuento}
          calculatedTotal={calculatedTotal}
          isEditMode={isEditMode}
          isSaving={isSaving}
          canSave={fields.length > 0}
          isEditableState={
            !isEditMode || isEstadoPendientePago(dispensacionExistente?.estado)
          }
          onCancel={handleBackNavigation}
          onSaveAndNew={() => {
            void handleSubmit((vals) => handleSaveOrder(vals, "new_order"))();
          }}
          onSaveAndClose={() => {
            void handleSubmit((vals) => handleSaveOrder(vals, "close"))();
          }}
        />
      </form>

      {/* MODAL DIRECTO DE COBRO Y ENTREGA TRAS EMISIÓN */}
      <DispensacionCobrarDialog
        open={Boolean(createdForCobro)}
        onOpenChange={(open) => {
          if (!open) {
            setCreatedForCobro(null);
            router.push("/farmacia/dispensaciones");
          }
        }}
        dispensacion={createdForCobro}
        onSuccessCallback={() => {
          setCreatedForCobro(null);
          router.push("/farmacia/dispensaciones");
        }}
      />

      {/* MODAL DIRECTO DE ENTREGA (SI FUE AUTORIZADA POR ADMISIÓN HOSPITALARIA) */}
      <DispensacionEntregarDialog
        open={Boolean(createdForEntrega)}
        onOpenChange={(open) => {
          if (!open) {
            setCreatedForEntrega(null);
            router.push("/farmacia/dispensaciones");
          }
        }}
        dispensacion={createdForEntrega}
        onSuccessCallback={() => {
          setCreatedForEntrega(null);
          router.push("/farmacia/dispensaciones");
        }}
      />

      {/* MODAL DE CONFIRMACIÓN PARA SALIR CON DATOS CARGADOS */}
      <Dialog open={showConfirmClose} onOpenChange={setShowConfirmClose}>
        <DialogContent className="max-w-md p-5 rounded-xl">
          <DialogHeader className="gap-1.5">
            <DialogTitle className="flex items-center gap-2 text-destructive text-base">
              <AlertTriangle className="size-5" />
              ¿Descartar orden en curso?
            </DialogTitle>
            <DialogDescription className="text-xs text-muted-foreground leading-relaxed">
              Hay medicamentos y datos ingresados en esta orden de dispensación. Si sales ahora, se perderá la información sin emitir a Caja.
            </DialogDescription>
          </DialogHeader>
          <DialogFooter className="gap-2 pt-3">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => setShowConfirmClose(false)}
              className="text-xs h-8 cursor-pointer"
            >
              Continuar editando
            </Button>
            <Button
              type="button"
              variant="destructive"
              size="sm"
              onClick={() => {
                setShowConfirmClose(false);
                router.push("/farmacia/dispensaciones");
              }}
              className="text-xs h-8 cursor-pointer"
            >
              Descartar y salir
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}
