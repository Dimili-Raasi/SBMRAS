using SBMRAS.Application.Common;
using SBMRAS.Application.Constants;
using SBMRAS.Application.Interfaces;

namespace SBMRAS.Infrastructure.Repositories;

/// <summary>Administration repository: thin wrappers over the stored procedures in 11_StoredProcedures_Admin.sql.</summary>
public sealed class AdminRepository(IStoredProcedureExecutor executor, IRequestContext requestContext) : IAdminRepository
{
    // ------------------------------------------------------------ Users

    public async Task<PagedResult<IDictionary<string, object?>>> SearchUsersAsync(int actorUserId, string? search, string? roleCode, bool? isActive,
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var result = await executor.InvokeAsync(StoredProcedures.AdminSearchUsers, actorUserId, new Dictionary<string, object?>
        {
            ["Search"] = search,
            ["RoleCode"] = roleCode,
            ["IsActive"] = isActive,
        }, ResultShape.Paged, page, pageSize, cancellationToken);
        return SqlRows.AsPaged(result, page, pageSize);
    }

    public Task<IReadOnlyList<IReadOnlyList<IDictionary<string, object?>>>> GetUserAsync(int actorUserId, int userId, CancellationToken cancellationToken = default)
        => MultipleAsync(StoredProcedures.AdminGetUser, actorUserId, new() { ["UserId"] = userId }, cancellationToken);

    public Task<IReadOnlyList<IReadOnlyList<IDictionary<string, object?>>>> CreateUserAsync(int actorUserId, AdminUserSaveArgs args, CancellationToken cancellationToken = default)
        => MultipleAsync(StoredProcedures.AdminCreateUser, actorUserId, UserArgs(args), cancellationToken);

    public Task<IReadOnlyList<IReadOnlyList<IDictionary<string, object?>>>> UpdateUserAsync(int actorUserId, int userId, AdminUserSaveArgs args, CancellationToken cancellationToken = default)
    {
        var arguments = UserArgs(args);
        arguments["UserId"] = userId;
        return MultipleAsync(StoredProcedures.AdminUpdateUser, actorUserId, arguments, cancellationToken);
    }

    public Task<IReadOnlyList<IReadOnlyList<IDictionary<string, object?>>>> SetUserStatusAsync(int actorUserId, int userId, bool isActive, CancellationToken cancellationToken = default)
        => MultipleAsync(StoredProcedures.AdminSetUserStatus, actorUserId, new() { ["UserId"] = userId, ["IsActive"] = isActive }, cancellationToken);

    public Task<IReadOnlyList<IReadOnlyList<IDictionary<string, object?>>>> SetUserFacilitiesAsync(int actorUserId, int userId, string assignmentsJson, CancellationToken cancellationToken = default)
        => MultipleAsync(StoredProcedures.AdminSetUserFacilities, actorUserId, new() { ["UserId"] = userId, ["AssignmentsJson"] = assignmentsJson }, cancellationToken);

    // ------------------------------------------------------------ Roles & permissions

    public Task<IReadOnlyList<IDictionary<string, object?>>> GetRolesAsync(int actorUserId, CancellationToken cancellationToken = default)
        => ListAsync(StoredProcedures.AdminGetRoles, actorUserId, new() { ["RoleId"] = null }, cancellationToken);

    public Task<IReadOnlyList<IDictionary<string, object?>>> GetPermissionsAsync(int actorUserId, CancellationToken cancellationToken = default)
        => ListAsync(StoredProcedures.AdminGetPermissions, actorUserId, new(), cancellationToken);

    public Task<IReadOnlyList<IDictionary<string, object?>>> UpdateRolePermissionsAsync(int actorUserId, int roleId, string permissionCodesCsv, CancellationToken cancellationToken = default)
        => ListAsync(StoredProcedures.AdminUpdateRolePermissions, actorUserId,
            new() { ["RoleId"] = roleId, ["PermissionCodes"] = permissionCodesCsv }, cancellationToken);

    // ------------------------------------------------------------ Facility registry & verification

    public async Task<PagedResult<IDictionary<string, object?>>> SearchFacilitiesAsync(int actorUserId, string? status, string? facilityType, string? search,
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var result = await executor.InvokeAsync(StoredProcedures.FacilityAdminSearch, actorUserId, new Dictionary<string, object?>
        {
            ["Status"] = status,
            ["FacilityType"] = facilityType,
            ["Search"] = search,
        }, ResultShape.Paged, page, pageSize, cancellationToken);
        return SqlRows.AsPaged(result, page, pageSize);
    }

    // ------------------------------------------------------------ helpers

    private static Dictionary<string, object?> UserArgs(AdminUserSaveArgs args) => new()
    {
        ["DisplayName"] = args.DisplayName,
        ["GivenName"] = args.GivenName,
        ["FamilyName"] = args.FamilyName,
        ["Email"] = args.Email,
        ["Phone"] = args.Phone,
        ["OrganizationName"] = args.OrganizationName,
        ["AreaId"] = args.AreaId,
        ["RoleCodes"] = args.RoleCodes,
        ["IsActive"] = args.IsActive,
    };

    private Dictionary<string, object?> WithCorrelation(Dictionary<string, object?> arguments)
    {
        arguments["CorrelationId"] = requestContext.CorrelationId;
        return arguments;
    }

    private async Task<IReadOnlyList<IReadOnlyList<IDictionary<string, object?>>>> MultipleAsync(string procedure, int actorUserId,
        Dictionary<string, object?> arguments, CancellationToken cancellationToken)
        => SqlRows.AsSets(await executor.InvokeAsync(procedure, actorUserId, WithCorrelation(arguments), ResultShape.Multiple,
            cancellationToken: cancellationToken));

    private async Task<IReadOnlyList<IDictionary<string, object?>>> ListAsync(string procedure, int actorUserId,
        Dictionary<string, object?> arguments, CancellationToken cancellationToken)
        => SqlRows.AsRows(await executor.InvokeAsync(procedure, actorUserId, WithCorrelation(arguments), ResultShape.List,
            cancellationToken: cancellationToken));
}
