namespace SBMRAS.Application.DTOs;

/// <summary>Query of GET facilities → usp_Facility_SearchMine.</summary>
public sealed record FacilitySearchQuery
{
    public string? FacilityType { get; init; }
    public string? Search { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

/// <summary>Response shape Facility (camelCased SQL columns).</summary>
public sealed record FacilityDto(
    int FacilityId, string FacilityCode, string Name, string FacilityType, string? LicenseNo, string AddressLine,
    int AreaId, string? AreaName, string City, string? Pincode, decimal? Latitude, decimal? Longitude, string ContactPhone,
    string? ContactEmail, bool Is24x7, string VerificationStatus, DateTime? VerifiedAt, string? VerificationNotes,
    bool IsActive, decimal? QualityScore, decimal? FreshPercent, int? StaleRecords, DateTime? LastUpdateAt,
    string? RowVersion, DateTime CreatedAt);

public static class FacilityValues
{
    public const string Hospital = "Hospital";
    public const string BloodBank = "BloodBank";
    public static readonly string[] FacilityTypes = [Hospital, BloodBank];
    public static readonly string[] InventoryKinds = ["Blood", "Resource"];
    public const int MaxHistoryTop = 1000;
}
