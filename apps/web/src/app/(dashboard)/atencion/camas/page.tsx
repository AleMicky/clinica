import type { Metadata } from "next";
import { CamaModuleView } from "@/modules/atencion-clinica/internacion";

export const metadata: Metadata = {
  title: "Camas | Atención Clínica",
};

export default function CamasPage() {
  return <CamaModuleView />;
}
