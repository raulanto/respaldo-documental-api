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

- Docker Engine con Docker Compose para levantar API y PostgreSQL juntos.
- .NET SDK 10 y PostgreSQL accesible si se ejecuta la API directamente desde el host.

### Configuración

La configuración puede venir de archivos `appsettings*.json` o variables de entorno.
Compose pasa la conexión a PostgreSQL y los ajustes JWT a la API desde las variables de
`.env.example`; el `.dockerignore` evita incluir archivos `appsettings*.json` en la imagen.
En despliegues, usa variables de entorno o un gestor de secretos, no guardes credenciales
en el repositorio.

| Clave | Descripción |
|---|---|
| `ConnectionStrings:DefaultConnection` | Cadena Npgsql (`Host`, `Port`, `Database`, `Username`, `Password`) |
| `JwtSettings:SecretKey`, `Issuer`, `Audience`, `ExpirationMinutes`, `RefreshTokenExpirationDays` | Configuración y vigencia del JWT |
| `Cors:OrigenesPermitidos` | Orígenes del frontend permitidos además de `EmailSettings:UrlFrontend`, separados por comas (`CORS_ALLOWED_ORIGINS` en Docker) |
| `FileStorage:RutaBase` | Carpeta de archivos, publicada bajo `/uploads` |
| `FileStorage:BlogMediaPath` | Opcional; por defecto `RutaBase\blog-media` |
| `EmailSettings:*` | SMTP opcional; en Docker se configura con las variables `SMTP_*` y `EMAIL_*` de `.env` |

La tabla de auditoría debe existir como `autentificacion."AuditoriaRegistros"`.

### Base de datos

La API usa EF Core con el proveedor Npgsql. **No crea ni actualiza el esquema**: en una
base PostgreSQL nueva ejecuta, en orden, los scripts de
[`Database/PostgreSQL/`](./Database/PostgreSQL/):

1. `001_autentificacion.sql`
2. `002_documentos.sql`
3. `003_modulos.sql`
4. `004_admin_seed.sql`

Los scripts también se aplican automáticamente al inicializar el volumen PostgreSQL vacío
del Compose local. Son bootstrap para una base nueva, no migran datos desde SQL Server y
`IF NOT EXISTS` no agrega columnas a una base PostgreSQL existente. Los scripts SQL Server
originales permanecen en `Database/`; no los ejecutes contra PostgreSQL.

`004_admin_seed.sql` contiene al inicio el nombre, correo y contraseña del usuario inicial.
Edita esos tres valores directamente en el SQL antes del primer arranque; el script rechaza
la contraseña de ejemplo. Crea el rol `ADMIN`, guarda la contraseña con BCrypt y concede al
rol todos los permisos presentes en `autentificacion."Permisos"`. Si el nombre de usuario
configurado ya existe, conserva su contraseña y le asigna el rol.

#### API y PostgreSQL con Docker Compose

`Dockerfile` construye la imagen multi-stage `respaldo-documental-api:local`. Compose
construye esa imagen y levanta la API junto con PostgreSQL. Copia el archivo de ejemplo
si no existe `.env`; si ya existe, agrega las variables nuevas del ejemplo. Cambia
`POSTGRES_PASSWORD` y `JWT_SECRET` por valores propios y arranca los servicios:

Usa una contraseña larga y alfanumérica para `POSTGRES_PASSWORD` (Compose la inserta en la
cadena Npgsql de la API); `JWT_SECRET` debe tener al menos 32 caracteres.

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
docker compose up --build -d
docker compose logs -f api postgres
```

La API queda en `http://localhost:5227` (o el `API_PORT` configurado) y su salud se
consulta en `/health`; Swagger está habilitado cuando `ASPNETCORE_ENVIRONMENT=Development`.
La API se conecta a PostgreSQL por el nombre interno `postgres`. Los scripts de
`Database/PostgreSQL/` se ejecutan solo cuando se crea por primera vez `postgres_data`.
Los volúmenes `postgres_data`, `api_uploads` y `api_logs` conservan datos, archivos y logs
al recrear contenedores. No uses `docker compose down -v` salvo que quieras borrarlos.

Para iniciar únicamente la base de datos:

```powershell
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
docker compose up -d postgres
docker compose ps postgres
docker compose logs -f postgres
```

Este comando no construye ni inicia la API. PostgreSQL queda publicado en el puerto
`POSTGRES_PORT` (5432 por defecto), con la base y el usuario indicados por `POSTGRES_DB`
y `POSTGRES_USER`. La verificación `docker compose ps postgres` debe mostrar estado
`healthy`. Para detener solo la base, usa `docker compose stop postgres`; el volumen
`postgres_data` conserva los datos.

Aunque solo se inicie PostgreSQL, Compose valida las variables de todos los servicios:
mantén `JWT_SECRET` definido en `.env` (usa un valor local, no de producción). El usuario
administrador se configura editando `004_admin_seed.sql`, no mediante variables de entorno.
Los scripts de esquema se ejecutan únicamente al crear por primera vez el volumen vacío;
no uses `docker compose down -v` salvo que quieras borrar la base y sus datos.
Si el volumen ya estaba inicializado antes de agregar el seed de admin, actualiza el
contenedor y ejecútalo una vez contra esa base:

```powershell
docker compose up -d postgres
docker compose exec -T postgres sh -c 'psql --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" --set ON_ERROR_STOP=1 --file /docker-entrypoint-initdb.d/004_admin_seed.sql'
```

Las variables disponibles están documentadas en `.env.example`. SMTP es opcional; para
habilitarlo establece `EMAIL_ENABLED=true` y configura `SMTP_*`. En despliegues, reemplaza
los valores locales de ejemplo y protege `.env` como un archivo de secretos.

#### Ejecutar la API desde el host

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=ApiRespaldoDocumental;Username=apirespaldo;Password=CAMBIAR"
$env:JwtSettings__SecretKey = "CAMBIAR_POR_UN_SECRETO_DE_AL_MENOS_32_CARACTERES"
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
