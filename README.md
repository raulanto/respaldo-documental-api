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
| Base de datos | SQL Server (puerto TCP 1433) |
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
- SQL Server accesible con los esquemas `autentificacion` y `documentos`
- Docker Engine con Docker Compose (opcional, para iniciar SQL Server localmente)

### Configuración

Las cadenas de conexión se configuran en `appsettings.json` y
`appsettings.Development.json`; sobrescribe `ConnectionStrings__DefaultConnection` en el
entorno de despliegue para establecer la instancia, la base de datos y las credenciales.
Se recomienda definirla como variable de entorno para no guardar contraseñas en el
repositorio. Lo mismo aplica a `JwtSettings__SecretKey`.

| Clave | Descripción |
|---|---|
| `ConnectionStrings:DefaultConnection` | Conexión a SQL Server |
| `JwtSettings:SecretKey`, `Issuer`, `Audience`, `ExpirationMinutes` | Configuración del JWT |
| `JwtSettings:RefreshTokenExpirationDays` | Vigencia del refresh token (por defecto 7 días) |
| `FileStorage:RutaBase` | Carpeta de archivos, publicada bajo `/uploads` |
| `FileStorage:BlogMediaPath` | Opcional; por defecto `RutaBase\blog-media` |

La tabla de auditoría debe existir en el esquema `autentificacion` y llamarse
`auditoriaregistros`.

### Base de datos

La API **no ejecuta migraciones ni modifica el esquema**: EF Core solo mapea tablas
existentes. Ejecuta los scripts de `Database/` en este orden:

> **PostgreSQL:** [`Database/PostgreSQL/`](./Database/PostgreSQL/) contiene scripts de
> bootstrap para crear el esquema completo en una base nueva. Ejecuta `001_autentificacion.sql`,
> `002_documentos.sql` y `003_modulos.sql`, en ese orden. No migran datos desde SQL Server ni
> actualizan una base PostgreSQL existente: `IF NOT EXISTS` no agrega columnas faltantes.
> La API todavía no puede conectarse a PostgreSQL; el proveedor y varios mapeos de EF Core
> siguen dependiendo de SQL Server. No apuntes la API a esta base hasta completar y validar
> el cambio de proveedor.

1. `autentificacion.sql` — usuarios, roles, permisos, refresh tokens y auditoría.
2. `documentos.sql` — `Blogs`, `Etiquetas`, `BlogEtiquetas`, `BlogMedia`,
   `BlogEnlaces`, `BlogInvitaciones` y `BlogAccesosLog`.
3. `documentos_categories_approval.sql` — categorías y registro de validaciones
   (`BlogAprobaciones`).
4. `organization_catalogs.sql` — crea áreas/cargos, migra las asignaciones de texto
   existentes y agrega sus relaciones por ID.
5. `documents_multiple_audiences.sql` — crea las relaciones de varios destinos y migra
   el destino único existente.
6. `blogs_permissions_seed.sql` — agrega los permisos al catálogo
   `autentificacion.Permisos` (idempotente).
7. `document_versions_approval_groups.sql` — grupos revisores y control de versiones.
8. `document_categories_codigos_reglamentos_lineamientos.sql` — categorías `CODIGOS`,
   `REGLAMENTOS` y `LINEAMIENTOS` con sus permisos (idempotente).
9. `document_categories_guias_planes_programas.sql` — categorías `GUIAS`, `PLANES` y
   `PROGRAMAS` con sus permisos (idempotente).

Después asigna los permisos a los roles apropiados mediante las tablas de
roles/permisos o los endpoints `/api/roles/{id}/permisos/{permisoId}`. En particular:
`documentos.aprobar`, `areas.editar`, `usuarios.editar`, `roles.editar`,
`usuarios.roles.editar` y, para los administradores, `documentos.grupos.editar`.

Para crear la base y aplicar todos los scripts de una vez en una instalación nueva,
ejecuta desde la raíz del repositorio:

```bash
sqlcmd -S localhost,1433 -U sa -C -i crear_esquema_documentos.sql
```

El script usa SQLCMD, crea `ApiRespaldoDocumental` si no existe y se detiene si ya
encuentra tablas en esa base para evitar duplicar o alterar datos existentes. Si falla
durante la ejecución, revisa el error y el estado de la base antes de volver a intentarlo.

#### SQL Server local con Docker

El `Dockerfile` usa la imagen oficial de SQL Server 2022 Developer. Copia `.env.example`
a `.env`, define una contraseña segura para `MSSQL_SA_PASSWORD` y, si lo deseas, cambia
`MSSQL_DATABASE` o `MSSQL_PORT`. `.env` está excluido de Git.

```bash
if [ ! -f .env ]; then cp .env.example .env; fi
# Edita .env y reemplaza la contraseña de ejemplo.
docker compose up --build -d
docker compose logs -f sqlserver
```

En el primer arranque se crea la base indicada y se aplican los siete scripts en el orden
anterior. Los datos se conservan en el volumen `sqlserver_data`; reiniciar el contenedor
no vuelve a ejecutar los scripts. Los archivos `appsettings*.json` contienen valores
locales de ejemplo; reemplaza sus marcadores mediante variables de entorno. Para iniciar
la API desde Bash usando el `.env` local:

```bash
set -a
. ./.env
set +a
export ConnectionStrings__DefaultConnection="Server=localhost,1433;Database=${MSSQL_DATABASE};User Id=sa;Password=${MSSQL_SA_PASSWORD};Encrypt=True;TrustServerCertificate=True"
dotnet run --launch-profile http
```

En despliegues, configura también `ConnectionStrings__DefaultConnection` y
`JwtSettings__SecretKey` con valores seguros; no uses las claves de ejemplo.
No elimines el volumen para reiniciar el servicio: borrarlo elimina permanentemente los
datos de esta base.

> **Actualización de una instalación existente:** haz el cambio en una ventana de
> mantenimiento con la versión anterior detenida. Se conservan las columnas anteriores y
> la nueva API mantiene el destino único con el primer elemento para facilitar rollback.
> La versión anterior no puede representar toda una audiencia múltiple; los destinos
> completos permanecen en las nuevas tablas de relación. No ejecutes ambas versiones
> mientras haya escrituras ni elimines esas tablas al revertir.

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
