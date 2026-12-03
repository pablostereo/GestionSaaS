# GestionSaaS – Stock, Ventas y Compras

Sistema ERP SaaS **multi-tenant** para gestión comercial (inventario transaccional, compras, ventas, egresos operativos y análisis de rentabilidad con trazabilidad de costos históricos). Desarrollado con **C# / .NET 8**, **Entity Framework Core**, **JWT**, **SQLite / SQL Server** y **React + TypeScript**.

<img width="1334" height="929" alt="fcb6f1bb-eb32-4167-995e-c02819eaf9d5" src="https://github.com/user-attachments/assets/6c69adc7-3e6f-431b-af43-37df4c809ed5" />

| Proyecto        | Qué contiene                                                                 |
|-----------------|------------------------------------------------------------------------------|
| `GestionSaaS.Entidades` | Entidades, enums, constantes globales (`Comun/Constantes.cs`), `AppDbContext`, migraciones y datos demo (`Datos/`) |
| `GestionSaaS.Negocio`   | Servicios con la lógica (`Servicios/`), DTOs (`Dtos/`) y excepciones de negocio |
| `GestionSaaS.Api`       | Controllers REST. Solo llama a Negocio. Identifica al cliente mediante token JWT |
| `GestionSaaS.View`      | React + Vite, interfaz web para operar y probar el sistema                   |

Dependencias: `GestionSaaS.Api → GestionSaaS.Negocio → GestionSaaS.Entidades`. La vista solo habla con la Api por HTTP.

## Cómo levantarlo

```bash
# 1) Api  (http://localhost:5024/swagger)
cd GestionSaaS.Api
dotnet run --launch-profile http

# 2) Vista (http://localhost:5173)
cd GestionSaaS.View
npm install      # solo la primera vez
npm run dev
```

En Visual Studio: elegir el perfil de inicio **Api + View** (combo junto al botón ▶) y F5 levanta las dos.
`GestionSaaS.View.esproj` es el proyecto de JavaScript que hace aparecer la vista en la solución.

## Base de datos

Se elige en `GestionSaaS.Api/appsettings.json` → `"BaseDatos": { "Proveedor": ... }`:

| Proveedor   | Dónde quedan los datos                                        |
|-------------|---------------------------------------------------------------|
| `Sqlite`    | **(por defecto)** archivo `GestionSaaS.Api/Datos/gestionsaas.db`. Se mantiene entre ejecuciones. |
| `Memoria`   | Solo RAM. Se borra al cerrar la Api.                          |
| `SqlServer` | Servidor real (`ConnectionStrings:SqlServer`).                |

Al arrancar con una base vacía se crean estos usuarios:

| Rol            | Email                     | Contraseña  | Qué puede hacer                              |
|----------------|---------------------------|-------------|----------------------------------------------|
| Administrador  | `admin@gestionsaas.local` | `Admin123!` | ABM de clientes (alta, edición, baja, contraseñas) |
| Cliente demo   | `demo@gestionsaas.local`  | `Demo123!`  | Productos, ventas, compras, gastos y estadísticas de su comercio |

La pantalla de login tiene botones para completar estos usuarios.

El **Comercio Demo** arranca con 30 días de historia simulada (`Datos/HistorialDemo.cs`), relativa a la fecha del día:
4 proveedores (1 inactivo), 10 productos (3 con stock bajo y 2 sin ventas en el período), 6 compras con costos en alza,
~50 ventas repartidas por día y horario (con su costo congelado de cada momento) y 12 gastos del mes actual.

Para volver a generarla: subir `DatosDemo.Version` (la Api respalda el `.db` y lo recrea al iniciar) o borrar `Datos/gestionsaas.db`.

## Circuitos del cliente

| Pantalla        | Para qué                                                   | Toca stock |
|-----------------|------------------------------------------------------------|------------|
| **Compras**     | Reposición de mercadería: proveedor + productos (cantidad y costo). Suma stock y actualiza el costo de cada producto. | Sí |
| **Gastos**      | Egresos operativos (luz, alquiler, impuestos…): descripción, monto, fecha, categoría y medio de pago. Solo registra la salida de dinero. | No |
| **Proveedores** | A quién se le compra. No se borran: se desactivan (un inactivo no aparece al cargar compras). | No |
| **Estadísticas** | Balance del período (ventas − costo de mercadería vendida − gastos; el costo es el congelado en cada venta), ventas por día de la semana y por franja horaria, top 5 rentables y vendidos, productos con stock sin ventas. `GET /api/estadisticas?desde=&hasta=&utcOffset=` (por defecto: últimos 30 días, UTC-3). | No |

Cada línea de venta guarda el **precio y el costo del producto al momento de vender** (`DetalleVenta.PrecioUnitario` / `CostoUnitario`).
Si después cambia el costo (por una compra o una edición), las ventas viejas y sus estadísticas no se alteran.

El SKU de los productos lo asigna el sistema: es correlativo por cliente (`000001`, `000002`…) y no se edita.

### Fotos de productos

- En la base solo se guarda la URL (`Productos.ImagenUrl`), nunca el archivo.
- La vista achica la foto a 500×500 px en WebP (o JPEG si el navegador no soporta WebP) antes de subirla.
- `POST /api/productos/{id}/imagen` (multipart, campo `archivo`) sube o reemplaza la foto y `DELETE /api/productos/{id}/imagen` la quita. La Api acepta JPG, PNG o WebP de hasta 2 MB y reconoce el formato por el contenido, no por el nombre.
- Al reemplazar o quitar la foto, o al eliminar el producto, se borra el archivo anterior.
- **Almacenamiento:** se define con la interfaz `IAlmacenamientoImagenes` (Negocio). Hoy se usa `AlmacenamientoLocalImagenes` (Api), que guarda en `GestionSaaS.Api/wwwroot/uploads/productos/{guid}.ext` y la Api lo publica en `/uploads/...`. Para producción (Cloudflare R2, S3) se escribe otra implementación y se cambia una línea en `Program.cs`.
Dos clientes distintos pueden tener el mismo número, pero dentro de un cliente nunca se repite.

## Seguridad

- Login en `POST /api/auth/login` → devuelve un token JWT (8 horas).
- Todos los endpoints piden token. En Swagger: hacer login, copiar el `token` y pegarlo en **Authorize**.
- El cliente sale del token: un usuario nunca puede ver datos de otro cliente.
- Las contraseñas se guardan con hash (PBKDF2), nunca en texto plano.
- La clave de firma del token está en `appsettings.Development.json` (solo para desarrollo local).

- **Empezar de cero:** cerrar la Api y borrar la carpeta `GestionSaaS.Api/Datos`.
- **Ver el contenido:** abrir el `.db` con *DB Browser for SQLite* (gratis) o la extensión *SQLite Viewer* de VS Code.
- **Si se cambian las entidades:** con SQLite las tablas se crean desde el modelo (sin migraciones).
  La Api lo detecta al arrancar, mueve el `.db` viejo a `Datos/respaldo/` y crea uno nuevo.

## Pasar a SQL Server

1. Poner `"Proveedor": "SqlServer"` y completar `ConnectionStrings:SqlServer`.
2. Al arrancar, la Api aplica las migraciones sola. También se puede correr a mano:

```bash
cd GestionSaaS.Entidades
dotnet ef database update
```

## Nueva migración (después de cambiar entidades)

```bash
cd GestionSaaS.Entidades
dotnet ef migrations add NombreDelCambio -o Datos/Migraciones
```
