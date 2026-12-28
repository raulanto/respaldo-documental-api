# Flujo de circulares

Documento de referencia para agentes y desarrolladores sobre cómo se crean,
publican y confirman las circulares (`Categoria = CIRCULARES`). Complementa
[AGENTS.md](./AGENTS.md) §4.4/§4.6 y [API_ENDPOINTS.md](./API_ENDPOINTS.md).

## 1. Qué las hace distintas

A diferencia de `MANUALES`, `PROCEDIMIENTOS`, `POLITICAS`, `CODIGOS`, `REGLAMENTOS`, `LINEAMIENTOS`, `GUIAS`, `PLANES` y `PROGRAMAS` (que **siempre**
requieren un grupo revisor), una circular decide caso por caso:

| Al crear/editar envías... | Qué pasa |
|---|---|
| `grupoRevisionId` + `apartadosAfectados` | Sigue el flujo normal de versión/validación/publicación, igual que un documento. |
| Ninguno de los dos | Se publica de inmediato, sin aprobación. |

Esta decisión la toma `BlogCategories.NeedsReviewGroup(categoria, grupoProvisto)`
(`Domain/Blogs/BlogEntities.cs`). Para cualquier otra categoría, equivale a
`RequiresApproval(categoria)` (siempre `true` salvo `BLOG`); para `CIRCULARES`
es simplemente "¿se envió un grupo?".

Esto también aplica a **editar**: una circular auto-publicada puede editarse
directo (sin grupo) o, si esa edición concreta incluye un grupo, mandarse a
revisión como corrección pendiente — sin tocar el contenido publicado hasta
que esa corrección se valide y publique.

## 2. Por qué `EstadoAprobacion`, no la categoría, decide en tiempo de ejecución

Como la misma categoría (`CIRCULARES`) puede o no pasar por aprobación según
la operación, el código que opera sobre un `Blog` ya creado **nunca** vuelve a
preguntar `RequiresApproval(blog.Categoria)` para decidir si esa instancia
sigue el flujo de versiones. Usa el estado real que quedó grabado:

- `blog.EstadoAprobacion == NO_REQUERIDA` → esta instancia no sigue el flujo de
  aprobación (como un `BLOG`): `PATCH /estado` puede publicarla directo, y es
  visible sin exigir `VALIDADO`.
- `blog.EstadoAprobacion != NO_REQUERIDA` (`PENDIENTE` o `VALIDADO`) → sigue el
  flujo de versiones: `PATCH /estado` no puede publicarla, hay que usar
  `POST /versiones/{versionId}/publicar`, y solo es visible públicamente
  cuando esté `PUBLICADO` + `VALIDADO`.

Afectados: `BlogAccessService.PuedeVerAsync` (visibilidad) y
`BlogService.SetStateAsync` (los dos `ConflictException` de `PATCH /estado`).
`GetVersionsAsync` / `CreateVersionAsync` / `PublishVersionAsync` sí siguen
preguntando por categoría (`RequiresApproval(blog.Categoria)`): esas rutas
existen para la categoría en general — una circular auto-publicada puede
igual recibir una versión de corrección más adelante.

## 3. Creación — `POST /api/blogs`

```
categoria = request.Categoria
requiereRevision = NeedsReviewGroup(categoria, request.GrupoRevisionId.HasValue)
publicaInmediato = categoria == CIRCULARES && !requiereRevision

crear Blog con:
  EstadoAprobacion = requiereRevision ? PENDIENTE : NO_REQUERIDA
  Estado           = publicaInmediato ? PUBLICADO : BORRADOR
  PublicadoEn      = publicaInmediato ? ahora : null

si requiereRevision:
  crear BlogVersion #1 (PENDIENTE) con los revisores del grupo
```

Sin `grupoRevisionId`, la circular queda `PUBLICADO`/`NO_REQUERIDA` desde el
primer `SaveChanges`: no hay versión, no hay revisores, no hay espera.

## 4. Edición — `PUT /api/blogs/{id}`

Misma decisión (`NeedsReviewGroup(blog.Categoria, request.GrupoRevisionId.HasValue)`),
pero evaluada sobre la petición de edición, no sobre cómo se creó
originalmente:

- Con grupo → crea una `BlogVersion` pendiente (transacción `Serializable`),
  igual que editar un documento. El contenido publicado no cambia hasta
  `POST /versiones/{versionId}/publicar`.
- Sin grupo → actualiza `Blog` directamente (título, contenido, PDF, etiquetas,
  medios), igual que editar un `BLOG`. No crea versión ni cambia `Estado`.

## 5. Contenido: Markdown, PDF o ambos

`contenidoMd` sigue siendo el campo de contenido normal. Para una circular que
es solo un PDF escaneado o maquetado aparte:

1. `POST /api/blogs/media` con el PDF (`application/pdf`, firma `%PDF`, ≤ 20 MB) →
   devuelve `{ id, url, ... }`.
2. Enviar ese `id` en `contenidoPdfMediaId` al crear/editar la circular (o al
   crear una versión). **No** hace falta repetirlo en `mediaIds`: el servicio
   lo agrega automáticamente a la lista a adjuntar (`BlogService.MergeMediaIds`).

Reglas:

- `contenidoPdfMediaId` solo es válido para `CIRCULARES`; en cualquier otra
  categoría la API responde `400` (`CreateBlogValidator` para creación;
  `BlogService.EnsureContenidoPdfValidoAsync` cubre edición y versiones, donde
  la categoría no viaja en el cuerpo de la petición).
- El medio referenciado debe existir y tener `MimeType = application/pdf`.
- La respuesta expone `contenidoPdfUrl` (resuelto desde el medio adjunto) en
  `BlogDto`, `BlogReadDto` y `BlogVersionDto`.
- Al publicar una versión con PDF, `PublishVersionAsync` copia
  `ContenidoPdfMediaId` de la versión al blog, igual que ya hace con
  `ContenidoMd`/`PortadaUrl`.

## 6. Acuse de enterado

Una vez `blog.Estado == PUBLICADO` y `blog.Categoria == CIRCULARES`:

- `POST /api/blogs/{id}/acuse` (JWT, cualquier usuario autenticado) registra
  `(BlogId, UsuarioId, EnteradoEn = ahora)` en `documentos.BlogAcusesEnterado`
  (único por `BlogId`+`UsuarioId`). Si el usuario ya tenía un acuse, devuelve
  el mismo registro sin pisar la fecha — es idempotente, no "vuelve a marcar".
- Fuera de esas condiciones responde `400` (no es circular) o `409` (no está
  publicada aún).
- `GET /api/blogs/{id}/acuses` (autor o `blogs.ver-todos`) lista
  `usuarioId` + `enteradoEn` de todos los que confirmaron, para llevar control
  de quién ya se enteró.

No hay revalidación automática: si la circular se corrige vía una nueva
versión, los acuses anteriores se conservan tal cual (no hay "versión" en la
tabla de acuses). Si se necesita exigir un nuevo acuse por corrección, es una
ampliación futura, no cubierta aquí.

## 7. Resumen de piezas nuevas

| Pieza | Dónde |
|---|---|
| `BlogCategories.NeedsReviewGroup` | `Domain/Blogs/BlogEntities.cs` |
| `Blog.ContenidoPdfMediaId`, `BlogVersion.ContenidoPdfMediaId` | `Domain/Blogs/BlogEntities.cs` |
| `BlogAcuseEnterado` (entidad + tabla) | `Domain/Blogs/BlogEntities.cs`, `Database/circulares_acuse_pdf.sql` |
| `EnsureContenidoPdfValidoAsync`, `MergeMediaIds` | `Infrastructure/Blogs/BlogService.cs` |
| `RegistrarAcuseAsync`, `GetAcusesAsync` | `Infrastructure/Blogs/BlogService.cs` + `IBlogService` |
| `POST /{id}/acuse`, `GET /{id}/acuses` | `Controllers/BlogsController.cs` |
| Script de migración #10 | `Database/circulares_acuse_pdf.sql` (ver AGENTS.md §4.8) |
