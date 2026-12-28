# Nepenthes

[![CI](https://github.com/miguelacaceresrios/Nepenthes/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelacaceresrios/Nepenthes/actions/workflows/ci.yml)

Punto de venta e inventario para la barra de bebidas de un gimnasio: ventas en recepción, stock, proveedores, compras, ganancias y reportes.

> El nombre viene de *Nepenthes*, la planta jarra: su cuerpo es un recipiente lleno de líquido.

**Stack:** .NET 10 + EF Core 10 + SQL Server 2022 · Astro 7 (SSR) + React 19 + Tailwind 4 · Docker Compose + Caddy (HTTPS automático).

![Punto de venta](docs/venta.webp)

## Qué hace

- **Punto de venta:** cuadrícula táctil, lector de código de barras, efectivo/transferencia/tarjeta, ticket PDF de 80 mm, atajos de teclado.
- **Ventas:** historial, reimpresión, anulación con motivo (devuelve stock) y corrección.
- **Turnos de caja:** apertura con base, entradas y salidas de efectivo, conteo a ciegas y cierre con la diferencia.
- **Inventario:** productos, catálogos, ajustes y mermas, alertas de stock mínimo.
- **Compras y proveedores:** las compras suman stock y recalculan el costo promedio.
- **Reportes:** dashboard, ventas, más vendidos, ganancia bruta/neta, rotación; exporta a Excel y PDF.
- **Usuarios y auditoría:** roles Administrador y Cajero, bloqueo por intentos fallidos, registro de acciones sensibles.

![Movimientos de inventario](docs/inventario.webp)

![Reportes](docs/reportes.webp)

## Inicio rápido (Docker)

```bash
cp .env.example .env     # define MSSQL_SA_PASSWORD, JWT_SIGNING_KEY (openssl rand -base64 48) y ADMIN_PASSWORD
docker compose up -d --build
```

Abre http://localhost:8080 (Swagger en `/api/docs`) y entra con `admin` y tu `ADMIN_PASSWORD`. Todas las variables están explicadas en [`.env.example`](.env.example).

Requiere CPU x86_64 y al menos 2 GB de RAM libres (SQL Server en Linux).

## Desarrollo local

```bash
# SQL Server
docker run -d --name nepenthes-sql -p 1433:1433 -e ACCEPT_EULA=Y -e MSSQL_PID=Express \
  -e "MSSQL_SA_PASSWORD=Nepenthes_Dev_2026" mcr.microsoft.com/mssql/server:2022-latest

# API → http://localhost:5080 (migra y crea datos de prueba)
cd backend && dotnet run --project src/Nepenthes.Api

# Frontend → http://localhost:4321
cd frontend && npm install && npm run dev
```

Usuarios de desarrollo: `admin` / `Admin12345` y `cajero` / `Cajero12345`.

## Pruebas

```bash
cd backend && dotnet test --solution Nepenthes.slnx   # reglas de negocio y casos de uso

# De extremo a extremo, con el sistema ya levantado en Docker y la base recién creada
cd e2e && npm ci && npx playwright install chromium && npm test
```

En cada push, el CI levanta el sistema completo (Caddy, web, API y SQL Server) y comprueba en un navegador que:

- un cajero vende con el lector, recibe el cambio correcto, obtiene el ticket en PDF y anula la venta, y el stock vuelve;
- si la red se corta justo al cobrar, volver a cobrar devuelve la misma venta, y ocho envíos simultáneos del mismo cobro crean una sola;
- un cajero abre su turno, vende, saca dinero y cierra: el sistema detecta que faltan 1.000 pesos;
- si se cierra la caja mientras entran ventas, cada una queda dentro de la cuenta o se rechaza, nunca en el aire;
- un cajero no entra a la administración ni a la API de usuarios;
- doce ventas simultáneas del mismo producto venden todo lo que hay y ni una unidad más.

La de las doce ventas existe porque falló: el reintento por concurrencia se rendía al tercer choque y perdía ventas con stock disponible. Las pruebas con SQLite no podían verlo, porque `rowversion` solo existe en SQL Server.

## Producción

En `.env` pon `SITE_ADDRESS=tu-dominio.com`, `HTTP_PORT=80`, `HTTPS_PORT=443`, `SEED_DEMO_ACTIVITY=false` y claves fuertes; luego `docker compose up -d --build`. Para actualizar: `git pull && docker compose up -d --build`.

> **Si venías de GymDrinks:** la base por defecto ahora es `Nepenthes` y el proyecto de Compose cambió de nombre, así que se crea un volumen nuevo y vacío. Para conservar tus datos, pon `DB_NAME=GymDrinks` en `.env` y levanta con `docker compose -p gymdrinks up -d --build`. Los usuarios deben volver a iniciar sesión una vez.

## Seguridad

- Dependencias auditadas por NuGet en cada build: una vulnerabilidad conocida rompe la compilación. Las transitivas vulnerables se fijan en [`backend/Directory.Packages.props`](backend/Directory.Packages.props).
- Cada PR pasa por [apus-guard](.github/workflows/apus-guard.yml), que busca secretos escritos en el código.

## Reglas de negocio clave

- Costo promedio ponderado en cada compra.
- Cada cobro lleva un identificador con índice único: repetirlo nunca crea otra venta ni vuelve a descontar stock.
- Las ventas no se editan: se anulan (con motivo y auditoría) o se corrigen con una venta nueva.
- El cajero solo anula sus ventas durante 30 minutos; el administrador, cualquiera.
- Para vender hay que tener un turno abierto. El cajero cuenta el dinero sin ver cuánto debería haber; la diferencia aparece al cerrar.
- El stock nunca queda negativo, aunque varias cajas vendan lo mismo a la vez.
- Ganancia neta = ingresos − costo vendido − mermas − ajustes negativos.
- Fechas en UTC; los reportes usan la zona horaria del negocio (por defecto `America/Bogota`, moneda COP).

## Estructura

```
backend/   Domain · Application · Infrastructure · Api · tests
frontend/  Astro SSR con islas React
deploy/    Caddyfile
e2e/       Playwright contra el sistema completo
.github/   CI (pruebas y apus-guard)
```

## Licencia

[MIT](LICENSE) © 2025 Miguel Ángel Cáceres Ríos.
