# Sistema de Gestión Clínica (HIS / ERP)

Monorepo del sistema integral de gestión hospitalaria y clínica, compuesto por una API modular en **.NET 10** y una aplicación web en **Next.js 16**.

## 📁 Estructura del Monorepo

```text
├── apps/
│   ├── api/                 # Backend ASP.NET Core (.NET 10, EF Core, SQL Server)
│   │   ├── Data/            # DbContext, configuraciones EF Core y Seeds
│   │   ├── Migrations/      # Migraciones Code-First de base de datos
│   │   ├── Modules/         # Módulos de dominio (Vertical Slices)
│   │   └── Shared/          # Infraestructura transversal (CRUD, Paginación, JWT, Excel/PDF)
│   ├── api.Tests/           # Pruebas automáticas del backend (xUnit)
│   └── web/                 # Frontend Next.js 16 (React 19, Tailwind v4, TanStack Query)
│       └── src/
│           ├── app/         # App Router (rutas agrupadas en auth y dashboard)
│           ├── components/  # Componentes UI (shadcn), layout y compartidos
│           ├── lib/         # Clientes HTTP, SignalR, React Query y utilidades
│           ├── modules/     # Módulos de dominio simétricos al backend
│           └── providers/   # Providers de autenticación, tema y notificaciones
├── compose.yml              # Entorno Docker de desarrollo
├── compose.prod.yml         # Entorno Docker de producción
├── deploy.sh                # Script de despliegue
└── clinica.sln              # Solución de Visual Studio
```

## 🚀 Requisitos Previos

- **Docker** y **Docker Compose** (para SQL Server 2022)
- **.NET 10 SDK**
- **Bun** (v1.3+) o **Node.js** (v20+)

## 🛠️ Puesta en Marcha (Desarrollo)

### 1. Base de Datos (SQL Server)

1. Copia el archivo de variables de entorno en la raíz:
   ```bash
   cp .env.example .env
   ```
2. Define `SQLSERVER_PASSWORD` y `JWT_SECRET_KEY` en `.env` (`openssl rand -base64 48` genera una clave). El compose no arranca si faltan.
3. Levanta el contenedor de SQL Server:
   ```bash
   docker compose up -d sqlserver
   ```

### 2. Backend (`apps/api`)

Los secretos **no** están en el repositorio. En desarrollo se guardan con *user-secrets* (fuera del repo):

```bash
cd apps/api
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=ClinicaDb;User Id=sa;Password=<la de .env>;TrustServerCertificate=True;Encrypt=False"
dotnet user-secrets set "Jwt:SecretKey" "$(openssl rand -base64 48)"
```

Luego:

```bash
dotnet ef database update
dotnet run
```

La API no arranca si falta `Jwt:SecretKey` (mínimo 32 bytes) o la cadena de conexión.
- **API Base URL**: `http://localhost:5011/api/v1`
- **Documentación Scalar UI**: `http://localhost:5011/scalar/v1`

### 3. Frontend (`apps/web`)

```bash
cd apps/web
bun install
bun dev
```
- **Web App**: `http://localhost:3000`

## 🔐 Configuración y secretos

| Dato | Desarrollo | Producción / Docker |
| :--- | :--- | :--- |
| Cadena de conexión | user-secrets `ConnectionStrings:DefaultConnection` | variable `CONNECTION_STRING` (`.env`) |
| Clave JWT | user-secrets `Jwt:SecretKey` | variable `JWT_SECRET_KEY` (`.env`); `deploy.sh` la genera si falta |
| Contraseña de SQL Server | `.env` → `SQLSERVER_PASSWORD` | `.env` |

Nunca subas `.env` ni pongas claves en `appsettings*.json`: una prueba automática falla si lo haces.
Usa una clave JWT distinta en cada entorno; cambiarla cierra todas las sesiones activas.

## 🧪 Pruebas

```bash
dotnet test apps/api.Tests
```

Las pruebas llaman a los servicios reales de la API (inventario, recepción de compra, cobros y
dispensación de farmacia) sobre una base de datos en memoria; no necesitan SQL Server ni Docker.
Limitaciones conocidas: la base en memoria no soporta transacciones ni SQL relacional, así que el
`CorrelativoService` se sustituye por un doble de prueba y no se verifican rollbacks.

## 📦 Módulos del Dominio

| Módulo | Descripción |
| :--- | :--- |
| **Recepción** | Admisión de pacientes, directorio y fichas clínicas |
| **Servicios** | Catálogo de prestaciones, tarifarios y convenios/seguros |
| **Quirófano** | Programación de cirugías, equipo médico y gasto quirúrgico |
| **Farmacia** | Dispensación de medicamentos y control de recetas |
| **Almacenes** | Inventario, lotes/partidas, kardex, transferencias, ajustes y bajas |
| **Compras** | Proveedores, solicitudes, cotizaciones, órdenes y recepciones |
| **Ventas** | Punto de venta, facturación, distribución de pagadores y reportes |
| **Cajas** | Turnos de caja, cobros, devoluciones, movimientos y arqueos |
| **Recursos Humanos** | Empleados, médicos, especialidades, áreas y cargos |
| **Parámetros** | Catálogos maestros, monedas, tipos de cambio, bancos y métodos de pago |
| **Seguridad** | Usuarios, roles, menús dinámicos y autenticación JWT |
| **Notificaciones** | Alertas y avisos en tiempo real mediante SignalR |

