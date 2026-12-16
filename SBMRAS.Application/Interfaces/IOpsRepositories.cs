using SBMRAS.Application.Common;
using SBMRAS.Application.DTOs;

namespace SBMRAS.Application.Interfaces;

/// <summary>Row = SQL result row keyed by column name (case-insensitive).</summary>
public interface IFacilityRepository
{
    Task<PagedResult<IDictionary<string, object?>>> SearchMineAsync(int actorUserId, FacilitySearchQuery query, CancellationToken ct = default);
}

public interface IInventoryRepository
{
    Task<IReadOnlyList<IDictionary<string, object?>>> GetResourcesAsync(int actorUserId, int facilityId, CancellationToken ct = default);
    Task<IDictionary<string, object?>?> SubmitResourceUpdateAsync(int actorUserId, int facilityId, ResourceUpdateDto dto, string correlationId, CancellationToken ct = default);
    Task<IReadOnlyList<IDictionary<string, object?>>> GetBloodStockAsync(int actorUserId, int facilityId, CancellationToken ct = default);
    Task<IDictionary<string, object?>?> SubmitBloodStockUpdateAsync(int actorUserId, int facilityId, BloodStockUpdateDto dto, string correlationId, CancellationToken ct = default);
    Task<IReadOnlyList<IDictionary<string, object?>>> ConfirmBloodStockAsync(int actorUserId, int facilityId, IReadOnlyList<int> inventoryIds, string correlationId, CancellationToken ct = default);
}
