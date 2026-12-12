import axios, {
    AxiosError,
    type AxiosInstance,
    type AxiosResponse,
} from "axios";

import { env } from "@/lib/env";

export type ApiErrorResponse = {
    title?: string;
    detail?: string;
    message?: string;
    status?: number;
    errors?: Record<string, string[]>;
};

export const apiClient: AxiosInstance = axios.create({
    baseURL: env.apiUrl,
    timeout: 15_000,
    withCredentials: true,
    headers: {
        Accept: "application/json",
        "Content-Type": "application/json",
        // La sesión viaja en una cookie HttpOnly; esta cabecera obliga a una petición CORS previa
        // en las escrituras y la API la exige como defensa contra CSRF.
        "X-Clinica-Client": "web",
    },
});

// Versiones anteriores guardaban el JWT en localStorage; se elimina para no dejarlo expuesto.
if (typeof window !== "undefined") {
    localStorage.removeItem("auth_token");
}

apiClient.interceptors.response.use(
    (response: AxiosResponse) => response,

    async (error: AxiosError<ApiErrorResponse>) => {
        if (!error.response) {
            return Promise.reject(
                new Error(
                    "No se pudo conectar con el servidor. Verifica tu conexión.",
                ),
            );
        }

        const status = error.response.status;
        const requestUrl = error.config?.url ?? "";
        const isAuthRequest = requestUrl.includes("/auth/login") ||
            requestUrl.includes("/auth/me") ||
            requestUrl.includes("/auth/logout");

        switch (status) {
            case 401:
                console.warn("La sesión no es válida o ha expirado.");
                if (!isAuthRequest && typeof window !== "undefined") {
                    window.location.replace("/login");
                }

                break;

            case 403:
                console.warn("No tienes permisos para realizar esta acción.");
                break;

            case 404:
                console.warn("El recurso solicitado no existe.");
                break;

            default:
                if (status >= 500) {
                    console.error("Ocurrió un error interno en el servidor.");
                }

                break;
        }

        return Promise.reject(error);
    },
);