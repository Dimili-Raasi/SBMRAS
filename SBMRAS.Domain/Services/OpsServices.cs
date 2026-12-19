using System.Text.Json;
using FluentValidation;
using SBMRAS.Application.Common;
using SBMRAS.Application.DTOs;
using SBMRAS.Application.Interfaces;
using SBMRAS.Application.Validators;

namespace SBMRAS.Domain.Services;

public sealed class FacilityService(IFacilityRepository repository) : IFacilityService
{
    private static readonly FacilitySearchQueryValidator SearchValidator = new();

    public async Task<PagedResult<IDictionary<string, object?>>> SearchMineAsync(CurrentUser actor, FacilitySearchQuery query, CancellationToken ct = default)
    {
        Validate(SearchValidator, query);
        return CamelPage(await repository.SearchMineAsync(actor.UserId, query with { Search = Trim(query.Search), FacilityType = Trim(query.FacilityType) }, ct));
    }

    internal static void Validate<T>(IValidator<T> validator, T body)
    {
        if (body is null) throw AppException.BadRequest("Request body is required.");
        var result = validator.Validate(body);
        if (!result.IsValid) throw AppException.Validation("Validation failed.", result.Errors.Select(e => e.ErrorMessage).Distinct());
    }

    internal static int RequireId(int id, string entity)
        => id > 0 ? id : throw AppException.BadRequest($"{entity} id is invalid.");

    internal static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    internal static Dictionary<string, object?> CamelRow(IDictionary<string, object?> row)
        => row.ToDictionary(p => JsonNamingPolicy.CamelCase.ConvertName(p.Key), p => p.Value);

    internal static PagedResult<IDictionary<string, object?>> CamelPage(PagedResult<IDictionary<string, object?>> result)
        => new(result.Items.Select(CamelRow).ToArray(), result.TotalCount, result.Page, result.PageSize);
}

public sealed class InventoryService(IInventoryRepository repository) : IInventoryService
{
    private static readonly ResourceUpdateValidator ResourceValidator = new();
    private static readonly BloodStockUpdateValidator BloodValidator = new();
    private static readonly BloodStockConfirmValidator ConfirmValidator = new();

    public async Task<IReadOnlyList<IDictionary<string, object?>>> GetResourcesAsync(CurrentUser actor, int facilityId, CancellationToken ct = default)
        => (await repository.GetResourcesAsync(actor.UserId, FacilityService.RequireId(facilityId, "Facility"), ct))
            .Select(FacilityService.CamelRow).ToArray();

    public async Task<IDictionary<string, object?>> SubmitResourceUpdateAsync(CurrentUser actor, int facilityId, ResourceUpdateDto body,
        string correlationId, CancellationToken ct = default)
    {
        FacilityService.RequireId(facilityId, "Facility");
        FacilityService.Validate(ResourceValidator, body);
        var normalized = body with
        {
            OperationalStatus = body.OperationalStatus.Trim(), Notes = FacilityService.Trim(body.Notes), Reason = FacilityService.Trim(body.Reason),
        };
        return Required(await repository.SubmitResourceUpdateAsync(actor.UserId, facilityId, normalized, correlationId, ct), "Resource update");
    }

    public async Task<IReadOnlyList<IDictionary<string, object?>>> GetBloodStockAsync(CurrentUser actor, int facilityId, CancellationToken ct = default)
        => (await repository.GetBloodStockAsync(actor.UserId, FacilityService.RequireId(facilityId, "Facility"), ct))
            .Select(FacilityService.CamelRow).ToArray();

    public async Task<IDictionary<string, object?>> SubmitBloodStockUpdateAsync(CurrentUser actor, int facilityId, BloodStockUpdateDto body,
        string correlationId, CancellationToken ct = default)
    {
        FacilityService.RequireId(facilityId, "Facility");
        FacilityService.Validate(BloodValidator, body);
        var normalized = body with
        {
            AboGroup = body.AboGroup.Trim(), RhFactor = body.RhFactor.Trim(), Reason = FacilityService.Trim(body.Reason),
        };
        return Required(await repository.SubmitBloodStockUpdateAsync(actor.UserId, facilityId, normalized, correlationId, ct), "Blood stock update");
    }

    public async Task<IReadOnlyList<IDictionary<string, object?>>> ConfirmBloodStockAsync(CurrentUser actor, int facilityId,
        BloodStockConfirmDto body, string correlationId, CancellationToken ct = default)
    {
        FacilityService.RequireId(facilityId, "Facility");
        FacilityService.Validate(ConfirmValidator, body);
        var ids = body.InventoryIds.Distinct().ToArray();
        if (ids.Length != body.InventoryIds.Count) throw AppException.BadRequest("Inventory ids must be unique.");
        return (await repository.ConfirmBloodStockAsync(actor.UserId, facilityId, ids, correlationId, ct))
            .Select(FacilityService.CamelRow).ToArray();
    }

    private static IDictionary<string, object?> Required(IDictionary<string, object?>? row, string entity)
        => row is null ? throw AppException.NotFound($"{entity} was not found.") : FacilityService.CamelRow(row);
}
