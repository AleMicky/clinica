"use client";

import { LoaderCircle, LogOut } from "lucide-react";

import { Button } from "@/components/ui/button";
import { useLogout } from "../hooks/use-logout";
import { hardNavigate } from "@/lib/navigation";

export function LogoutButton() {
    const logoutMutation = useLogout();

    async function handleLogout(): Promise<void> {
        try {
            await logoutMutation.mutateAsync();
        } finally {
            hardNavigate("/login");
        }
    }

    return (
        <Button
            type="button"
            variant="ghost"
            disabled={logoutMutation.isPending}
            onClick={handleLogout}
        >
            {logoutMutation.isPending ? (
                <LoaderCircle className="animate-spin" />
            ) : (
                <LogOut />
            )}

            Cerrar sesión
        </Button>
    );
}