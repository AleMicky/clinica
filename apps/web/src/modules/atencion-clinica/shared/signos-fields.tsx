"use client";

import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import type { SignosFormValues } from "./signos-form";

const CAMPOS: Array<{ key: keyof SignosFormValues; label: string; step?: string }> = [
  { key: "temperatura", label: "Temp. (°C)", step: "0.1" },
  { key: "frecuenciaCardiaca", label: "Frec. cardiaca" },
  { key: "frecuenciaRespiratoria", label: "Frec. resp." },
  { key: "presionSistolica", label: "P. sistólica" },
  { key: "presionDiastolica", label: "P. diastólica" },
  { key: "saturacionOxigeno", label: "SpO₂ (%)" },
];

interface SignosFieldsProps {
  readonly values: SignosFormValues;
  readonly onChange: (values: SignosFormValues) => void;
}

export function SignosFields({ values, onChange }: SignosFieldsProps) {
  return (
    <div className="grid grid-cols-2 sm:grid-cols-3 gap-2.5">
      {CAMPOS.map((c) => (
        <div key={c.key} className="space-y-1">
          <Label className="text-[11px]">{c.label}</Label>
          <Input
            type="number"
            step={c.step ?? "1"}
            min={0}
            value={values[c.key]}
            onChange={(e) => onChange({ ...values, [c.key]: e.target.value })}
            className="h-8 text-xs"
          />
        </div>
      ))}
    </div>
  );
}
