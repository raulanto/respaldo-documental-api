# AGENTS.md

Guía para agentes de código y desarrolladores que trabajen en **ApiRespaldoDocumental**.
Describe cada apartado del proyecto, sus convenciones y las reglas que hay que respetar
al modificarlo. Para instalación y despliegue, consulta el [README](./README.md); para
el contrato HTTP completo, [API_ENDPOINTS.md](./API_ENDPOINTS.md).

---

## 1. Resumen del proyecto

API REST en **ASP.NET Core (.NET 10)** sobre **PostgreSQL** para la gestión documental
interna:

- **Autenticación** con JWT + refresh tokens rotativos (BCrypt para contraseñas).
- **Administración**: áreas, cargos, usuarios, roles y permisos (RBAC; los permisos
  se asignan solo a roles).
- **Blogs y documentos**: contenido Markdown con categorías (`BLOG`, `CIRCULARES`,
  `MANUALES`, `PROCEDIMIENTOS`, `POLITICAS`, `CODIGOS`, `REGLAMENTOS`, `LINEAMIENTOS`, `GUIAS`, `PLANES`, `PROGRAMAS`), control de versiones, grupos revisores
  con validación unánime, audiencias por área/cargo, medios, enlaces compartidos e
  invitaciones.

Idioma del dominio: **español** (nombres de tablas, columnas, rutas, mensajes de error).
El código mezcla nombres en inglés (servicios, métodos) con entidades en español; respeta
el estilo del archivo que edites.

---

## 2. Comandos

```powershell
dotnet restore
dotnet build                 # compila; si la API está en ejecución, la copia del .exe falla (MSB3021): detenla antes
dotnet run --launch-profile http    # http://localhost:5227  (perfil https: https://localhost:7293)
dotnet publish .\ApiRespaldoDocumental.csproj --configuration Release --output .\publish
if (-not (Test-Path .env)) { Copy-Item .env.example .env }
docker compose up --build -d # construye la imagen de la API y levanta API + PostgreSQL
```

- Configura `.env` antes de Compose. Los scripts PostgreSQL solo inicializan un volumen
  nuevo; Compose no migra datos desde SQL Server.
- `.dockerignore` excluye `.env` y `appsettings*.json` del contexto de construcción.
- Swagger UI solo se habilita en `Development` (`/swagger`).
- Health check: `GET /health` (comprueba la conexión a la base mediante EF Core).
- **No hay proyecto de pruebas.** Verifica los cambios compilando y probando con
  [ApiRespaldoDocumental.http](./ApiRespaldoDocumental.http) o Swagger.
- **No hay migraciones EF Core.** El esquema se gestiona con los scripts de `Database/`
  (ver §6). Nunca ejecutes `dotnet ef migrations` ni `EnsureCreated`.

---

## 3. Estructura de carpetas

```
ApiRespaldoDocumental/
├── Program.cs                 Arranque mínimo: logger, host y llamada a los módulos de Extensions/
├── Extensions/               Registro de dependencias por módulo y pipeline HTTP (ver §4.1)
├── Controllers/               Endpoints HTTP (delgados; delegan en servicios)
├── Application/               Contratos: DTOs, requests, interfaces de servicio, validadores
│   ├── Blogs/                 IBlogService, IBlogAccessService, validadores FluentValidation…
│   ├── Management/            IAdministrationService, IAdministrationRepository, DTOs admin
│   └── Proyectos/             IProyectoService, DTOs y validadores de proyectos
├── Domain/                    Entidades y constantes de dominio (sin dependencias de infraestructura)
│   ├── Blogs/BlogEntities.cs  Blog, BlogVersion, grupos revisores, estados y categorías
│   ├── Entities/               Usuario, Rol, Area/Cargo, RefreshToken, AuditEntry…
│   └── Proyectos/              Proyecto, ProyectoDocumento, ProyectoEnlace
├── Core/                      Autenticación y auditoría (capa heredada, estilo clásico)
│   ├── Interfaces/            IAuthService, IUsuarioRepository, IRefreshTokenRepository, IAuditHelper
│   └── Services/              AuthService, AuditHelper
├── Infrastructure/            Implementaciones concretas
│   ├── Auth/                  JwtExtensions (configuración y emisión de tokens), IUserAvatarStorage
│   ├── Administration/        AdministrationService + AdministrationRepository (EF Core)
│   ├── Blogs/                 BlogService (EF Core), acceso, permisos, Markdown, almacenamiento, mantenimiento
│   ├── Proyectos/              ProyectoService (EF Core, mismo BlogDbContext)
│   ├── Database/              BlogDbContext (EF Core), health check
│   └── Repositories/          UsuarioRepository, RefreshTokenRepository (EF Core)
├── Common/                    ApiResponse, excepciones HTTP, middleware de errores, paginación
├── Database/                  Scripts SQL de esquema, migraciones manuales y seeds
├── Dockerfile                 Imagen multi-stage de la API; compose.yaml levanta API + PostgreSQL
├── .env.example               Variables de ejemplo para Compose; el .env local está ignorado por Git
├── Properties/launchSettings.json
├── API_ENDPOINTS.md           Guía de endpoints (rutas, permisos, cuerpos, ejemplos)
├── ApiRespaldoDocumental.http Peticiones de ejemplo para VS Code / Visual Studio
└── test-signalr.html          Cliente de prueba SignalR (ver §10, no hay hub mapeado)
```

Carpetas generadas o locales que **no se deben editar ni versionar**: `bin/`, `obj/`,
`publish/`, `logs/`, `uploads/`.

---

## 4. Apartados en detalle

### 4.1 `Program.cs` y `Extensions/` — composición de la aplicación

`Program.cs` solo crea el logger de arranque, configura librerías globales (QuestPDF, codificaciones)
y encadena un método de extensión por módulo. Cada dependencia nueva va en el archivo de su módulo,
no en `Program.cs`:

| Archivo (`Extensions/`) | Método | Registra |
|---|---|---|
| `ApiServiceCollectionExtensions` | `AddApiPresentation(config, environment)` | controladores, Swagger, SignalR, caché, compresión, FluentValidation, CORS, rate limiting, health checks |
| `PersistenceServiceCollectionExtensions` | `AddPersistence(config)` | `BlogDbContext`/`IBlogDbContext` (EF Core para todos los módulos) |
| `IdentityServiceCollectionExtensions` | `AddIdentityModule(config)` | JWT, `IAuthService`, repositorios de usuarios y refresh tokens, `IAuditHelper`, fotos de perfil |
| `AdministrationServiceCollectionExtensions` | `AddAdministrationModule()` | `IAdministrationService`, `IAdministrationRepository` |
| `DocumentsServiceCollectionExtensions` | `AddDocumentsModule(config)` | servicios de blogs/documentos, plantillas, acceso, permisos, Markdown, archivos, Data Protection, `BlogMaintenanceService` |
| `NotificationsServiceCollectionExtensions` | `AddNotificationsModule(config)` | `EmailSettings`, `IEmailSender`, `NotificationEmailBuilder`, `AccountEmailService`, `EmailOutboxWorker` |
| `WebApplicationExtensions` | `UseApiPipeline()` | el pipeline HTTP (orden abajo) |
| `LoggingExtensions` | `CreateBootstrapLogger()`, `UseApiRequestLogging()` | Serilog |
| `ApiPolicies` | constantes | nombres de las políticas de CORS (`CorsFrontend`) y rate limiting (`BlogSharedRead`, `AuthPublic`); úsalas en lugar de literales |

Orden del pipeline en `UseApiPipeline` (respétalo al añadir middleware):

1. `ErrorHandlingMiddleware` (siempre primero)
2. `UseResponseCompression` → `UseRouting`
3. `UseHttpsRedirection` → `UseCors(ApiPolicies.CorsFrontend)` → `UseRateLimiter` (después de CORS para que el navegador pueda leer el `429`)
4. `UseStaticFiles` sobre `FileStorage:RutaBase`, servido en `/uploads`
5. `UseSerilogRequestLogging` (las rutas `compartido` e `invitacion` de `/api/blogs` y `/api/proyectos`, y `/api/invitaciones`,
   se registran en `Verbose` para no exponer tokens en los logs)
6. `UseAuthentication` → `UseAuthorization` → `MapControllers` → `MapHealthChecks("/health")`

Registros relevantes:

| Servicio | Implementación | Vida |
|---|---|---|
| `BlogDbContext` / `IBlogDbContext` | EF Core con Npgsql | Scoped |
| `IBlogService`, `IBlogPermissionService`, `IBlogAccessService` | `Infrastructure/Blogs` | Scoped |
| `IAdministrationService`, `IAdministrationRepository` | `Infrastructure/Administration` | Scoped |
| `IAuthService`, `IUsuarioRepository`, `IRefreshTokenRepository`, `IAuditHelper` | `Core` / `Infrastructure/Repositories` | Scoped |
| `IMarkdownRenderer`, `IFileStorage`, `IEmailSender` | `MarkdownRenderer`, `LocalFileStorage`, `SmtpEmailSender` | Singleton |
| `BlogMaintenanceService`, `EmailOutboxWorker` | Hosted services (mantenimiento cada hora; bandeja de correo cada `IntervaloEnvioSegundos`) | — |

También configura: `AuditHelper` → tabla `autentificacion.AuditoriaRegistros` mediante EF Core,
la política de rate limiting `BlogSharedRead` (20 req/min por IP) y `AuthPublic` (30 req/min por IP, login y registro), el registro automático
de validadores FluentValidation y la licencia Community de QuestPDF.

### 4.2 `Controllers/` — capa HTTP

| Controlador | Ruta base | Responsabilidad |
|---|---|---|
| `AuthController` | `/api/auth` | login, register, refresh, logout, perfil, cambio de contraseña, cambio del nombre de usuario propio (`PUT /nombre-usuario`), listado de usuarios, área/cargo de usuario |
| `AreasController` | `/api/areas` | CRUD de áreas y de cargos anidados (`/{areaId}/cargos`) |
| `UsuariosController` | `/api/usuarios` | CRUD de usuarios, reseteo de contraseña, asignación de roles |
| `RolesController` / `PermisosController` | `/api/roles`, `/api/permisos` | CRUD de roles y asignación de permisos a roles |
| `BlogsController` | `/api/blogs` | blogs/documentos, versiones, validaciones, estado, visibilidad, medios, lectura, enlaces e invitaciones |
| `ProyectosController` | `/api/proyectos` | proyectos (colecciones con nombre de blogs/documentos existentes), adjuntar/quitar documentos, enlaces y lectura pública (`/compartido/{token}`) |
| `BusquedaController` | `/api/busqueda` | buscador global: documentos (de cualquier categoría visible) y proyectos, una consulta por tipo |
| `ReviewGroupsController` | `/api/documentos/grupos-revision` | grupos revisores y sus integrantes |
| `EtiquetasController` | `/api/etiquetas` | listado y alta de etiquetas |
| `InvitacionesController` | `/api/invitaciones` | aceptar una invitación (`/{token}/aceptar`) |

Convenciones:

- Constructores primarios (`sealed class XController(IService svc)`), `CancellationToken`
  en cada acción y `[ProducesResponseType]` documentando cada código.
- El id del usuario se lee del claim `NameIdentifier` o `sub`. Los controladores de
  administración heredan de `ManagementControllerBase.ActorId`; en otros se usan
  helpers locales (`RequireUserId`, `OptionalUserId`).
- Toda respuesta se envuelve en `ApiResponse<T>` (`Success`, `SuccessPaged`, `Failure`,
  `ValidationError`). Las bajas/asignaciones devuelven `204 NoContent`.
- Los `null` / `false` devueltos por un servicio se traducen a `404`.
- `BlogsController` comprueba permisos en el controlador (`RequirePermissionAsync`,
  `RequireAuthorOrPermissionAsync`) y valida con `IValidator<T>` inyectado; los
  controladores de administración y grupos revisores delegan la comprobación de permisos
  en el servicio.

### 4.3 `Application/` — contratos

- `Blogs/BlogContracts.cs`: DTOs (`BlogDto`, `BlogSummaryDto`, `BlogVersionDto`,
  `ReviewGroupDto`…), requests (`CreateBlogRequest`, `CreateBlogVersionRequest`…),
  `BlogQuery` (paginación: `Page ≥ 1`, `1 ≤ PageSize ≤ 100`), `BlogMapping` (entidad → DTO)
  e interfaces (`IBlogService`, `IBlogPermissionService`, `IBlogAccessService`,
  `IMarkdownRenderer`, `IFileStorage`, `IEmailSender`).
- `Blogs/BlogValidators.cs`: validadores FluentValidation. Reglas clave: título ≤ 250,
  descripción ≤ 500, Markdown ≤ 1 MB, etiquetas ≤ 60; los documentos (categoría ≠ `BLOG`)
  exigen `GrupoRevisionId` y al menos un `ApartadosAfectados` (≤ 150, sin duplicados);
  solo los documentos admiten áreas/cargos destino; los enlaces aceptan un código de
  ≤ 72 bytes UTF-8 (límite de BCrypt); las invitaciones requieren **exactamente uno** de
  `UsuarioId` o `Email`.
- `Blogs/IBlogDbContext.cs`: abstracción parcial del `DbContext`.
- `Management/ManagementContracts.cs`: DTOs y requests de administración (con
  DataAnnotations), `IAdministrationService` e `IAdministrationRepository`.

### 4.4 `Domain/` — entidades y reglas

`Domain/Blogs/BlogEntities.cs` define las constantes que **deben usarse siempre** en lugar
de literales:

| Clase | Valores |
|---|---|
| `BlogStates` | `BORRADOR`, `PUBLICADO`, `ARCHIVADO` |
| `BlogCategories` | `BLOG`, `CIRCULARES`, `MANUALES`, `PROCEDIMIENTOS`, `POLITICAS`, `CODIGOS`, `REGLAMENTOS`, `LINEAMIENTOS`, `GUIAS`, `PLANES`, `PROGRAMAS` |
| `BlogApprovalStates` | `NO_REQUERIDA`, `PENDIENTE`, `VALIDADO` |
| `BlogVisibilities` | `PRIVADO`, `INVITADOS`, `PUBLICO` |
| `BlogInvitationStates` | `PENDIENTE`, `ACEPTADA`, `REVOCADA`, `EXPIRADA` |
| `BlogVersionStates` | `BORRADOR`, `PENDIENTE`, `VALIDADO`, `PUBLICADO`, `REEMPLAZADO` |

Reglas de categoría: todo lo que no es `BLOG` requiere aprobación y admite audiencia;
`MANUALES`, `PROCEDIMIENTOS`, `CODIGOS`, `REGLAMENTOS`, `LINEAMIENTOS`, `GUIAS`, `PLANES` y `PROGRAMAS` sin destino son visibles
para cualquier usuario activo.
Excepción: en `CIRCULARES` el grupo revisor es opcional
(`BlogCategories.NeedsReviewGroup`); sin él, la aprobación no aplica
(`EstadoAprobacion = NO_REQUERIDA`) y se publica de inmediato. Las decisiones
por instancia (p. ej. si un blog concreto sigue el flujo de aprobación) deben
mirar `blog.EstadoAprobacion != NO_REQUERIDA`, no la categoría — una circular
auto-publicada y un `BLOG` comparten ese valor aunque sean categorías
distintas. Ver [CIRCULARES_FLUJO.md](./CIRCULARES_FLUJO.md).

`Domain/Entities/`: `Usuario` (con `AreaId`/`CargoId` y nombres desnormalizados),
`Area`/`Cargo` (jerarquía: el cargo pertenece a un área), `Rol`, `RolPermiso`,
`UsuarioRol`, `RefreshToken`, `AuditEntry`.

### 4.5 `Core/` — autenticación y auditoría

- `AuthService`: login por usuario o correo, registro (cuenta inactiva y sin roles hasta que un
  administrador la active), límite de intentos fallidos (`LoginAttemptLimiter`: 5 por cuenta e IP cada 15 min, en memoria), rotación de
  refresh tokens (el anterior se revoca al refrescar), cambio de contraseña (la propia, o la
  de otro usuario con `usuarios.editar`; ambos revocan todos los refresh tokens del usuario, igual
  que `PUT /api/usuarios/{id}/password`, y el propio devuelve tokens nuevos), perfil con
  roles y permisos, actualización de área/cargo (requiere `usuarios.editar`), foto de
  perfil propia (`PUT`/`DELETE /api/auth/foto-perfil`; PNG/JPG/WEBP/GIF ≤ 5 MB, firma de
  bytes validada, se guarda en `IUserAvatarStorage` — carpeta propia, no la de medios de
  blogs — y se borra la anterior al reemplazarla). `FotoPerfilUrl` (resuelta por
  `UsuarioMapping.ResolveFotoPerfilUrl`) viaja en `UsuarioProfile`, `UsuarioBasic` y
  `ManagedUserDto`.
- `AuditHelper.ExecuteWithAuditAsync`: ejecuta la operación y, si tiene éxito, registra
  el usuario del JWT, los valores anterior/nuevo y el tipo de operación en
  `autentificacion.AuditoriaRegistros` mediante EF Core. Lo usa `UsuarioRepository`.
- Nota: `IAditHelper.cs` (nombre con errata) declara la interfaz en el namespace
  `Core.Services`, no en `Core.Interfaces`.

### 4.6 `Infrastructure/` — implementaciones

**Acceso a datos:** todos los módulos usan EF Core a través de `BlogDbContext`. El contexto
mapea documentos, proyectos, usuarios, roles, permisos, refresh tokens, áreas/cargos y
auditoría. Las consultas y escrituras nuevas deben expresarse con LINQ/EF Core; no se usa
Dapper ni SQL directo. Cualquier cambio de modelo exige un script SQL equivalente en
`Database/` y su configuración en `OnModelCreating` (nombres de índices y constraints
incluidos). El proveedor es Npgsql. Las fechas se guardan como instantes UTC en
`timestamp with time zone`; los defaults SQL del modelo deben ser compatibles con PostgreSQL.

**Blogs (`Infrastructure/Blogs/`):**

- `BlogService` — lógica principal. Es una clase `partial` repartida por tema (misma clase y mismo
  `IBlogService`; el constructor y las ayudas compartidas viven en `BlogService.cs`). Agrega cada método
  nuevo en el archivo de su tema:

  | Archivo | Contenido |
  |---|---|
  | `BlogService.cs` | constructor, crear/editar/eliminar, estado, plantilla, `BlogsWithDetails`, slug, `QueueNotification` |
  | `BlogService.Queries.cs` | listados (`ListAsync`, pendientes, disponibles) y `conteos` |
  | `BlogService.Versions.cs` | versiones, validación, publicación, reactivación, borradores, etiqueta y descripción |
  | `BlogService.ReviewGroups.cs` | grupos revisores e integrantes |
  | `BlogService.Audience.cs` | visibilidad, áreas/cargos destino y su aviso de publicación |
  | `BlogService.Tags.cs` | etiquetas |
  | `BlogService.Media.cs` | subida y validación de medios, vinculación, PDF de contenido |
  | `BlogService.Sharing.cs` | enlaces e invitaciones (incluida la lectura por token) |
  | `BlogService.Reading.cs` | lectura por slug, control de cambios, estadísticas, acuses, `BlogAccesosLog` |

  - Crear: genera slug único, guarda audiencia (la primera área/cargo también se copia a
    las columnas antiguas `AreaDestinoId`/`CargoDestinoId` para compatibilidad y rollback)
    y, si es documento, crea la versión 1 pendiente dentro de la misma transacción.
  - Borradores (todas las categorías salvo `BLOG`): `POST`/`PUT` con `borrador: true` guardan una
    versión `BORRADOR` (como máximo una por documento) sin revisores, sin notificar ni publicar; el grupo
    y los apartados son opcionales hasta enviarla. Mientras exista, cada `PUT` edita ese borrador en vez
    de crear versión; con `borrador: false` se envía: pasa a `PENDIENTE` con los revisores del grupo (aviso
    `EN_REVISION`) o, en una circular sin grupo, se publica. Si el documento aún no está publicado, el
    blog refleja el contenido del borrador (nadie más lo ve).
  - Editar un documento **no** modifica el contenido publicado: crea una nueva versión
    `PENDIENTE` (transacción `Serializable`). Editar un `BLOG` sí lo modifica directamente.
  - Versiones: los revisores se copian del grupo al crear la versión; cada uno valida
    individualmente; con todas las validaciones la versión pasa a `VALIDADO`; al publicar,
    la versión publicada anterior pasa a `REEMPLAZADO` y se copia el contenido al blog.
  - Un documento no puede publicarse con `PATCH /estado`; debe usarse
    `POST /api/blogs/{id}/versiones/{versionId}/publicar`.
  - Versiones administrables sin abrir el editor: `PATCH .../versiones/{versionId}/etiqueta` cambia el
    número visible (`Etiqueta`, p. ej. `2.0.1` → `2.1.2`, único por documento; las nuevas reciben `{Numero}.0.0`),
    `POST .../duplicar` crea un `BORRADOR` copiando otra versión, `POST .../enviar` manda un borrador a
    validación y `DELETE .../versiones/{versionId}` la elimina con borrado lógico (`EliminadoEn`, oculto por un
    filtro global de EF; la `PUBLICADO` vigente da `409`). `Numero` sigue siendo el consecutivo interno y
    cuenta también las eliminadas.
  - Control de cambios: las lecturas (`leer`, `compartido`, `invitacion`) devuelven `controlCambios` con las
    versiones `PUBLICADO`/`REEMPLAZADO` (versión, fecha `ModificadoEn`, responsable = grupo revisor que la validó (`GrupoNombre`), descripción).
    La descripción es `DescripcionCambio` (editable con `PATCH .../versiones/{versionId}/descripcion`) o, si está
    vacía, los apartados afectados. La plantilla decide si se muestra (`encabezado.controlCambios`, por defecto true).
  - Salvo que se eliminen a propósito, las versiones no se borran: cada versión (`BlogVersiones`) conserva su contenido con
    su `Numero` y `Estado`, aunque sea `REEMPLAZADO`. Para volver a una versión anterior,
    `POST /api/blogs/{id}/versiones/{versionId}/reactivar` intercambia el `Estado` entre
    esa versión (pasa a `PUBLICADO`) y la vigente (pasa a `REEMPLAZADO`) y copia su
    contenido/etiquetas/medios al blog, sin crear versión nueva ni exigir revalidación.
  - Eliminar es lógico (`EliminadoEn`); todas las consultas filtran `EliminadoEn == null`.
  - Medios: lista blanca de extensión + MIME + firma de bytes (`png`, `jpg/jpeg`, `webp`,
    `gif`, `svg`, `mp4`, `webm`, `pdf`); imágenes ≤ 10 MB, vídeo ≤ 200 MB, PDF ≤ 20 MB; los
    SVG se sanean.
  - Cada lectura (`leer/{slug}`, `compartido/{token}`, `invitacion/{token}`) se registra en `BlogAccesosLog`.
  - Enlaces e invitaciones: sus `url` se arman con `EmailSettings:UrlFrontend` y abren el lector
    público del frontend (`/blog/compartido/:token`, `/blog/invitacion/:token`), sin panel ni sesión.
    Ambos tokens son concesiones explícitas: valen aunque el contenido sea `PRIVADO` o tenga
    destinos, pero solo si está publicado (y validado si sigue el flujo de revisión).
    Leer por enlace aplica siempre sus reglas (código, usos, expiración), aunque quien lo abra sea el
    autor o tenga `blogs.ver-todos`. El código se guarda como hash BCrypt (para validar) y cifrado con
    Data Protection (`CodigoCifrado`, para mostrarlo en `GET /enlaces`). Las invitaciones admiten lo mismo
    (`codigo`, obligatorio si son por correo y enviado en el correo) y `maxUsos` (máximo de lecturas con
    el token; agotado → `410`). `DELETE .../permanente` borra
    enlaces e invitaciones; `DELETE` sin sufijo solo los revoca.
  - Contenido en PDF: cualquier categoría puede llevar, además del Markdown, un PDF
    (`ContenidoPdfMediaId`, un `BlogMedia` subido por `/api/blogs/media`) o ambos;
    `MergeMediaIds` lo asocia al blog/versión aunque no venga repetido en `mediaIds`.
    Con ambos a la vez, qué se muestra al entrar lo decide la plantilla
    (`PlantillaId` → `pdfViewer.contenidoInicial`, "pdf" o "markdown"; el frontend
    ofrece pestañas para cambiar al otro). Con solo uno de los dos, se muestra ese.
    Una vez publicada, cualquier
    usuario autenticado puede confirmar su lectura de una circular con `POST /{id}/acuse`
    (`BlogAcuseEnterado`, único por usuario/circular, idempotente; solo aplica a `CIRCULARES`).
    `GET /{id}/pdf` descarga ese PDF como adjunto (`Content-Disposition: attachment`),
    leyéndolo del disco en vez de servirlo por el `/uploads` estático; requiere ser el
    autor o tener `blogs.pdf.descargar`.
- `BlogAccessService.PuedeVerAsync` — decide la visibilidad, en este orden: autor o
  `blogs.ver-todos` → enlace compartido (solo publicado/validado; expiración, máximo de
  usos, código BCrypt; el incremento de usos es atómico) → documento `PRIVADO` (solo
  revisores de una versión pendiente) → documento no publicado/validado (denegado) →
  audiencia por área/cargo (basta coincidir con uno) → manuales/procedimientos sin destino
  (cualquier usuario activo) → `PUBLICO` → `INVITADOS` con invitación aceptada.
- `BlogPermissionService` — `HasAsync` e `IsAuthorOrHasAsync` contra
  `Usuarios_Roles` → `Roles_Permisos` → `Permisos` (solo usuarios y roles activos).
- `BlogSecurityServices.cs` — `MarkdownRenderer` (Markdig + HtmlSanitizer con lista blanca
  de etiquetas; solo iframes de YouTube/Vimeo), `LocalFileStorage` (nombres GUID,
  protección contra path traversal al borrar).
- `BlogMaintenanceService` — cada hora marca invitaciones vencidas como `EXPIRADA` y
  borra hasta 100 medios huérfanos (sin blog) con más de 24 h.

**Notificaciones por correo (`Infrastructure/Notifications/`) — bandeja de salida persistente:**

- `BlogService` registra cada evento en `documentos.NotificacionesCorreo`
  (`QueueNotification`) **antes del `SaveChanges`**, así que se confirma en la misma
  transacción que el cambio del documento: si la operación falla no hay correo, y si se
  confirma el correo no se pierde aunque la API se reinicie.
- `EmailOutboxWorker` (servicio en segundo plano, cada `IntervaloEnvioSegundos`):
  1. Convierte los eventos `PENDIENTE` en un correo por destinatario en
     `documentos.CorreosSalida` (`NotificationEmailBuilder` resuelve destinatarios y HTML)
     y marca el evento `PROCESADA`. El índice único `(NotificacionId, Destinatario)` evita
     duplicados.
  2. Envía los correos `PENDIENTE` con `SmtpEmailSender` y guarda el resultado de cada uno.
     Si falla, reintenta a los 1, 5, 15, 60 y 240 min; al llegar a `MaxIntentos` queda en
     `ERROR` con `UltimoError`.
  3. Borra los `ENVIADO` con más de `DiasConservarEnviados` días.
- Si SMTP no está configurado (`Habilitado = false`, o falta `Host`/`CorreoRemitente`), los
  correos **esperan** en la tabla y salen al configurarlo.
- Las invitaciones también pasan por `CorreosSalida`: el correo lleva el enlace
  `{UrlFrontend}/blog/invitacion/{token}` y se envía a la dirección indicada o al correo del usuario invitado.
- Correos de cuenta (`AccountEmailService`, directo a `CorreosSalida`): alta de usuario
  (`POST /api/usuarios`) y cambio de contraseña por un administrador (`PUT /api/usuarios/{id}/password`,
  `PUT /api/auth/cambiar-password`). Incluyen usuario y contraseña y piden cambiarla desde
  **Configuración**. El cambio que hace el propio usuario (`actualizar-password`) no envía correo.
- Al enviarse, el worker vacía `CuerpoHtml` para que las contraseñas no queden guardadas.
- Diseño de los correos: `EmailTemplates.Layout` usa la paleta del frontend (`styles_theme-colors.scss`) y el logo
  `Resources/Email/logo-fincrece.png` (copia reducida del logo del frontend), embebido en el ensamblado y adjuntado
  como imagen CID (`cid:logo-fincrece`) por `SmtpEmailSender`, así se ve aunque el frontend no sea público.
- Antes de enviar, cada correo se **reserva** de forma atómica (su `ProximoIntentoEn` pasa 15 min al
  futuro solo si sigue disponible), así que dos instancias de la API no envían el mismo correo. Si el
  proceso muere a mitad del envío, la reserva vence y el correo se reintenta.
- Para reenviar un correo en `ERROR`: `UPDATE documentos.CorreosSalida SET Estado = 'PENDIENTE', Intentos = 0, ProximoIntentoEn = NULL WHERE Id = ...`.

| Evento | Disparador | Destinatarios |
|---|---|---|
| `PUBLICADO` | circular sin grupo creada, `PATCH /estado` a `PUBLICADO`, `POST .../publicar`; y en un documento ya publicado, `PATCH /visibilidad` o `PATCH /destino` que cambien visibilidad o destinos (solo a quien no recibió ya el aviso de esa publicación) | Según `BlogAccessService`: con audiencia → usuarios de esas áreas/cargos; sin audiencia → manuales/procedimientos o `PUBLICO`: todos los activos; circulares: `blog-ver-circulares`; `INVITADOS`: invitaciones aceptadas; `PRIVADO`: nadie. Solo categorías de `CategoriasNotificarPublicacion` (por defecto todas) |
| `EN_REVISION` | crear documento con revisión, editar documento, `POST /versiones` | revisores de la versión que aún no validan |
| `VALIDADO` | la última validación pasa la versión a `VALIDADO` | autor del documento y quien envió la versión |

**Administración (`Infrastructure/Administration/`):** `AdministrationService` comprueba
permisos (`areas.editar`, `usuarios.editar`, `usuarios.roles.editar`, `roles.editar`),
unicidad de nombres (`409`) y coherencia área/cargo; `AdministrationRepository` consulta
y persiste con EF Core. Las bajas son desactivaciones (`Activo = 0`).

**Auth (`Infrastructure/Auth/JwtExtensions.cs`):** valida issuer, audience, lifetime y
firma con `ClockSkew = 0`. Claims emitidos: `sub`, `unique_name`, `email`, `jti` y un
`role` por rol. Los permisos **no** van en el token: se consultan en BD en cada petición.

### 4.7 `Common/` — piezas transversales

- `ApiResponse<T>` + `PaginationMeta`: forma única de respuesta
  (`success`, `message`, `data`, `errors`, `pagination`, `timestamp`).
- `ApiException` y derivadas: `BadRequestException` (400), `UnauthorizedException` (401),
  `ForbiddenException` (403), `NotFoundException` (404), `ConflictException` (409),
  `UnprocessableException` (422). Están en el **namespace global**.
- `ErrorHandlingMiddleware`: convierte `ApiException` en su código HTTP; cualquier otra
  excepción se registra y devuelve `500` con un mensaje genérico.
- Restos de otros proyectos sin uso actual: `PagedResponse`, `RolesRequests`,
  `SolicitudBajaDtos`, `BitacoraNotificationPayload`.

### 4.8 `Database/` — scripts SQL

Todos (salvo los dos primeros) son **idempotentes** (`IF NOT EXISTS` / `MERGE`). Orden de
ejecución en una base nueva:

| # | Script | Contenido |
|---|---|---|
| 1 | `autentificacion.sql` | Esquema base: `Usuarios`, `Roles`, `Permisos`, `Roles_Permisos`, `Usuarios_Roles`, `RefreshTokens`, `AuditoriaRegistros` |
| 2 | `documentos.sql` | `Blogs`, `Etiquetas`, `BlogEtiquetas`, `BlogMedia`, `BlogEnlaces`, `BlogInvitaciones`, `BlogAccesosLog` |
| 3 | `documentos_categories_approval.sql` | Categoría, estado de aprobación, `BlogAprobaciones`, constraints |
| 4 | `organization_catalogs.sql` | Catálogos `Areas`/`Cargos`, migración de textos a IDs y FKs |
| 5 | `documents_multiple_audiences.sql` | `BlogAreasDestino`, `BlogCargosDestino` y migración del destino único |
| 6 | `blogs_permissions_seed.sql` | Alta de los 12 permisos en `autentificacion.Permisos` |
| 7 | `document_versions_approval_groups.sql` | `GruposRevision`, `GruposRevisionUsuarios`, `BlogVersiones`, `BlogVersionApartados`, `BlogVersionRevisores` y migración de documentos existentes |
| 8 | `document_process_fields.sql` | Columnas opcionales `Codigo`, `TipoProceso`, `Macroproceso`, `Subproceso` en `documentos.Blogs` |
| 9 | `blog_templates.sql` | `documentos.BlogPlantillas` (plantillas de estilo visual) y columna opcional `PlantillaId` en `documentos.Blogs` |
| 10 | `circulares_acuse_pdf.sql` | `ContenidoPdfMediaId` en `documentos.Blogs`/`BlogVersiones` (contenido en PDF) y tabla `documentos.BlogAcusesEnterado` (acuse de enterado de circulares) |
| 11 | `email_notifications.sql` | Bandeja de salida de correos: `documentos.NotificacionesCorreo` (eventos) y `documentos.CorreosSalida` (un correo por destinatario, con reintentos) |
| 12 | `document_categories_codigos_reglamentos_lineamientos.sql` | Categorías `CODIGOS`, `REGLAMENTOS` y `LINEAMIENTOS`: amplía `CK_Blogs_Categoria`, crea sus permisos `blog-ver-*` y los asigna a los roles que ya tienen `blog-ver-manuales` |
| 13 | `document_categories_guias_planes_programas.sql` | Categorías `GUIAS`, `PLANES` y `PROGRAMAS`: amplía `CK_Blogs_Categoria`, crea sus permisos `blog-ver-*` y los asigna a los roles que ya tienen `blog-ver-manuales` |
| 14 | `blog_links_visible_code.sql` | Columna `CodigoCifrado` en `documentos.BlogEnlaces`: el código de acceso cifrado (Data Protection) para volver a mostrarlo en el panel |
| 15 | `blog_invitations_code_reads.sql` | `CodigoHash`, `CodigoCifrado`, `MaxUsos` y `Usos` en `documentos.BlogInvitaciones`: código de acceso y máximo de lecturas de las invitaciones |
| 16 | `document_process_field_proceso.sql` | Columna opcional `Proceso` en `documentos.Blogs` (clasificación documental, entre `Macroproceso` y `Subproceso`) |
| 17 | `document_versions_labels.sql` | `Etiqueta` (número visible, p. ej. `2.1.2`), `EliminadoEn`/`EliminadoPorId` en `documentos.BlogVersiones`, índice único por documento y permisos `documentos.versiones.editar`/`eliminar` (asignados a los roles con `blogs.editar`/`blogs.eliminar`) |
| 18 | `document_versions_change_description.sql` | Columna `DescripcionCambio` en `documentos.BlogVersiones`: descripción editable de la modificación para el control de cambios |
| 19 | `blog_pdf_download_permission.sql` | Permiso `blogs.pdf.descargar` (descargar el PDF adjunto de contenido ajeno vía `GET /{id}/pdf`), asignado a los roles que ya tienen `blogs.ver-todos` |
| 20 | `blog_pdf_print_permission.sql` | Permiso `blogs.pdf.imprimir` (botón de imprimir del visor de PDF en contenido ajeno), asignado a los roles que ya tienen `blogs.ver-todos` |
| 21 | `user_profile_photo.sql` | Columna `FotoPerfilRuta` en `autentificacion.Usuarios` (ruta en disco de la foto de perfil; null si no tiene) |
| 22 | `proyectos.sql` | `documentos.Proyectos`, `documentos.ProyectoDocumentos` (adjuntos, referencia a `Blogs`) y `documentos.ProyectoEnlaces` (enlace público, mismo diseño que `BlogEnlaces`); permisos `proyectos.*`; concede `proyectos.*` a los roles que ya tienen el `blogs.*` equivalente |
| 23 | `proyecto_invitaciones.sql` | `documentos.ProyectoInvitaciones` (invitación por correo o a un usuario del sistema, mismo diseño que `BlogInvitaciones`, con `CodigoHash`/`CodigoCifrado`/`MaxUsos`/`Usos` incluidos desde el alta) |

Al añadir un script nuevo: hazlo idempotente, conserva las columnas antiguas mientras
haya que soportar rollback y documenta su lugar en esta tabla y en el README.

**Bootstrap PostgreSQL:** para una base PostgreSQL nueva, ejecuta en orden
`Database/PostgreSQL/001_autentificacion.sql`, `002_documentos.sql`,
`003_modulos.sql` y `004_admin_seed.sql`. El último crea el usuario configurado por
los valores editables al inicio del SQL, hashea la contraseña con BCrypt y concede al rol
`ADMIN` todos los permisos existentes. No depende de variables de entorno. Estos scripts
son bootstrap, no migran datos desde SQL Server ni alteran columnas faltantes en una base
PostgreSQL ya creada (`IF NOT EXISTS` solo omite objetos existentes). Los identificadores
PascalCase van entre comillas para conservar sus nombres. Las tablas de SQL Server permanecen
como scripts de referencia; no se ejecutan contra PostgreSQL.

---

### 4.9 `Proyectos/` — colecciones de blogs/documentos existentes

Un **proyecto** es una colección con nombre (`Nombre`, `Descripcion` opcional) que agrupa
blogs/documentos **ya existentes**, de cualquier categoría, por referencia (`ProyectoDocumento`
guarda `BlogId`, no copia contenido). Vive en `BlogDbContext` (mismo EF Core que Blogs, tablas
`documentos.Proyectos`/`ProyectoDocumentos`/`ProyectoEnlaces`), dentro del mismo contexto EF Core.

- `IProyectoService`/`ProyectoService` (`Infrastructure/Proyectos/`): CRUD de proyectos, adjuntar
  y quitar documentos, y el ciclo de vida de sus enlaces. `EliminadoEn` es borrado lógico con
  `HasQueryFilter` (como `BlogVersion`), así que las consultas no necesitan filtrarlo a mano.
- **Adjuntar un documento exige que quien lo hace ya pueda verlo** (`IBlogAccessService.PuedeVerAsync`,
  sin token): evita que el proyecto, a través de su enlace público, filtre contenido al que el
  usuario no tendría acceso de otra forma.
- **Permisos por recurso** (autor vs. ajeno) se resuelven dentro del servicio, no en el
  controlador (al revés que `BlogsController`): el autor del proyecto (`CreadoPorId`) puede
  todo sobre el suyo; `proyectos.editar`/`eliminar`/`compartir`/`ver-todos` cubren lo ajeno.
- **Enlace público** (`ProyectoEnlace`): mismo diseño que `BlogEnlace` —
  token aleatorio, código opcional (hash BCrypt para validar, cifrado con Data Protection para
  mostrarlo), expiración, máximo de usos (incremento atómico). `GET /api/proyectos/compartido/{token}`
  es una concesión explícita, igual que el enlace de un blog: al leerlo, cada documento adjunto
  solo se incluye si está publicado (y validado si sigue el flujo de revisión,
  `BlogAccessService.IsPublishedForReaders`), sin mirar visibilidad, audiencia ni quién lo pidió.
  La respuesta trae el contenido de cada documento ya listo (`contenidoHtml` renderizado,
  `contenidoPdfUrl` si tiene PDF; sin control de cambios), así que quien lo abre no vuelve a
  pasar por el acceso de ese blog. La URL pública abre `/proyecto/compartido/:token` en el
  frontend, sin panel ni sesión (mismo patrón que `/blog/compartido/:token`).
- **Invitación** (`ProyectoInvitacion`, tabla `documentos.ProyectoInvitaciones`): mismo diseño que
  `BlogInvitacion` — a un usuario del sistema (`UsuarioId`) o por correo (`Email`, exige código),
  con `ExpiraEn`/`MaxUsos` opcionales. Por correo, el código y el enlace
  (`/proyecto/invitacion/:token`) se dejan en `documentos.CorreosSalida` (mismo mecanismo que las
  notificaciones de blogs; `EmailOutboxWorker` lo envía) usando `EmailTemplates.Invitation` con el
  texto adaptado a "proyecto" en vez de "documento". `GET /api/proyectos/invitacion/{token}` es la
  misma concesión explícita que el enlace (solo documentos publicados/validados) y, a diferencia
  del enlace del blog original, **no** reasocia la invitación a la cuenta de quien la abre si
  entró por correo (simplificación: el único consumidor real de esa reasociación en blogs no
  estaba cableado en el frontend).
- No tiene versiones ni control de cambios: es solo una colección con nombre, sus enlaces y sus
  invitaciones, no un tipo de contenido nuevo.

---

### 4.10 `Busqueda/` — buscador global

`BusquedaController` (`GET /api/busqueda?q=...&limit=`) combina documentos y proyectos en una
sola respuesta, con una única consulta EF Core por tipo (no una por categoría):

- Reutiliza `IBlogService.ListAsync`/`IProyectoService.ListAsync` tal cual; no hay un
  `IBusquedaService` propio, solo el DTO combinado `BusquedaResultDto` (`Application/Busqueda/`).
- `BlogQuery` gana un campo `Categorias` (lista), además del `Categoria` (único) que ya tenía;
  con `Categorias` presente, `BlogService.ListAsync` filtra por `IN` en una sola consulta en vez
  de repetirla por categoría. Lo arma el controlador calculando, sin `blogs.ver-todos`, las
  categorías cuyo permiso `blog-ver-*` sí tiene (mismo cálculo que `GET /api/blogs/conteos`,
  factorizado en `BlogCategories.ListPermissions`).
- `q` con menos de 2 caracteres no busca: responde una vista previa con lo último creado (4 por
  categoría visible, vía `N` llamadas secuenciales a `ListAsync` acotadas a `N` = número de
  categorías del usuario — no una ventana SQL, pero solo corre al abrir el buscador, no por tecla).
- Ambas llamadas (documentos y proyectos) van **secuenciales**, nunca con `Task.WhenAll`: comparten
  el mismo `BlogDbContext` scoped y EF Core no admite dos operaciones concurrentes sobre la misma
  instancia (tirón real: lanzaba `500` con `ConcurrencyDetector`).

---

## 5. Permisos (RBAC)

| Permiso | Habilita |
|---|---|
| `blogs.crear` | crear contenido, subir medios, crear/listar etiquetas, `mis-blogs` |
| `blogs.editar` | editar o crear versiones de contenido ajeno, cambiar estado (no publicar) |
| `blogs.eliminar` | eliminar contenido ajeno |
| `blogs.publicar` | publicar contenido/versiones ajenos |
| `blogs.compartir` | visibilidad, enlaces e invitaciones de contenido ajeno |
| `blogs.ver-todos` | ver y listar todo el contenido |
| `blogs.pdf.descargar` | descargar (`GET /{id}/pdf`) el PDF adjunto de contenido ajeno |
| `blogs.pdf.imprimir` | ver el botón de imprimir del visor de PDF en contenido ajeno (solo frontend; no hay endpoint que lo exija) |
| `blog-ver-circulares` | listar `GET /api/blogs?categoria=CIRCULARES` sin `blogs.ver-todos` |
| `blog-ver-procedimientos` | listar `GET /api/blogs?categoria=PROCEDIMIENTOS` sin `blogs.ver-todos` |
| `blog-ver-manuales` | listar `GET /api/blogs?categoria=MANUALES` sin `blogs.ver-todos` |
| `blog-ver-politicas` | listar `GET /api/blogs?categoria=POLITICAS` sin `blogs.ver-todos` |
| `blog-ver-codigos` | listar `GET /api/blogs?categoria=CODIGOS` sin `blogs.ver-todos` |
| `blog-ver-reglamentos` | listar `GET /api/blogs?categoria=REGLAMENTOS` sin `blogs.ver-todos` |
| `blog-ver-lineamientos` | listar `GET /api/blogs?categoria=LINEAMIENTOS` sin `blogs.ver-todos` |
| `blog-ver-guias` | listar `GET /api/blogs?categoria=GUIAS` sin `blogs.ver-todos` |
| `blog-ver-planes` | listar `GET /api/blogs?categoria=PLANES` sin `blogs.ver-todos` |
| `blog-ver-programas` | listar `GET /api/blogs?categoria=PROGRAMAS` sin `blogs.ver-todos` |
| `documentos.aprobar` | listar todo lo pendiente de validación, ver grupos revisores |
| `documentos.grupos.editar` | administrar grupos revisores |
| `documentos.versiones.editar` | cambiar el número visible de una versión, crear un borrador desde otra versión y enviar borradores (sin abrir el editor) |
| `documentos.versiones.eliminar` | eliminar versiones (borrado lógico; nunca la publicada vigente) |
| `areas.editar` | crear/editar/desactivar áreas y cargos |
| `usuarios.editar` | administrar usuarios y su área/cargo |
| `roles.editar` | administrar roles y sus permisos, listar permisos |
| `usuarios.roles.editar` | asignar/quitar roles a usuarios |
| `proyectos.crear` | crear proyectos |
| `proyectos.editar` | editar o adjuntar/quitar documentos en proyectos ajenos |
| `proyectos.eliminar` | eliminar proyectos ajenos |
| `proyectos.compartir` | administrar enlaces de proyectos ajenos |
| `proyectos.ver-todos` | ver y listar todos los proyectos |

El **autor** de un contenido puede editarlo, versionarlo, publicarlo, compartirlo y
eliminarlo sin el permiso correspondiente (`IsAuthorOrHasAsync`). Validar una versión
solo lo puede hacer un revisor asignado a esa versión. Lo mismo aplica a proyectos: quien
los creó (`CreadoPorId`) puede editarlos, adjuntar/quitar documentos, compartirlos y
eliminarlos sin los permisos `proyectos.*`.

Si añades un permiso: agrégalo a `blogs_permissions_seed.sql`, a esta tabla y a
`API_ENDPOINTS.md`.

---

## 6. Configuración

Claves de `appsettings.json` (sobrescribibles por variables de entorno con `__`):

| Clave | Uso |
|---|---|
| `ConnectionStrings:DefaultConnection` | Npgsql (`Host`, `Port`, `Database`, `Username`, `Password`) |
| `JwtSettings:SecretKey`, `Issuer`, `Audience`, `ExpirationMinutes` | Emisión/validación del JWT |
| `JwtSettings:RefreshTokenExpirationDays` | Vigencia del refresh token (por defecto 7) |
| `Cors:OrigenesPermitidos` | Orígenes permitidos además del de `EmailSettings:UrlFrontend`, separados por comas; en Development se añade `http://localhost:4200` |
| `FileStorage:RutaBase` | Carpeta servida en `/uploads` |
| `FileStorage:AvatarsPath` | Opcional; por defecto `RutaBase\avatars` (fotos de perfil) |
| `FileStorage:BlogMediaPath` | Opcional; por defecto `RutaBase\blog-media` |
| `EmailSettings:Host`, `Puerto`, `UsarSsl`, `Usuario`, `Contrasena`, `CorreoRemitente`, `NombreRemitente` | Cuenta SMTP del servicio de correos (465 = SSL implícito, 587/25 = STARTTLS; envío con MailKit) |
| `EmailSettings:Habilitado`, `UrlFrontend`, `CategoriasNotificarPublicacion` | Activa los envíos, base de los enlaces y categorías cuya publicación se notifica |
| `EmailSettings:IntervaloEnvioSegundos`, `MaxIntentos`, `DiasConservarEnviados` | Frecuencia de la bandeja de salida, reintentos por correo y retención de enviados |
| `DataProtection:RutaClaves` | Opcional: carpeta de claves de Data Protection (cifrado de los códigos de enlaces). Necesaria en IIS sin perfil de usuario; si se pierden las claves, los códigos guardados dejan de mostrarse pero siguen validando |
| `Serilog` | Niveles de log (salida: consola y `logs/api-YYYYMMDD.log`) |

**No añadas secretos nuevos a los `appsettings*.json` versionados**; usa variables de
entorno o *user secrets*.

---

## 7. Cómo añadir funcionalidad

**Nuevo endpoint de blogs/documentos**
1. Request/DTO y firma en `Application/Blogs/BlogContracts.cs`.
2. Validador en `BlogValidators.cs` si recibe cuerpo (se registra solo).
3. Lógica en `Infrastructure/Blogs/BlogService.cs`; lanza `ApiException` para errores de negocio.
4. Acción en `BlogsController` con comprobación de permiso y `[ProducesResponseType]`.
5. Si cambia el modelo: entidad en `Domain/Blogs`, mapeo en `BlogDbContext`, script en `Database/`.
6. Documenta la ruta en `API_ENDPOINTS.md` y añade un ejemplo en `ApiRespaldoDocumental.http`.

**Nuevo endpoint de administración**
1. DTO/request (con DataAnnotations) e interfaz en `Application/Management/ManagementContracts.cs`.
2. Consultas EF Core en `AdministrationRepository`; reglas y permisos en `AdministrationService`.
3. Controlador heredando de `ManagementControllerBase`.

---

## 8. Reglas para agentes

- Compila (`dotnet build`) antes de dar un cambio por terminado; no hay tests automáticos.
- No modifiques el esquema sin su script SQL idempotente correspondiente.
- Usa las constantes de `Domain/Blogs` en vez de literales de estado o categoría.
- Mantén las respuestas dentro de `ApiResponse<T>` y los errores como `ApiException`.
- Propaga `CancellationToken` en toda la cadena.
- Las operaciones de versiones usan transacciones `Serializable`; no las relajes.
- No registres tokens de enlace/invitación ni códigos de acceso en los logs.
- Mensajes de error y comentarios de usuario final en español.
- No edites `bin/`, `obj/`, `publish/`, `logs/` ni `uploads/`.
- Mantén sincronizados `API_ENDPOINTS.md`, `ApiRespaldoDocumental.http`, este archivo y el README.

---

## 9. Problemas conocidos / deuda técnica

- `appsettings.json` y `appsettings.Development.json` están versionados con la cadena de
  conexión y la clave JWT reales. Deben moverse a variables de entorno y rotarse.
- `AddSignalR()` está registrado pero no hay ningún hub mapeado; `test-signalr.html`
  apunta a `/hubs/notifications`, que no existe.
- `ApiRespaldoDocumental.http` contiene peticiones heredadas (`/weatherforecast`,
  `/api/ReporteContabilidad/...`) que no existen en esta API.
- Paquetes sin uso actual: `ClosedXML`, `X.PagedList`; `ExcelDataReader` y `QuestPDF`
  solo se inicializan en `Program.cs`.
- La lógica de extracción del id de usuario está duplicada en varios controladores.
