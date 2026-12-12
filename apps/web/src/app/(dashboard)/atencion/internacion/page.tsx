import type { Metadata } from "next";
import { InternacionModuleView } from "@/modules/atencion-clinica/internacion";

export const metadata: Metadata = {
  title: "Internación | Atención Clínica",
};

export default function InternacionPage() {
  return <InternacionModuleView />;
}
