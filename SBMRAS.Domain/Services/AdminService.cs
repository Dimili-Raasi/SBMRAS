using System.Globalization;
using System.Text.Json;
using FluentValidation;
using SBMRAS.Application.Common;
using SBMRAS.Application.DTOs;
using SBMRAS.Application.Interfaces;
using SBMRAS.Application.Validators;

namespace SBMRAS.Domain.Services;

/// <summary>Administration orchestration: validates requests, shapes SP arguments (CSV/JSON) and maps result sets (contract §6 Admin).</summary>
public sealed class AdminService(IAdminRepository repository) : IAdminService
{
    private static readonly JsonSerializerOptions CamelCase = new(JsonSerializerDefaults.Web);

    private static readonly AdminUserSearchQueryValidator UserSearchValidator = new();
    private static readonly UserSaveValidator UserSaveValidator = new();
    private static readonly UserStatusValidator UserStatusValidator = new();
    private static readonly UserFacilitiesValidator UserFacilitiesValidator = new();
    private static readonly RolePermissionsValidator RolePermissionsValidator = new();
    private static readonly AdminFacilitySearchQueryValidator FacilitySearchValidator = new();

    // ------------------------------------------------------------ Users

    public async Task<PagedResult<AdminUserDto>> SearchUsersAsync(CurrentUser actor, AdminUserSearchQuery query, CancellationToken cancellationToken = default)
    {
        Validate(UserSearchValidator, query);
        var paged = await repository.SearchUsersAsync(actor.UserId, Trim(query.Search), Trim(query.RoleCode), query.IsActive,
            query.Page, query.PageSize, cancellationToken);
        return new PagedResult<AdminUserDto>(paged.Items.Select(r => MapUser(r, [], [])).ToArray(), paged.TotalCount, paged.Page, paged.PageSize);
    }

    public async Task<AdminUserDto> GetUserAsync(CurrentUser actor, int userId, CancellationToken cancellationToken = default)
        => MapUserSets(await repository.GetUserAsync(actor.UserId, RequireId(userId, "User"), cancellationToken));

    public async Task<AdminUserDto> CreateUserAsync(CurrentUser actor, UserSaveDto body, CancellationToken cancellationToken = default)
    {
        Validate(UserSaveValidator, body);
        return MapUserSets(await repository.CreateUserAsync(actor.UserId, ToUserArgs(body), cancellationToken));
    }

    public async Task<AdminUserDto> UpdateUserAsync(CurrentUser actor, int userId, UserSaveDto body, CancellationToken cancellationToken = default)
    {
        RequireId(userId, "User");
        Validate(UserSaveValidator, body);
        return MapUserSets(await repository.UpdateUserAsync(actor.UserId, userId, ToUserArgs(body), cancellationToken));
    }

    public async Task<AdminUserDto> SetUserStatusAsync(CurrentUser actor, int userId, UserStatusDto body, CancellationToken cancellationToken = default)
    {
        RequireId(userId, "User");
        Validate(UserStatusValidator, body);
        return MapUserSets(await repository.SetUserStatusAsync(actor.UserId, userId, body.IsActive!.Value, cancellationToken));
    }

    public async Task<AdminUserDto> SetUserFacilitiesAsync(CurrentUser actor, int userId, UserFacilitiesDto body, CancellationToken cancellationToken = default)
    {
        RequireId(userId, "User");
        Validate(UserFacilitiesValidator, body);
        var json = JsonSerializer.Serialize(
            (body.Assignments ?? []).Select(a => new { facilityId = a.FacilityId, assignmentRole = a.AssignmentRole.Trim() }), CamelCase);
        return MapUserSets(await repository.SetUserFacilitiesAsync(actor.UserId, userId, json, cancellationToken));
    }

    // ------------------------------------------------------------ Roles & permissions

    public async Task<IReadOnlyList<AdminRoleDto>> GetRolesAsync(CurrentUser actor, CancellationToken cancellationToken = default)
        => (await repository.GetRolesAsync(actor.UserId, cancellationToken)).Select(MapRole).ToArray();

    public async Task<IReadOnlyList<AdminPermissionDto>> GetPermissionsAsync(CurrentUser actor, CancellationToken cancellationToken = default)
        => (await repository.GetPermissionsAsync(actor.UserId, cancellationToken))
            .Select(r => new AdminPermissionDto(SqlRows.Int(r, "PermissionId"), SqlRows.Str(r, "PermissionCode"), SqlRows.Str(r, "PermissionName"),
                NullableStr(r, "Module"), NullableStr(r, "Description")))
            .ToArray();

    public async Task<AdminRoleDto> UpdateRolePermissionsAsync(CurrentUser actor, int roleId, RolePermissionsDto body, CancellationToken cancellationToken = default)
    {
        RequireId(roleId, "Role");
        Validate(RolePermissionsValidator, body);
        var csv = string.Join(',', (body.PermissionCodes ?? []).Select(c => c.Trim()).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase));
        var rows = await repository.UpdateRolePermissionsAsync(actor.UserId, roleId, csv, cancellationToken);
        return rows.Count > 0 ? MapRole(rows[0]) : throw AppException.NotFound("Role not found.");
    }

    // ------------------------------------------------------------ Facility registry & verification

    public Task<PagedResult<IDictionary<string, object?>>> SearchFacilitiesAsync(CurrentUser actor, AdminFacilitySearchQuery query, CancellationToken cancellationToken = default)
    {
        Validate(FacilitySearchValidator, query);
        return repository.SearchFacilitiesAsync(actor.UserId, Trim(query.Status), Trim(query.FacilityType), Trim(query.Search),
            query.Page, query.PageSize, cancellationToken);
    }

    // ------------------------------------------------------------ mapping helpers

    private static AdminUserDto MapUserSets(IReadOnlyList<IReadOnlyList<IDictionary<string, object?>>> sets)
    {
        var user = SqlRows.Set(sets, 0).FirstOrDefault() ?? throw AppException.NotFound("User not found.");
        return MapUser(user, SqlRows.Set(sets, 1), SqlRows.Set(sets, 2));
    }

    private static AdminUserDto MapUser(IDictionary<string, object?> row, IReadOnlyList<IDictionary<string, object?>> roleSources,
        IReadOnlyList<IDictionary<string, object?>> facilities) => new()
    {
        UserId = SqlRows.Int(row, "UserId"),
        DisplayName = SqlRows.Str(row, "DisplayName"),
        GivenName = NullableStr(row, "GivenName"),
        FamilyName = NullableStr(row, "FamilyName"),
        Email = NullableStr(row, "Email"),
        Phone = NullableStr(row, "Phone"),
        OrganizationName = NullableStr(row, "OrganizationName"),
        AreaId = SqlRows.ToInt(SqlRows.Value(row, "AreaId")),
        AreaName = NullableStr(row, "AreaName"),
        RoleCodes = SplitCsv(SqlRows.Value(row, "RoleCodes")),
        RoleNames = SplitCsv(SqlRows.Value(row, "RoleNames")),
        RoleSources = roleSources.Select(r => new UserRoleSourceDto(SqlRows.Str(r, "RoleCode"), SqlRows.Str(r, "Source"))).ToArray(),
        IsActive = Bool(row, "IsActive"),
        IsSelfRegistered = Bool(row, "IsSelfRegistered"),
        EntraLinked = Bool(row, "EntraLinked"),
        LastLoginAt = Date(row, "LastLoginAt"),
        CreatedAt = Date(row, "CreatedAt"),
        FacilityCount = SqlRows.ToInt(SqlRows.Value(row, "FacilityCount")) ?? (facilities.Count > 0 ? facilities.Count : null),
        Facilities = facilities.Select(f => new UserFacilityDto(SqlRows.Int(f, "FacilityId"), NullableStr(f, "FacilityCode"),
            SqlRows.Str(f, "Name"), SqlRows.Str(f, "FacilityType"), SqlRows.Str(f, "AssignmentRole"))).ToArray(),
    };

    private static AdminRoleDto MapRole(IDictionary<string, object?> r) => new(
        SqlRows.Int(r, "RoleId"), SqlRows.Str(r, "RoleCode"), SqlRows.Str(r, "RoleName"), NullableStr(r, "Description"),
        NullableStr(r, "EntraAppRole"), NullableStr(r, "EntraGroupName"), Bool(r, "IsSystem"), Bool(r, "IsActive"),
        SqlRows.Int(r, "UserCount"), SplitCsv(SqlRows.Value(r, "PermissionCodes")));

    private static AdminUserSaveArgs ToUserArgs(UserSaveDto body) => new(
        body.DisplayName.Trim(), Trim(body.GivenName), Trim(body.FamilyName), body.Email.Trim(), Trim(body.Phone), Trim(body.OrganizationName),
        body.AreaId is > 0 ? body.AreaId : null,
        string.Join(',', (body.RoleCodes ?? []).Select(c => c.Trim()).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)),
        body.IsActive);

    private static void Validate<T>(IValidator<T> validator, T? instance)
    {
        if (instance is null)
            throw AppException.Validation("Request body is required.");
        var result = validator.Validate(instance);
        if (!result.IsValid)
            throw AppException.Validation("Validation failed.", result.Errors.Select(e => e.ErrorMessage).Distinct());
    }

    private static int RequireId(int id, string entity)
        => id > 0 ? id : throw AppException.NotFound($"{entity} not found.");

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? NullableStr(IDictionary<string, object?> row, string key)
        => SqlRows.Value(row, key) is { } v and not DBNull ? Convert.ToString(v, CultureInfo.InvariantCulture) : null;

    private static bool Bool(IDictionary<string, object?> row, string key) => SqlRows.Value(row, key) switch
    {
        bool b => b,
        null or DBNull => false,
        string s => s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1",
        var v => SqlRows.IsNumeric(v) && Convert.ToDecimal(v, CultureInfo.InvariantCulture) != 0,
    };

    private static DateTime? Date(IDictionary<string, object?> row, string key) => SqlRows.Value(row, key) switch
    {
        DateTime d => DateTime.SpecifyKind(d, DateTimeKind.Utc),
        DateTimeOffset o => o.UtcDateTime,
        _ => null,
    };

    private static IReadOnlyList<string> SplitCsv(object? value)
        => value is string csv && csv.Length > 0
            ? csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];
}
