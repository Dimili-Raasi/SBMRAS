using SBMRAS.Application.Common;
using SBMRAS.Application.DTOs;

namespace SBMRAS.Application.Interfaces;

public interface IFacilityService
{
    Task<PagedResult<IDictionary<string, object?>>> SearchMineAsync(CurrentUser actor, FacilitySearchQuery query, CancellationToken ct = default);
}

public interface IInventoryService
{
    Task<IReadOnlyList<IDictionary<string, object?>>> GetResourcesAsync(CurrentUser actor, int facilityId, CancellationToken ct = default);
    Task<IDictionary<string, object?>> SubmitResourceUpdateAsync(CurrentUser actor, int facilityId, ResourceUpdateDto body, string correlationId, CancellationToken ct = default);
    Task<IReadOnlyList<IDictionary<string, object?>>> GetBloodStockAsync(CurrentUser actor, int facilityId, CancellationToken ct = default);
    Task<IDictionary<string, object?>> SubmitBloodStockUpdateAsync(CurrentUser actor, int facilityId, BloodStockUpdateDto body, string correlationId, CancellationToken ct = default);
    Task<IReadOnlyList<IDictionary<string, object?>>> ConfirmBloodStockAsync(CurrentUser actor, int facilityId, BloodStockConfirmDto body, string correlationId, CancellationToken ct = default);
}
