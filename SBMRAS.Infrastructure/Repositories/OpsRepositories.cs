using SBMRAS.Application.Common;
using SBMRAS.Application.Constants;
using SBMRAS.Application.DTOs;
using SBMRAS.Application.Interfaces;

namespace SBMRAS.Infrastructure.Repositories;

public sealed class FacilityRepository(IStoredProcedureExecutor executor) : IFacilityRepository
{
    public Task<PagedResult<IDictionary<string, object?>>> SearchMineAsync(int actorUserId, FacilitySearchQuery query, CancellationToken ct = default)
        => executor.QueryPagedAsync(StoredProcedures.FacilitySearchMine, actorUserId,
            new Dictionary<string, object?> { ["FacilityType"] = query.FacilityType, ["Search"] = query.Search }, query.Page, query.PageSize, ct);

}

public sealed class InventoryRepository(IStoredProcedureExecutor executor) : IInventoryRepository
{
    public Task<IReadOnlyList<IDictionary<string, object?>>> GetResourcesAsync(int actorUserId, int facilityId, CancellationToken ct = default)
        => executor.QueryListAsync(StoredProcedures.ResourceGetByFacility, actorUserId, new Dictionary<string, object?> { ["FacilityId"] = facilityId }, ct);

    public Task<IDictionary<string, object?>?> SubmitResourceUpdateAsync(int actorUserId, int facilityId, ResourceUpdateDto dto,
        string correlationId, CancellationToken ct = default)
        => executor.QuerySingleAsync(StoredProcedures.ResourceSubmitUpdate, actorUserId, new Dictionary<string, object?>
        {
            ["FacilityId"] = facilityId, ["ResourceTypeId"] = dto.ResourceTypeId, ["TotalQuantity"] = dto.TotalQuantity,
            ["AvailableQuantity"] = dto.AvailableQuantity, ["OperationalStatus"] = dto.OperationalStatus, ["ValidUntil"] = dto.ValidUntil,
            ["Notes"] = dto.Notes, ["Reason"] = dto.Reason, ["RowVersion"] = RowVersion.FromBase64(dto.RowVersion), ["CorrelationId"] = correlationId,
        }, ct);

    public Task<IReadOnlyList<IDictionary<string, object?>>> GetBloodStockAsync(int actorUserId, int facilityId, CancellationToken ct = default)
        => executor.QueryListAsync(StoredProcedures.BloodStockGetByFacility, actorUserId, new Dictionary<string, object?> { ["FacilityId"] = facilityId }, ct);

    public Task<IDictionary<string, object?>?> SubmitBloodStockUpdateAsync(int actorUserId, int facilityId, BloodStockUpdateDto dto,
        string correlationId, CancellationToken ct = default)
        => executor.QuerySingleAsync(StoredProcedures.BloodStockSubmitUpdate, actorUserId, new Dictionary<string, object?>
        {
            ["FacilityId"] = facilityId, ["ComponentId"] = dto.ComponentId, ["AboGroup"] = dto.AboGroup, ["RhFactor"] = dto.RhFactor,
            ["Quantity"] = dto.Quantity, ["EarliestExpiryDate"] = dto.EarliestExpiryDate, ["ValidUntil"] = dto.ValidUntil,
            ["Reason"] = dto.Reason, ["RowVersion"] = RowVersion.FromBase64(dto.RowVersion), ["CorrelationId"] = correlationId,
        }, ct);

    public Task<IReadOnlyList<IDictionary<string, object?>>> ConfirmBloodStockAsync(int actorUserId, int facilityId,
        IReadOnlyList<int> inventoryIds, string correlationId, CancellationToken ct = default)
        => executor.QueryListAsync(StoredProcedures.BloodStockConfirmCurrent, actorUserId, new Dictionary<string, object?>
        {
            ["FacilityId"] = facilityId, ["InventoryIds"] = string.Join(',', inventoryIds), ["CorrelationId"] = correlationId,
        }, ct);
}
