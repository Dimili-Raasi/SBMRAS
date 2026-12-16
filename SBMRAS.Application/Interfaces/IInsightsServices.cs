using SBMRAS.Application.Common;
using SBMRAS.Application.DTOs;

namespace SBMRAS.Application.Interfaces;

public interface IDashboardRepository
{
    Task<IDictionary<string, object?>?> GetSummaryAsync(int actorUserId, CancellationToken ct = default);
    Task<IReadOnlyList<IReadOnlyList<IDictionary<string, object?>>>> GetChartsAsync(int actorUserId, CancellationToken ct = default);
    Task<IReadOnlyList<IDictionary<string, object?>>> GetWorklistAsync(int actorUserId, CancellationToken ct = default);
    Task<IReadOnlyList<IDictionary<string, object?>>> GetActivityAsync(int actorUserId, int top, CancellationToken ct = default);
}

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(CurrentUser actor, CancellationToken ct = default);
    Task<DashboardChartsDto> GetChartsAsync(CurrentUser actor, CancellationToken ct = default);
    Task<IReadOnlyList<DashboardWorklistItemDto>> GetWorklistAsync(CurrentUser actor, CancellationToken ct = default);
    Task<IReadOnlyList<DashboardActivityDto>> GetActivityAsync(CurrentUser actor, int top, CancellationToken ct = default);
}
