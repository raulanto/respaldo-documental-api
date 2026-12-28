using ApiRespaldoDocumental.Application.Management;
using ApiRespaldoDocumental.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApiRespaldoDocumental.Controllers;

[ApiController]
[Authorize]
[Route("api/areas")]
public sealed class AreasController(IAdministrationService administration) : ManagementControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<AreaDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAreas(CancellationToken cancellationToken) =>
        Ok(ApiResponse<IReadOnlyList<AreaDto>>.Success(
            await administration.GetAreasAsync(cancellationToken)));

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<AreaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetArea(int id, CancellationToken cancellationToken)
    {
        var area = await administration.GetAreaAsync(id, cancellationToken);
        return area is null
            ? NotFound(ApiResponse<object>.Failure("Área no encontrada."))
            : Ok(ApiResponse<AreaDto>.Success(area));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<AreaDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateArea(
        [FromBody] CreateAreaRequest request, CancellationToken cancellationToken)
    {
        var area = await administration.CreateAreaAsync(ActorId, request, cancellationToken);
        return CreatedAtAction(nameof(GetArea), new { id = area.Id },
            ApiResponse<AreaDto>.Success(area, "Área creada."));
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<AreaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateArea(
        int id, [FromBody] UpdateAreaRequest request, CancellationToken cancellationToken)
    {
        var area = await administration.UpdateAreaAsync(ActorId, id, request, cancellationToken);
        return area is null
            ? NotFound(ApiResponse<object>.Failure("Área no encontrada."))
            : Ok(ApiResponse<AreaDto>.Success(area, "Área actualizada."));
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeactivateArea(int id, CancellationToken cancellationToken) =>
        await administration.DeactivateAreaAsync(ActorId, id, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Área no encontrada o ya inactiva."));

    [HttpGet("{areaId:int}/cargos")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<CargoDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCargos(int areaId, CancellationToken cancellationToken)
    {
        var cargos = await administration.GetCargosAsync(areaId, cancellationToken);
        return cargos is null
            ? NotFound(ApiResponse<object>.Failure("Área activa no encontrada."))
            : Ok(ApiResponse<IReadOnlyList<CargoDto>>.Success(cargos));
    }

    [HttpGet("{areaId:int}/cargos/{cargoId:int}")]
    [ProducesResponseType(typeof(ApiResponse<CargoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCargo(
        int areaId, int cargoId, CancellationToken cancellationToken)
    {
        var cargo = await administration.GetCargoAsync(areaId, cargoId, cancellationToken);
        return cargo is null
            ? NotFound(ApiResponse<object>.Failure("Cargo no encontrado."))
            : Ok(ApiResponse<CargoDto>.Success(cargo));
    }

    [HttpPost("{areaId:int}/cargos")]
    [ProducesResponseType(typeof(ApiResponse<CargoDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateCargo(
        int areaId, [FromBody] CreateCargoRequest request, CancellationToken cancellationToken)
    {
        var cargo = await administration.CreateCargoAsync(ActorId, areaId, request, cancellationToken);
        return CreatedAtAction(nameof(GetCargo),
            new { areaId, cargoId = cargo.Id },
            ApiResponse<CargoDto>.Success(cargo, "Cargo creado."));
    }

    [HttpPut("{areaId:int}/cargos/{cargoId:int}")]
    [ProducesResponseType(typeof(ApiResponse<CargoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateCargo(
        int areaId, int cargoId, [FromBody] UpdateCargoRequest request, CancellationToken cancellationToken)
    {
        var cargo = await administration.UpdateCargoAsync(
            ActorId, areaId, cargoId, request, cancellationToken);
        return cargo is null
            ? NotFound(ApiResponse<object>.Failure("Cargo no encontrado."))
            : Ok(ApiResponse<CargoDto>.Success(cargo, "Cargo actualizado."));
    }

    [HttpDelete("{areaId:int}/cargos/{cargoId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeactivateCargo(
        int areaId, int cargoId, CancellationToken cancellationToken) =>
        await administration.DeactivateCargoAsync(ActorId, areaId, cargoId, cancellationToken)
            ? NoContent()
            : NotFound(ApiResponse<object>.Failure("Cargo no encontrado o ya inactivo."));
}
