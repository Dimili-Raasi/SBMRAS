using System.Text.Json;
using SBMRAS.Application.Common;
using SBMRAS.Application.DTOs;

namespace SBMRAS.Application.Interfaces;

/// <summary>Administration use cases (contract §6 Admin). Implemented in SBMRAS.Domain.</summary>
public interface IAdminService
{
    Task<PagedResult<AdminUserDto>> SearchUsersAsync(CurrentUser actor, AdminUserSearchQuery query, CancellationToken cancellationToken = default);
    Task<AdminUserDto> GetUserAsync(CurrentUser actor, int userId, CancellationToken cancellationToken = default);
    Task<AdminUserDto> CreateUserAsync(CurrentUser actor, UserSaveDto body, CancellationToken cancellationToken = default);
    Task<AdminUserDto> UpdateUserAsync(CurrentUser actor, int userId, UserSaveDto body, CancellationToken cancellationToken = default);
    Task<AdminUserDto> SetUserStatusAsync(CurrentUser actor, int userId, UserStatusDto body, CancellationToken cancellationToken = default);
    Task<AdminUserDto> SetUserFacilitiesAsync(CurrentUser actor, int userId, UserFacilitiesDto body, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminRoleDto>> GetRolesAsync(CurrentUser actor, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AdminPermissionDto>> GetPermissionsAsync(CurrentUser actor, CancellationToken cancellationToken = default);
    Task<AdminRoleDto> UpdateRolePermissionsAsync(CurrentUser actor, int roleId, RolePermissionsDto body, CancellationToken cancellationToken = default);

    Task<PagedResult<IDictionary<string, object?>>> SearchFacilitiesAsync(CurrentUser actor, AdminFacilitySearchQuery query, CancellationToken cancellationToken = default);
}
