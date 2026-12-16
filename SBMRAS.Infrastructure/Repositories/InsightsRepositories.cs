using SBMRAS.Application.Common;
using SBMRAS.Application.Constants;
using SBMRAS.Application.DTOs;
using SBMRAS.Application.Interfaces;

namespace SBMRAS.Infrastructure.Repositories;

public sealed class DashboardRepository(IStoredProcedureExecutor executor) : IDashboardRepository
{
    public Task<IDictionary<string, object?>?> GetSummaryAsync(int actorUserId, CancellationToken ct = default)
        => executor.QuerySingleAsync(StoredProcedures.DashboardGetSummary, actorUserId, cancellationToken: ct);

    public Task<IReadOnlyList<IReadOnlyList<IDictionary<string, object?>>>> GetChartsAsync(int actorUserId, CancellationToken ct = default)
        => executor.QueryMultipleAsync(StoredProcedures.DashboardGetCharts, actorUserId, cancellationToken: ct);

    public Task<IReadOnlyList<IDictionary<string, object?>>> GetWorklistAsync(int actorUserId, CancellationToken ct = default)
        => executor.QueryListAsync(StoredProcedures.DashboardGetWorklist, actorUserId, cancellationToken: ct);

    public Task<IReadOnlyList<IDictionary<string, object?>>> GetActivityAsync(int actorUserId, int top, CancellationToken ct = default)
        => executor.QueryListAsync(StoredProcedures.DashboardGetActivity, actorUserId, new Dictionary<string, object?> { ["Top"] = top }, ct);
}
