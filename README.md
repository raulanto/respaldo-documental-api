# Api Respaldo Documental

API REST para la gestión documental interna: publicación de blogs y documentos
oficiales (circulares, manuales, procedimientos y políticas) con control de versiones,
validación por grupos revisores, audiencias por área y cargo, y administración de
usuarios, roles y permisos.

- Guía de endpoints: [API_ENDPOINTS.md](./API_ENDPOINTS.md)
- Guía para agentes y desarrolladores (arquitectura, convenciones, apartados): [AGENTS.md](./AGENTS.md)

## Tecnologías

| Área | Tecnología |
|---|---|
| Runtime | .NET 10 / ASP.NET Core (controladores) |
| Base de datos | PostgreSQL (puerto TCP 5432) |
| Acceso a datos | EF Core 10 para todos los módulos |
| Seguridad | JWT Bearer, refresh tokens rotativos, BCrypt, rate limiting |
| Validación | FluentValidation y DataAnnotations |
| Contenido | Markdig (Markdown) + HtmlSanitizer |
| Logs y auditoría | Serilog (consola y `logs/`), auditoría persistida con EF Core |
| Documentación | Swagger / OpenAPI (solo en Development) |

## Estructura

```
Controllers/      Endpoints HTTP
Application/      DTOs, requests, interfaces de servicio y validadores
Domain/           Entidades y constantes de dominio
Core/             Autenticación y auditoría
Infrastructure/   EF Core, servicios de blogs y administración, JWT
Common/           ApiResponse, excepciones HTTP, middleware de errores
Database/         Scripts SQL de esquema, migraciones manuales y seeds
```

El detalle de cada carpeta está en [AGENTS.md](./AGENTS.md#4-apartados-en-detalle).

## Puesta en marcha

### Requisitos

- .NET SDK 10
- PostgreSQL accesible con los esquemas `autentificacion` y `documentos`
- Docker Engine con Docker Compose (opcional, para iniciar PostgreSQL localmente)

### Configuración

Las cadenas de conexión se configuran en `appsettings.json` y
`appsettings.Development.json`; sobrescribe `ConnectionStrings__DefaultConnection` en el
entorno de despliegue para establecer la instancia, la base de datos y las credenciales.
Se recomienda definirla como variable de entorno para no guardar contraseñas en el
repositorio. Lo mismo aplica a `JwtSettings__SecretKey`.

| Clave | Descripción |
|---|---|
| `ConnectionStrings:DefaultConnection` | Cadena Npgsql (`Host`, `Port`, `Database`, `Username`, `Password`) |
| `JwtSettings:SecretKey`, `Issuer`, `Audience`, `ExpirationMinutes` | Configuración del JWT |
| `JwtSettings:RefreshTokenExpirationDays` | Vigencia del refresh token (por defecto 7 días) |
| `FileStorage:RutaBase` | Carpeta de archivos, publicada bajo `/uploads` |
| `FileStorage:BlogMediaPath` | Opcional; por defecto `RutaBase\blog-media` |

La tabla de auditoría debe existir como `autentificacion."AuditoriaRegistros"`.

### Base de datos

La API usa EF Core con el proveedor Npgsql. **No crea ni actualiza el esquema**: en una
base PostgreSQL nueva ejecuta, en orden, los scripts de
[`Database/PostgreSQL/`](./Database/PostgreSQL/):

1. `001_autentificacion.sql`
2. `002_documentos.sql`
3. `003_modulos.sql`

Los scripts también se aplican automáticamente al inicializar el volumen PostgreSQL vacío
del Compose local. Son bootstrap para una base nueva, no migran datos desde SQL Server y
`IF NOT EXISTS` no agrega columnas a una base PostgreSQL existente. Los scripts SQL Server
originales permanecen en `Database/`; no los ejecutes contra PostgreSQL.

#### PostgreSQL local con Docker

Si no existe `.env`, cópialo desde `.env.example`; si ya existe, conserva el archivo y
actualiza sus variables `POSTGRES_*`. Usa una contraseña segura y arranca la base:

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
docker compose up -d postgres
docker compose logs -f postgres
```

Los scripts se ejecutan solo cuando se crea por primera vez el volumen `postgres_data`.
Reiniciar el contenedor conserva los datos; no uses `docker compose down -v` salvo que
quieras borrar la base local.

Para conectar la API, establece `ConnectionStrings__DefaultConnection` con el mismo usuario,
base y contraseña configurados en `.env`. Por ejemplo:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=ApiRespaldoDocumental;Username=apirespaldo;Password=REEMPLAZAR"
dotnet run --launch-profile http
```

En despliegues configura `ConnectionStrings__DefaultConnection` y `JwtSettings__SecretKey`
mediante variables de entorno o un gestor de secretos; no uses las claves de ejemplo.

### Ejecutar

```powershell
dotnet restore
dotnet run --launch-profile http     # http://localhost:5227
```

- Swagger: `http://localhost:5227/swagger` (entorno Development).
- Salud del servicio: `GET /health`.
- Peticiones de ejemplo: [ApiRespaldoDocumental.http](./ApiRespaldoDocumental.http).

### Publicar

```powershell
dotnet publish .\ApiRespaldoDocumental.csproj --configuration Release --output .\publish
```

## Módulos

### Autenticación — `/api/auth`

Login por nombre de usuario o correo, registro, renovación de sesión con rotación de
refresh token, cierre de sesión, perfil (roles, permisos, área y cargo) y cambio de
contraseña. Los usuarios registrados no tienen roles hasta que un administrador se los
asigna.

### Administración — `/api/areas`, `/api/usuarios`, `/api/roles`, `/api/permisos`

Las áreas y cargos se administran como catálogos jerárquicos; el cargo de un usuario
debe pertenecer al área seleccionada. Los permisos se asignan a roles; no existen
permisos directos por usuario. Las bajas son desactivaciones.

### Blogs y documentos — `/api/blogs`

La categoría se elige al crear el contenido. Sus valores son `BLOG`, `CIRCULARES`,
`MANUALES`, `PROCEDIMIENTOS`, `POLITICAS`, `CODIGOS`, `REGLAMENTOS`, `LINEAMIENTOS`, `GUIAS`, `PLANES` y `PROGRAMAS`.

- **Versiones y validación:** cada versión de un documento requiere apartados afectados
  y un grupo revisor; sus usuarios validan individualmente. Se publica solo después de la
  validación unánime. Mientras se revisa una versión nueva, la versión publicada anterior
  permanece visible.
- **Audiencias:** circulares, manuales, procedimientos y políticas pueden dirigirse a
  varias áreas y/o cargos; basta que el usuario coincida con cualquiera de los destinos.
  Si no se especifica destino, los manuales, procedimientos, códigos, reglamentos, lineamientos, guías, planes y programas quedan disponibles para
  todos los usuarios activos autenticados una vez publicados y validados; las circulares
  y políticas conservan las reglas de visibilidad existentes.
- **Visibilidad y compartición:** `PRIVADO`, `INVITADOS` o `PUBLICO`; enlaces compartidos
  con expiración, máximo de usos y código opcional; invitaciones por usuario o correo.
- **Medios:** imágenes (`png`, `jpg`, `webp`, `gif`, `svg`, hasta 10 MB) y vídeo (`mp4`,
  `webm`, hasta 200 MB), validados por extensión, MIME y firma. Se guardan en
  `FileStorage:RutaBase\blog-media` (o `FileStorage:BlogMediaPath`) y se publican bajo
  `/uploads/blog-media/`.
- Los documentos visibles para el usuario autenticado se consultan en
  `GET /api/blogs/disponibles`; las versiones pendientes de validar, en
  `GET /api/blogs/pendientes-validacion/versiones`.

Los grupos se administran mediante `/api/documentos/grupos-revision`; el historial, las
rutas de revisión y sus ejemplos están en [API_ENDPOINTS.md](./API_ENDPOINTS.md).

Todos los endpoints de gestión requieren JWT y el permiso correspondiente. Las lecturas
compartidas son anónimas y tienen un límite de 20 solicitudes por IP cada minuto. Un
servicio en segundo plano expira invitaciones vencidas y limpia medios huérfanos cada
hora.

## Pendientes conocidos

- `IEmailSender` está conectado a un stub; debe reemplazarse por el proveedor de correo
  del entorno para enviar invitaciones.
- Mover la cadena de conexión y la clave JWT fuera de los `appsettings*.json` versionados.
- Ver la lista completa en [AGENTS.md](./AGENTS.md#9-problemas-conocidos--deuda-técnica).
