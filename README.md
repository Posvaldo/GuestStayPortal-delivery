# Guest Stay Portal

Portal web para un anfitrión y una propiedad: el huésped entra por QR y paga servicios opcionales con PayPal; el anfitrión administra reservas y servicios desde un panel.

Stack: ASP.NET Core 10 (Razor Pages), EF Core, SQL Server.

## Requisitos

- SDK de .NET indicado en `global.json` (10.0.x).
- SQL Server: Docker (`docker compose`) o uno ya instalado (LocalDB, Express, Developer — 2016+).

## Arranque local

1. Herramientas y paquetes:

   ```bash
   dotnet tool restore
   dotnet restore
   ```

2. Base de datos:
   - Con Docker: copiar `.env.example` a `.env`, definir `MSSQL_SA_PASSWORD` y:

     ```bash
     docker compose up -d
     ```

   - Sin Docker: tener a mano la cadena de conexión del servidor instalado, por ejemplo `Server=(localdb)\MSSQLLocalDB;Database=GuestStayPortal;Integrated Security=true;TrustServerCertificate=true`.

3. Configuración: copiar `src/GuestStayPortal.Web/appsettings.Example.json` a `src/GuestStayPortal.Web/appsettings.Development.json` (ignorado por git) y completar los valores. Los tres secretos de `Security` deben tener 32 caracteres o más. Si falta una clave o es inválida, la app no arranca y el error nombra la clave, nunca el valor.

4. Crear el esquema. La app **no** aplica migraciones al arrancar. Dos formas:

   - Con `dotnet ef` (recomendado, usa las migraciones en `src/GuestStayPortal.Web/Migrations`):

     ```bash
     dotnet ef database update --project src/GuestStayPortal.Web
     ```

     Toma la cadena de conexión de la variable de entorno `ConnectionStrings__Default`; definirla en la terminal antes de ejecutar el comando.

   - Con el script SQL idempotente incluido (`esquema.sql`), ejecutándolo con `sqlcmd` (con `-I`, por los índices filtrados) o SSMS contra la base de datos vacía.

5. Primer administrador: definir `Admin__BootstrapEmail` y `Admin__BootstrapPassword` (12+ caracteres) en la configuración o en `.env`, y arrancar la app una vez — crea el usuario si no existe. Después retirar ambas claves (si ya hay un administrador, se ignoran).

6. Ejecutar:

   ```bash
   dotnet run --project src/GuestStayPortal.Web --launch-profile https
   ```

   La URL aparece en la consola (`https://localhost:<puerto>`).

## Configuración obligatoria (`.env` o `appsettings.Development.json`)

| Variable | Para qué |
|---|---|
| `ConnectionStrings__Default` | Conexión a SQL Server |
| `App__BaseUrl` | URL pública base, sin barra final |
| `Security__SessionSecret`, `Security__AccessHmacSecret`, `Security__JobsSecret` | 32+ caracteres cada uno, distintos entre sí |
| `PayPal__Env`, `PayPal__ClientId`, `PayPal__ClientSecret`, `PayPal__WebhookId` | Pagos. `WebhookId` opcional en `sandbox`, obligatorio en `live` |
| `Resend__ApiKey`, `Resend__From` | Correos al anfitrión (pagos, disputas) |

Ningún secreto va en el repositorio.

### Cómo conseguir las credenciales de PayPal

1. [developer.paypal.com](https://developer.paypal.com) → login → **Apps & Credentials**.
2. Sandbox para probar, Live para producción (toggle arriba).
3. **Create App**, nombre cualquiera, tipo "Merchant".
4. Copiar `Client ID` → `PayPal__ClientId`. Click "Show" en Secret → `PayPal__ClientSecret`.
5. `PayPal__Env=sandbox` o `live` según la app creada.
6. Webhook (obligatorio solo en `live`): en la misma app, sección **Webhooks** → **Add Webhook** → URL `https://tu-dominio.com/webhooks/paypal`, evento `PAYMENT.CAPTURE.COMPLETED`. Copiar el *Webhook ID* → `PayPal__WebhookId`.

### Cómo conseguir las credenciales de Resend

1. [resend.com](https://resend.com) → login → **API Keys** → **Create API Key** (permiso "Sending") → copiar → `Resend__ApiKey`.
2. **Domains** → agregar tu dominio, configurar los registros DNS que da (SPF/DKIM) y esperar verificación.
3. `Resend__From=Portal <portal@tu-dominio.com>` con dominio ya verificado (si no, Resend rechaza el envío).

## Panel del anfitrión

`/admin`, con sesión de administrador (`/admin/login`). No hay auto-registro ni recuperación de contraseña — solo el bootstrap del paso 5.

## Acceso del huésped

`https://<dominio>/p/<código público>` — URL codificada en el QR de la propiedad, generado desde `/admin/property`.

## Manual técnico

Arquitectura, despliegue, base de datos y decisiones: ver [MANUAL-TECNICO.md](MANUAL-TECNICO.md).
