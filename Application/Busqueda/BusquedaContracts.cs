using ApiRespaldoDocumental.Application.Blogs;
using ApiRespaldoDocumental.Application.Proyectos;

namespace ApiRespaldoDocumental.Application.Busqueda;

/// <summary>Documentos recientes de una categoría (vista previa del buscador sin escribir nada).</summary>
public sealed record CategoriaRecientesDto(string Categoria, IReadOnlyList<BlogSummaryDto> Documentos);

/// <summary>
/// Resultado combinado de la búsqueda global. Con <c>q</c> de menos de 2 caracteres, <c>Documentos</c>/
/// <c>Proyectos</c> van vacíos y se llena <c>RecientesPorCategoria</c> (vista previa); si no, al revés.
/// </summary>
public sealed record BusquedaResultDto(
    IReadOnlyList<BlogSummaryDto> Documentos,
    IReadOnlyList<ProyectoSummaryDto> Proyectos,
    IReadOnlyList<CategoriaRecientesDto>? RecientesPorCategoria = null);
