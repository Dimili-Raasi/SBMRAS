using System.Globalization;
using System.Text;
using System.Text.Json;
using FluentValidation;
using SBMRAS.Application.Common;
using SBMRAS.Application.Constants;
using SBMRAS.Application.DTOs;
using SBMRAS.Application.Interfaces;
using SBMRAS.Application.Validators;

namespace SBMRAS.Domain.Services;

public sealed class DashboardService(IDashboardRepository repository) : IDashboardService
{
    public async Task<DashboardSummaryDto> GetSummaryAsync(CurrentUser actor, CancellationToken ct = default)
    {
        var r = await repository.GetSummaryAsync(actor.UserId, ct) ?? new Dictionary<string, object?>();
        return new DashboardSummaryDto(SqlRows.Str(r, "Role"), SqlRows.Int(r, "TotalFacilities"), SqlRows.Int(r, "VerifiedFacilities"),
            SqlRows.Dec(SqlRows.Value(r, "BloodUnitsAvailable")) ?? 0, SqlRows.Dec(SqlRows.Value(r, "FreshPercent")) ?? 0,
            SqlRows.Int(r, "StaleRecords"), SqlRows.Int(r, "PendingReviews"), SqlRows.Int(r, "OpenRequests"),
            SqlRows.Int(r, "EmergencyRequests"), SqlRows.Int(r, "FulfilledRequests"), SqlRows.Int(r, "MyOpenRequests"),
            SqlRows.Int(r, "OpenIssues"), SqlRows.Dec(SqlRows.Value(r, "AvgQualityScore")), SqlRows.Int(r, "PendingFacilityVerifications"));
    }

    public async Task<DashboardChartsDto> GetChartsAsync(CurrentUser actor, CancellationToken ct = default)
    {
        var sets = await repository.GetChartsAsync(actor.UserId, ct);
        IReadOnlyList<object> Rows(int index) => SqlRows.Set(sets, index).Select(CamelRow).Cast<object>().ToArray();
        return new DashboardChartsDto(Rows(0), Rows(1), Rows(2), Rows(3), Rows(4), Rows(5));
    }

    public async Task<IReadOnlyList<DashboardWorklistItemDto>> GetWorklistAsync(CurrentUser actor, CancellationToken ct = default)
        => (await repository.GetWorklistAsync(actor.UserId, ct)).Select(r => new DashboardWorklistItemDto(
            SqlRows.Str(r, "Type"), SqlRows.Str(r, "ReferenceNo"), SqlRows.Str(r, "Title"), SqlRows.Str(r, "Status"),
            NullableText(r, "Priority"), Date(r, "DueAt"), NullableText(r, "Route"))).ToArray();

    public async Task<IReadOnlyList<DashboardActivityDto>> GetActivityAsync(CurrentUser actor, int top, CancellationToken ct = default)
    {
        if (top < 1 || top > DashboardValues.MaxActivityTop) throw AppException.BadRequest($"top must be between 1 and {DashboardValues.MaxActivityTop}.");
        return (await repository.GetActivityAsync(actor.UserId, top, ct)).Select(r => new DashboardActivityDto(
            SqlRows.ToInt(SqlRows.Value(r, "AuditId")) ?? 0, SqlRows.Str(r, "EntityType"), SqlRows.Str(r, "EntityId"),
            NullableText(r, "ReferenceNo"), SqlRows.Str(r, "Action"), SqlRows.Str(r, "Description"),
            NullableText(r, "UserName"), Date(r, "CreatedAt") ?? default)).ToArray();
    }

    private static Dictionary<string, object?> CamelRow(IDictionary<string, object?> row)
        => row.ToDictionary(p => JsonNamingPolicy.CamelCase.ConvertName(p.Key), p => p.Value);
    private static string? NullableText(IDictionary<string, object?> row, string key)
        => SqlRows.Value(row, key) is null or DBNull ? null : SqlRows.Str(row, key);
    private static DateTime? Date(IDictionary<string, object?> row, string key) => SqlRows.Value(row, key) switch
    {
        DateTime value => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        DateTimeOffset value => value.UtcDateTime,
        _ => null,
    };
}
