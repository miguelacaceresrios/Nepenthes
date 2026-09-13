# GymDrinks — Gestión de bebidas para gimnasio

Sistema para controlar inventario, ventas en mostrador, proveedores, compras y ganancias de las bebidas que vende un gimnasio (agua, hidratantes, energéticas, proteína lista para tomar…), con reportes para el administrador y un punto de venta rápido para recepción.

- **Backend:** .NET 10 (ASP.NET Core Web API) en capas Domain / Application / Infrastructure / API, Entity Framework Core 10 y SQL Server 2022.
- **Frontend:** Astro 7 (SSR) con islas de React 19, Tailwind CSS 4, TanStack Query y Recharts.
- **Despliegue:** Docker Compose (SQL Server + migraciones + API + frontend + Caddy con HTTPS automático).

---

## Contenido

1. [Funcionalidades](#funcionalidades)
2. [Inicio rápido con Docker](#inicio-rápido-con-docker)
3. [Variables de entorno](#variables-de-entorno)
4. [Desarrollo local sin Docker](#desarrollo-local-sin-docker)
5. [Tests](#tests)
6. [Base de datos y migraciones](#base-de-datos-y-migraciones)
7. [Documentación de la API](#documentación-de-la-api)
8. [Despliegue en un VPS](#despliegue-en-un-vps)
9. [Reglas de negocio](#reglas-de-negocio)
10. [Seguridad](#seguridad)
11. [Arquitectura y estructura](#arquitectura-y-estructura)
12. [Solución de problemas](#solución-de-problemas)

---

## Funcionalidades

| Módulo | Qué incluye | Roles |
|---|---|---|
| **Punto de venta** | Cuadrícula táctil por categoría, búsqueda y lector de código de barras, carrito, efectivo con cálculo de cambio, transferencia y tarjeta, ticket PDF de 80 mm, atajos de teclado (F2 buscar, F6–F8 método de pago, F9 cobrar) | Administrador, Cajero |
| **Ventas** | Historial con filtros, detalle, reimpresión de ticket, **anulación con motivo** (devuelve el stock) y **corrección** (anula y reabre el POS con los productos) | Administrador (todas), Cajero (las suyas, dentro de la ventana configurada) |
| **Consulta de stock** | Existencias actuales con indicador de bajo stock | Administrador, Cajero |
| **Inventario** | CRUD de productos (SKU, código de barras, categoría, marca, unidad, costo, precio, stock mínimo), catálogos, historial de movimientos, ajustes (entrada, salida, merma, conteo físico), alertas automáticas de stock mínimo | Administrador |
| **Proveedores y compras** | CRUD de proveedores, registro de compras que suman stock y recalculan el costo promedio, anulación de compras | Administrador |
| **Usuarios** | Alta de usuarios con contraseña temporal, roles, activación/desactivación, restablecimiento de contraseña, bloqueo por intentos fallidos | Administrador |
| **Reportes** | Dashboard, ventas por día/semana/mes, productos más vendidos, ganancia bruta y neta, rotación de inventario, bajo stock; exportación a **Excel y PDF** | Administrador |
| **Auditoría** | Quién anuló una venta o compra, cambió un precio, ajustó stock, registró mermas o modificó usuarios (con valores antes/después, motivo e IP) | Administrador |

---

## Inicio rápido con Docker

**Requisitos:** Docker 24+ con Docker Compose v2. SQL Server en Linux necesita **x86_64** y al menos **2 GB de RAM libres** (recomendado 4 GB).

```bash
# 1. Configuración
cp .env.example .env
#    Edita .env: como mínimo MSSQL_SA_PASSWORD, JWT_SIGNING_KEY y ADMIN_PASSWORD.
#    Genera la clave JWT con:  openssl rand -base64 48

# 2. Construir y levantar todo
docker compose up -d --build

# 3. Seguir el arranque (la primera vez tarda 1–3 minutos)
docker compose logs -f migrator api
```

Cuando el contenedor `migrator` termine («Seed completado»), abre **http://localhost:8080**.

| Qué | Dónde |
|---|---|
| Aplicación | http://localhost:8080 |
| Swagger (documentación de la API) | http://localhost:8080/api/docs |
| Estado de la API | http://localhost:8080/api/health |

**Primer acceso:** usuario `admin` (o `ADMIN_USERNAME`) con la contraseña de `ADMIN_PASSWORD`. El sistema pide cambiarla en el primer inicio de sesión. Si activaste `SEED_DEMO_ACTIVITY=true`, también existe el usuario `cajero` (contraseña `DEMO_CASHIER_PASSWORD`) y 30 días de ventas ficticias para ver el dashboard con datos.

Comandos útiles:

```bash
docker compose ps                      # estado de los servicios
docker compose logs -f api             # logs de la API
docker compose down                    # detener (los datos se conservan en el volumen db-data)
docker compose down -v                 # detener y BORRAR la base de datos
docker compose up -d --build api web   # reconstruir tras cambiar código
```

---

## Variables de entorno

Se definen en `.env` (ver [`.env.example`](.env.example)). Docker Compose las traduce a la configuración de .NET (`Seccion__Clave`).

| Variable | Obligatoria | Por defecto | Descripción |
|---|---|---|---|
| `MSSQL_SA_PASSWORD` | Sí | — | Contraseña de SQL Server (política de complejidad de SQL Server). |
| `JWT_SIGNING_KEY` | Sí | — | Clave HMAC de los tokens, mínimo 32 caracteres aleatorios. |
| `ADMIN_PASSWORD` | Primer arranque | — | Contraseña inicial del administrador (8+ caracteres, letras y números). |
| `ADMIN_USERNAME` | No | `admin` | Usuario del administrador inicial. |
| `SITE_ADDRESS` | No | `:80` | `:80` en local; tu dominio en producción (activa HTTPS automático). |
| `ACME_EMAIL` | Producción | `admin@example.com` | Correo para Let's Encrypt. |
| `HTTP_PORT` / `HTTPS_PORT` | No | `8080` / `8443` | Puertos publicados por Caddy. En producción usa `80` / `443`. |
| `COOKIE_SECURE` | No | `true` | Cookies solo por HTTPS. `false` únicamente para pruebas en red local sin HTTPS. |
| `DB_NAME` | No | `GymDrinks` | Nombre de la base de datos. |
| `JWT_ACCESS_TOKEN_MINUTES` | No | `15` | Vida del token de acceso. |
| `REFRESH_TOKEN_HOURS` | No | `12` | Vida de la sesión (un turno). |
| `SALES_CASHIER_VOID_WINDOW_MINUTES` | No | `30` | Minutos en que un cajero puede anular sus propias ventas. |
| `SWAGGER_ENABLED` | No | `true` | Publica `/api/docs`. |
| `BUSINESS_NAME`, `CURRENCY_CODE`, `TIME_ZONE` | No | `Mi Gimnasio`, `COP`, `America/Bogota` | Datos iniciales del negocio (editables luego en *Configuración*). |
| `SEED_SAMPLE_CATALOG` | No | `true` | Crea un catálogo de ejemplo si la base está vacía. |
| `SEED_DEMO_ACTIVITY` | No | `false` | Genera ventas/compras ficticias y el usuario `cajero`. **No usar en producción.** |
| `DEMO_CASHIER_PASSWORD` | Si hay demo | — | Contraseña del cajero de demostración. |

Otros ajustes de la API (bloqueo de cuenta, CORS, etc.) están en [`backend/src/GymDrinks.Api/appsettings.json`](backend/src/GymDrinks.Api/appsettings.json) y pueden sobrescribirse con variables de entorno, por ejemplo `Security__MaxFailedLoginAttempts=5`.

---

## Desarrollo local sin Docker

**Requisitos:** [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0), Node.js 22.12+, y un SQL Server (el más simple es el contenedor oficial).

```bash
# 1. SQL Server en Docker (la contraseña coincide con appsettings.Development.json)
docker run -d --name gymdrinks-sql -p 1433:1433 \
  -e ACCEPT_EULA=Y -e MSSQL_PID=Express -e "MSSQL_SA_PASSWORD=GymDrinks_Dev_2026" \
  mcr.microsoft.com/mssql/server:2022-latest

# 2. API — http://localhost:5080 (aplica migraciones y seed al arrancar en Development)
cd backend
dotnet run --project src/GymDrinks.Api

# 3. Frontend — http://localhost:4321 (redirige /api a la API local)
cd frontend
npm install
npm run dev
```

En desarrollo el seed crea `admin` / `Admin12345` y `cajero` / `Cajero12345` con 30 días de actividad de demostración. Para cambiar valores locales sin tocar archivos versionados, crea `backend/src/GymDrinks.Api/appsettings.Local.json` (está en `.gitignore`).

Scripts del frontend:

| Comando | Uso |
|---|---|
| `npm run dev` | Servidor de desarrollo con recarga. |
| `npm run check` | Verificación de tipos (TypeScript + Astro). |
| `npm run build` / `npm start` | Build de producción y arranque. |
| `npm run api:types` | Regenera `src/lib/api/schema.d.ts` desde el OpenAPI de la API en ejecución. |

---

## Tests

```bash
cd backend
dotnet test --solution GymDrinks.slnx
```

Cubren la lógica de negocio crítica:

- **Dominio:** descuento de stock, stock insuficiente, costo promedio ponderado, conteo físico, creación de ventas (precios congelados, cambio en efectivo, líneas repetidas), anulación y su política por rol, compras y su anulación, bloqueo de cuentas.
- **Aplicación (SQLite en memoria, modelo real de EF Core):** registro de ventas con movimientos y alertas, atomicidad ante stock insuficiente, anulación con auditoría, ventana del cajero, corrección de ventas, compras y facturas duplicadas.
- **Reportes:** ganancia bruta y neta, agrupación por día local del negocio y por semana, ranking de productos, métodos de pago, rotación de inventario, exclusión de ventas anuladas y reconstrucción del stock histórico.

---

## Base de datos y migraciones

Las migraciones están versionadas en `backend/src/GymDrinks.Infrastructure/Persistence/Migrations`. En Docker las aplica el servicio `migrator` (`dotnet GymDrinks.Api.dll migrate`) antes de levantar la API. En desarrollo se aplican al arrancar la API.

```bash
cd backend
dotnet tool restore

# Crear una migración tras cambiar el modelo
dotnet ef migrations add NombreDelCambio \
  --project src/GymDrinks.Infrastructure --startup-project src/GymDrinks.Infrastructure \
  --output-dir Persistence/Migrations

# Generar el script SQL idempotente (para revisarlo o aplicarlo a mano)
dotnet ef migrations script --idempotent \
  --project src/GymDrinks.Infrastructure --startup-project src/GymDrinks.Infrastructure -o migrate.sql
```

**Modelo de datos:** `Categories`, `Brands`, `UnitsOfMeasure`, `Products`, `InventoryMovements`, `StockAlerts`, `Sales`, `SaleItems`, `Suppliers`, `Purchases`, `PurchaseItems`, `Users`, `RefreshTokens`, `AuditLogs` y `BusinessSettings`. Incluye claves foráneas con borrado restringido, índices únicos filtrados (SKU, código de barras, factura vigente por proveedor, una alerta abierta por producto), restricciones `CHECK` (stock nunca negativo, cantidades positivas) y `rowversion` para concurrencia optimista.

---

## Documentación de la API

Swagger UI en **`/api/docs`** y el documento OpenAPI en **`/api/openapi/v1.json`**.

**Autenticación:**

- El frontend usa cookies `httpOnly` (`gd_access` y `gd_refresh`); JavaScript nunca ve los tokens.
- Para probar desde Swagger: ejecuta `POST /api/auth/login`, copia `accessToken`, pulsa **Authorize** y pégalo.
- El token de acceso dura 15 minutos; `POST /api/auth/refresh` lo renueva rotando el refresh token.

**Formato de errores** (RFC 9457, siempre igual):

```json
{
  "type": "https://httpstatuses.io/409",
  "title": "Regla de negocio",
  "status": 409,
  "detail": "Stock insuficiente para 'Red Bull 250 ml': disponible 2, solicitado 3.",
  "code": "inventory.insufficient_stock",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00"
}
```

| Código HTTP | Cuándo |
|---|---|
| 400 | Validación (`errors` agrupa los mensajes por campo, p. ej. `items[0].quantity`). |
| 401 | Sin sesión, sesión expirada o credenciales incorrectas. |
| 403 | Sin permisos para la acción, o contraseña temporal pendiente de cambio. |
| 404 | El recurso no existe. |
| 409 | Regla de negocio o conflicto (stock insuficiente, SKU duplicado, venta ya anulada…). |
| 429 | Límite de solicitudes excedido (incluye `Retry-After`). |

---

## Despliegue en un VPS

Probado para Linux x86_64 con Docker (Ubuntu 22.04/24.04 o Debian 12). Recomendado: 2 vCPU y 4 GB de RAM.

1. **Instala Docker** siguiendo la guía oficial y abre los puertos 80 y 443 en el firewall.
2. **Apunta el dominio** (registro DNS tipo `A`) a la IP del VPS.
3. **Copia el proyecto** y crea el `.env`:
   ```bash
   git clone <tu-repositorio> gymdrinks && cd gymdrinks
   cp .env.example .env
   ```
4. **Configura producción** en `.env`:
   ```dotenv
   SITE_ADDRESS=bebidas.tugimnasio.com
   ACME_EMAIL=tu-correo@dominio.com
   HTTP_PORT=80
   HTTPS_PORT=443
   COOKIE_SECURE=true
   MSSQL_SA_PASSWORD=<clave fuerte>
   JWT_SIGNING_KEY=<openssl rand -base64 48>
   ADMIN_PASSWORD=<clave temporal>
   SEED_DEMO_ACTIVITY=false
   SEED_SAMPLE_CATALOG=false   # si vas a cargar tu propio catálogo
   SWAGGER_ENABLED=false       # opcional
   ```
5. **Levanta el sistema:** `docker compose up -d --build`. Caddy obtiene el certificado HTTPS automáticamente.
6. **Entra con el administrador**, cambia la contraseña, revisa *Configuración* (nombre, NIT, moneda, zona horaria) y crea los usuarios de recepción.

**Actualizar a una nueva versión:**

```bash
git pull
docker compose up -d --build   # el migrator aplica las migraciones nuevas antes de reiniciar la API
```

**Copias de seguridad** (programa esto con `cron`):

```bash
# Backup dentro del contenedor y copia al host
docker compose exec db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C \
  -Q "BACKUP DATABASE [GymDrinks] TO DISK = N'/var/opt/mssql/backup/gymdrinks.bak' WITH INIT, COMPRESSION"
docker compose cp db:/var/opt/mssql/backup/gymdrinks.bak ./backups/gymdrinks-$(date +%F).bak
```

> En `Express`, SQL Server admite bases de hasta 10 GB, muy por encima de lo que genera un gimnasio. SQL Server en contenedor no se ejecuta en procesadores ARM.

---

## Reglas de negocio

- **Costo promedio ponderado:** cada compra recalcula el costo del producto: `(stock × costo actual + unidades compradas × costo de compra) ÷ stock resultante`. Anular una compra revierte ese efecto cuando es posible.
- **Precios congelados:** cada línea de venta guarda el nombre, el precio y el costo del momento. Editar un producto no altera ventas pasadas ni sus ganancias.
- **Ventas inmutables:** no se editan ni se borran. *Anular* devuelve el stock y queda auditado; *corregir* es anular + registrar una venta nueva enlazada a la original.
- **Anulaciones:** el administrador puede anular cualquier venta; el cajero solo las suyas durante `SALES_CASHIER_VOID_WINDOW_MINUTES` minutos. Siempre con motivo.
- **Stock nunca negativo:** no se puede vender, ajustar ni anular una compra si el stock no alcanza. Dos ventas simultáneas del mismo producto se resuelven con concurrencia optimista y reintento automático.
- **Alertas:** un producto activo con `stock ≤ stock mínimo` abre una alerta (visible en la campana del administrador); se cierra sola al reponer.
- **Ganancia bruta** = ingresos − costo de lo vendido. **Ganancia neta** = bruta − costo de mermas − costo de ajustes negativos. Las ventas anuladas no cuentan.
- **Rotación de inventario** = costo de lo vendido ÷ inventario promedio a costo, con el stock inicial y final reconstruidos desde el historial de movimientos. **Días de inventario** = días del periodo ÷ rotación.
- **Zona horaria:** las fechas se guardan en UTC; «hoy», los filtros y la agrupación de reportes usan la zona horaria del negocio.
- **Número de venta:** `V-000123` corresponde al identificador de la venta (la caché de IDENTITY está desactivada para evitar saltos tras reinicios).
- **Ticket:** documento **no fiscal** de 80 mm, apto para impresora térmica o descarga en PDF.

---

## Seguridad

- **Contraseñas:** hash con BCrypt (factor 12). Política mínima de 8 caracteres con letras y números. Contraseña temporal obligatoria de cambiar en usuarios nuevos o restablecidos.
- **Sesiones:**
  - JWT de 15 minutos más refresh token rotativo, guardado solo como hash SHA-256 en la base.
  - Si se reutiliza un refresh token ya rotado, se revocan todas las sesiones del usuario.
  - Cookies `httpOnly`, `Secure` y `SameSite=Strict`.
- **Bloqueo de cuenta:** tras 5 intentos fallidos durante 15 minutos. El tiempo de respuesta es constante aunque el usuario no exista.
- **Autorización:** política por defecto «autenticado» en todos los endpoints, con políticas por rol. El frontend oculta lo que un rol no puede usar, pero la API siempre valida.
- **Validación:** en el frontend (Zod) y siempre en la API (FluentValidation más invariantes del dominio y restricciones de la base).
- **Inyección SQL:** todo el acceso a datos es mediante EF Core con consultas parametrizadas; no hay SQL concatenado.
- **Rate limiting:**
  - Global: 600 solicitudes por minuto por usuario o IP.
  - Login: 10 por minuto por IP.
  - Renovación de sesión: 60 por minuto.
  - Acciones sensibles (anulaciones, ajustes, restablecer contraseñas): 30 por minuto.
- **CORS y cabeceras:**
  - Frontend y API se sirven desde el mismo dominio, así que CORS queda cerrado por defecto (orígenes explícitos solo en desarrollo).
  - Caddy añade `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy` y `Permissions-Policy`.
- **Red:** solo Caddy expone puertos; SQL Server, API y frontend viven en la red interna de Docker.
- **Auditoría:** las acciones sensibles se registran en la misma transacción que el cambio.

---

## Arquitectura y estructura

```
Navegador ──HTTPS──> Caddy ──/api/*──> API .NET 10 ──EF Core──> SQL Server 2022
                         └──/*──────> Astro SSR (islas React) ──(renovación de sesión)──> API
```

```
.
├── backend/
│   ├── GymDrinks.slnx · Directory.Build.props · Directory.Packages.props · global.json · Dockerfile
│   ├── src/
│   │   ├── GymDrinks.Domain/          # Entidades y reglas: Catalog, Inventory, Sales, Purchasing, Identity, Auditing, Settings
│   │   ├── GymDrinks.Application/     # Casos de uso por módulo, contratos, validadores, reportes (cálculos puros)
│   │   ├── GymDrinks.Infrastructure/  # EF Core (configuraciones, migraciones, seed), JWT, BCrypt, PDF (QuestPDF), Excel (ClosedXML)
│   │   └── GymDrinks.Api/             # Controladores, autenticación, errores, rate limiting, OpenAPI
│   └── tests/
│       ├── GymDrinks.Domain.Tests/
│       └── GymDrinks.Application.Tests/
├── frontend/
│   ├── astro.config.mjs · Dockerfile
│   └── src/
│       ├── middleware.ts              # Sesión y acceso por rol en cada página
│       ├── layouts/                   # AppLayout (menú por rol), AuthLayout
│       ├── pages/                     # login, pos, ventas, stock, admin/* (dashboard, productos, inventario, catálogos, compras, proveedores, reportes, usuarios, auditoría, configuración)
│       ├── components/                # Islas React: pos, sales, inventory, purchasing, reports, admin, ui
│       └── lib/                       # Cliente API tipado (generado desde OpenAPI), esquemas Zod, formatos, sesión
├── deploy/Caddyfile
├── docker-compose.yml
└── .env.example
```

**Decisiones clave:**

- **Capas en el backend:** el dominio no depende de nada y aplicación depende solo del dominio (y de EF Core para consultas). Infraestructura implementa persistencia, seguridad y documentos, y la API solo traduce HTTP.
- **Sin MediatR ni AutoMapper:** servicios de aplicación explícitos y mapeo manual; menos indirección para un sistema de este tamaño.
- **Stock desnormalizado:** `CurrentStock` vive en el producto para leerlo rápido, y el historial de movimientos es la fuente de verdad (guarda stock antes y después de cada cambio).
- **Reportes en memoria:** cargan filas del periodo y agregan con calculadores puros. Así la agrupación por día local es exacta y la lógica queda cubierta por tests.
- **Astro SSR con middleware:** evita parpadeos de pantallas sin permiso y renueva la sesión en la navegación. Los datos se cargan desde islas React contra la API.

---

## Solución de problemas

| Síntoma | Causa probable y solución |
|---|---|
| `migrator` falla con «Configura 'Seed:AdminPassword'…» | Falta `ADMIN_PASSWORD` en `.env` (o no cumple la política) en el primer arranque. |
| El contenedor `db` se reinicia | Contraseña `MSSQL_SA_PASSWORD` débil, poca RAM (< 2 GB) o CPU ARM. Revisa `docker compose logs db`. |
| Tras iniciar sesión vuelve al login | Accedes por IP o nombre de red sin HTTPS: los navegadores descartan cookies `Secure`. Usa `localhost`, HTTPS, o `COOKIE_SECURE=false` solo para pruebas. |
| `401` desde Swagger | Pulsa **Authorize** con el `accessToken` del login (expira en 15 minutos). |
| Fechas u «hoy» desfasados | Revisa la zona horaria en *Configuración* (p. ej. `America/Bogota`). |
| La API no arranca: «Jwt:SigningKey debe tener al menos 32 caracteres» | Define `JWT_SIGNING_KEY` con una clave larga. |

---

## Licencia

[MIT](LICENSE) © 2025 Miguel Ángel Cáceres Ríos.
