# Manual técnico — Guest Stay Portal

Para quien instala, despliega o mantiene el código. El manual de usuario cubre el uso del panel y del portal del huésped; este documento cubre arquitectura, configuración, base de datos y despliegue.

## 1. Arquitectura

Monolito modular en un solo proyecto web: **ASP.NET Core 10 (Razor Pages)**, **EF Core**, **SQL Server** (2016+). No hay frontend separado ni API pública — todo se sirve desde `src/GuestStayPortal.Web`.

```
src/GuestStayPortal.Web/
  Pages/Admin/            panel del anfitrión (login, dashboard, reservas, propiedad, servicios)
  Endpoints/              código QR, webhook de PayPal, pagos del huésped, tarea programada
  Modules/
    Auth/                 login, sesiones de administrador, límite de intentos, bootstrap
    Properties/           datos de la propiedad
    Reservations/         reglas, casos de uso e historial de reservas
    GuestAccess/           acceso del huésped, ventana de acceso, límite de intentos
    Services/              servicios (luz, late check-out), condiciones versionadas, bloqueos de fecha
    Orders/                pedidos con instantánea y vencimiento
    Payments/              pagos con PayPal y webhook
    Notifications/         avisos por correo (Resend) al anfitrión
    Audit/                 registro de auditoría
  Shared/
    Config/                opciones tipadas y validación al arrancar
    Database/              PortalDbContext, entidades y conversiones
    Errors/                AppError y cuerpo de error uniforme
    Logging/                redacción de secretos y línea de log JSON
    I18n/, Time/            idioma (ES/EN) y zonas horarias
    Security/               SessionToken
  Migrations/              migraciones de EF Core (generadas; no se aplican solas al arrancar)
```

No hay procesos en segundo plano: lo único programado (vencimiento de pedidos) se dispara por una llamada HTTP externa (ver §6).

## 2. Requisitos

- SDK de .NET indicado en `global.json` (10.0.x).
- SQL Server 2016 o superior (Express alcanza).
- Para pagos: una app de PayPal (sandbox o live).
- Para correos: una cuenta de Resend con dominio verificado.

## 3. Configuración

Toda la configuración obligatoria está documentada en `README.md` (sección "Configuración obligatoria") y en `src/GuestStayPortal.Web/appsettings.Example.json`. Resumen:

| Variable | Obligatoria | Notas |
|---|---|---|
| `ConnectionStrings__Default` | Sí | Cadena de conexión SQL Server |
| `App__BaseUrl` | Sí | URL pública, `https://`, sin barra final |
| `Security__SessionSecret` / `AccessHmacSecret` / `JobsSecret` | Sí | 32+ caracteres, los 3 distintos entre sí |
| `PayPal__Env` / `ClientId` / `ClientSecret` | Sí | `WebhookId` obligatorio solo con `Env=live` |
| `Resend__ApiKey` / `From` | Sí | `From` debe ser de un dominio verificado en Resend |
| `Admin__BootstrapEmail` / `BootstrapPassword` | Solo 1er arranque | Retirar después de crear el admin |

Si falta una clave obligatoria o es inválida, la aplicación **no arranca**; el mensaje de error nombra la clave, nunca el valor. Ningún secreto va en el repositorio: `appsettings.Development.json`, `appsettings.Production.json` y `.env` están en `.gitignore`.

## 4. Base de datos

La aplicación **no aplica migraciones al arrancar**. El esquema se crea aparte, de dos formas:

- **`dotnet ef database update`** (usa las migraciones versionadas en `Migrations/`); requiere `dotnet tool restore` (trae `dotnet-ef`, fijado en `.config/dotnet-tools.json`).
- **`esquema.sql`** (en la raíz del proyecto): script SQL idempotente generado con `dotnet ef migrations script --idempotent`. Se puede ejecutar varias veces sin romper nada — útil para igualar un entorno sin tocar `dotnet ef`. Con `sqlcmd` hace falta el flag **`-I`** (`QUOTED_IDENTIFIER ON`), porque el esquema usa índices filtrados; SSMS ya lo activa por defecto.

Para una versión nueva del código: regenerar `esquema.sql` (o correr las migraciones nuevas) **antes** de desplegar el código nuevo, nunca después.

Las llaves de `DataProtection` (antiforgery, cifrado de sesión) se guardan en la tabla `DataProtectionKey`, dentro de la misma base — no hay otro almacén que respaldar por separado.

## 5. Despliegue

1. **Publicar:**

   ```bash
   dotnet publish src/GuestStayPortal.Web -c Release -o publish
   ```

   Copiar la carpeta `publish/` al servidor y ejecutar `dotnet GuestStayPortal.Web.dll` (o el servicio/contenedor del proveedor) con las variables de entorno de §3, más `ASPNETCORE_ENVIRONMENT=Production`.

2. **Crear el esquema** en la base de producción antes del primer arranque del código nuevo (ver §4).

3. **Primer arranque:** con `Admin__BootstrapEmail` y `Admin__BootstrapPassword` (12+ caracteres) definidos. Entrar en `/admin/login`, configurar la propiedad y los servicios, y **retirar esas dos variables** del entorno.

4. **HTTPS obligatorio.** La app redirige a HTTPS y envía HSTS en producción. Si hay un proxy o balanceador que termina TLS delante del servidor (`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` si no está puesto), sin esto la comprobación de `Origin` falla y los pagos devuelven 403.

5. **Tarea programada** (§6) y **copias de seguridad** — ver tu propio mecanismo de cron/backup; esta versión no incluye los scripts auxiliares (`scripts/backup-db.ps1`/`restore-db.ps1`) de la versión completa del repositorio.

## 6. Tarea programada: vencimiento de pedidos

Un cron externo debe llamar cada 5 minutos a:

```bash
curl -fsS -X POST -H "X-Jobs-Secret: $JOBS_SECRET" https://<dominio>/internal/jobs/run
```

Cancela los pedidos pendientes vencidos; no devuelve datos y se puede repetir sin riesgo. Responde `204` si el secreto coincide con `Security__JobsSecret`, `401` si no. Sirve cualquier planificador (cron del servidor, el del proveedor, GitHub Actions con `schedule`, etc.).

## 7. PayPal — configuración paso a paso

1. [developer.paypal.com](https://developer.paypal.com) → **Apps & Credentials**. Sandbox para probar, Live para producción.
2. **Create App** (tipo "Merchant"). Copiar `Client ID` → `PayPal__ClientId`; "Show" en Secret → `PayPal__ClientSecret`.
3. `PayPal__Env=sandbox` o `live` según la app.
4. Webhook (obligatorio en `live`; la app no arranca sin él con `Env=live`): **Webhooks** → **Add Webhook**, URL `https://<dominio>/webhooks/paypal`, eventos `PAYMENT.CAPTURE.COMPLETED`, `PAYMENT.CAPTURE.REVERSED`, `PAYMENT.CAPTURE.DENIED`, `CUSTOMER.DISPUTE.CREATED`, `CUSTOMER.DISPUTE.UPDATED`, `CUSTOMER.DISPUTE.RESOLVED`. Copiar el *Webhook ID* → `PayPal__WebhookId`.
5. Antes de salir a producción: regenerar el Client Secret si estuvo expuesto alguna vez (chat, commit, log), y usar una app Live con credenciales propias, distintas de sandbox.

## 8. Resend — configuración paso a paso

1. [resend.com](https://resend.com) → **API Keys** → **Create API Key** (permiso "Sending") → `Resend__ApiKey`.
2. **Domains** → agregar el dominio, configurar los registros DNS (SPF/DKIM) que da Resend y esperar la verificación.
3. `Resend__From=Portal <portal@tu-dominio.com>`, con ese dominio ya verificado — si no, Resend rechaza el envío. Hasta verificar, `onboarding@resend.dev` solo entrega al correo de la cuenta de Resend.

## 9. Decisiones de arquitectura (resumen)

- **Sesiones propias**, no `ASP.NET Core Identity`: tokens opacos con hash en BD (`AdminSession`), revocables al cerrar sesión o cambiar contraseña.
- **Rate limiting persistente en BD** (`AdminLoginAttempt`, `GuestAccessAttempt`), no en memoria — sobrevive reinicios y escala horizontal.
- **Sin reembolsos en el producto**: un reembolso se hace a mano desde PayPal; el panel no lo expone.
- **Sin procesos en segundo plano**: lo programado (vencimiento de pedidos) es una llamada HTTP externa (§6), para no depender de un *worker* del hosting.
- **Pedidos inmutables**: cada `OrderItem` guarda una instantánea (precio, condiciones, versión) en el momento de aceptarse; cambiar el servicio después no altera pedidos ya hechos.
- **Condiciones versionadas**: un trigger de base de datos rechaza `UPDATE`/`DELETE` sobre `ServiceTermsVersion`.

## 10. Límites conocidos

- Sin límite de tasa en `/webhooks/paypal` ni en `/internal/jobs/run`; cada llamada con firma inválida cuesta una verificación (mitigado por secretos de 32+ caracteres).
- Los correos al anfitrión no se reintentan si fallan; el pago no se ve afectado.
- Sin verificación en dos pasos para el panel del anfitrión.
- Sin Content-Security-Policy general (el SDK de PayPal exige permisos amplios); sí hay `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy` y `no-store` en panel y portal del huésped.
- Esta versión mínima no incluye pruebas (`tests/`), CI (`.github/`) ni los scripts de backup/restore (`scripts/`) de la versión completa del repositorio de desarrollo.

## 11. Comandos de referencia

| Comando | Para qué |
|---|---|
| `dotnet tool restore` | Instala `dotnet-ef` (versión fijada en `.config/dotnet-tools.json`) |
| `dotnet restore` | Restaura paquetes NuGet |
| `dotnet build -warnaserror` | Compila; las advertencias cuentan como error |
| `dotnet run --project src/GuestStayPortal.Web --launch-profile https` | Ejecuta en local |
| `dotnet publish src/GuestStayPortal.Web -c Release -o publish` | Publica para producción |
| `dotnet ef database update --project src/GuestStayPortal.Web` | Aplica migraciones a la base configurada |
| `dotnet ef migrations script --idempotent --project src/GuestStayPortal.Web -o esquema.sql` | Regenera el script SQL idempotente |
