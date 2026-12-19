using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Extensions.Mcp;
using Microsoft.Extensions.Configuration;
using SBMRAS.API.Authorization;
using SBMRAS.Application.Common;
using SBMRAS.Application.DTOs;
using SBMRAS.Application.Interfaces;

namespace SBMRAS.API.Functions;

/// <summary>
/// MCP tool triggers exposing SBMRAS capabilities to the Microsoft Foundry agent.
/// Uses the existing application services directly without changing HTTP endpoints.
/// </summary>
public sealed class McpFunctions(
    IPublicService publicService,
    IFacilityService facilityService,
    IInventoryService inventoryService,
    IDashboardService dashboardService,
    IAdminService adminService,
    UserContextLoader userContextLoader,
    IConfiguration configuration)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private static string Serialize(object? data) => JsonSerializer.Serialize(data, JsonOptions);

    private Task<CurrentUser> GetDemoActorAsync(CancellationToken ct)
    {
        var configured = configuration["Mcp:DefaultUserId"];
        var userId = int.TryParse(configured, out var parsed) && parsed > 0 ? parsed : 1;
        return userContextLoader.LoadDevUserAsync(userId, ct);
    }

    private static DateTime? ParseDate(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : DateTime.TryParse(value, out var dt) ? dt : null;

    // ------------------------------------------------------------------ Public (Read-only)

    [Function("McpGetPublicLookups")]
    public async Task<string> GetPublicLookups(
        [McpToolTrigger("get_public_lookups", "Gets all SBMRAS reference lookups: areas, blood components, units, resource categories, resource types, ABO groups, Rh factors, urgencies, request statuses, and freshness statuses.")]
        ToolInvocationContext context,
        CancellationToken ct)
        => Serialize(await publicService.GetLookupsAsync(ct));

    [Function("McpGetPublicStats")]
    public async Task<string> GetPublicStats(
        [McpToolTrigger("get_public_stats", "Gets overall SBMRAS summary statistics: verified facilities, hospitals, blood banks, units available, fresh percentage, open requests, fulfilled requests, and last updated timestamp.")]
        ToolInvocationContext context,
        CancellationToken ct)
        => Serialize(await publicService.GetStatsAsync(ct));

    [Function("McpSearchBloodAvailability")]
    public async Task<string> SearchBloodAvailability(
        [McpToolTrigger("search_blood_availability", "Searches live blood stock availability across verified facilities.")]
        ToolInvocationContext context,
        [McpToolProperty("aboGroup", "ABO blood group filter: A, B, AB, or O.", isRequired: false)] string? aboGroup,
        [McpToolProperty("rhFactor", "Rh factor filter: Positive or Negative.", isRequired: false)] string? rhFactor,
        [McpToolProperty("componentId", "Optional blood component ID from get_public_lookups.", isRequired: false)] int? componentId,
        [McpToolProperty("areaId", "Optional area ID from get_public_lookups.", isRequired: false)] int? areaId,
        [McpToolProperty("search", "Free-text search term (facility name, city, area).", isRequired: false)] string? search,
        [McpToolProperty("freshOnly", "If true, returns only fresh records (default true).", isRequired: false)] bool? freshOnly,
        [McpToolProperty("minQuantity", "Optional minimum available units.", isRequired: false)] decimal? minQuantity,
        [McpToolProperty("pageSize", "Number of results to return (default 20, max 100).", isRequired: false)] int? pageSize,
        CancellationToken ct)
        => Serialize(await publicService.SearchBloodAsync(new BloodAvailabilityQuery
        {
            AboGroup = aboGroup,
            RhFactor = rhFactor,
            ComponentId = componentId,
            AreaId = areaId,
            Search = search,
            FreshOnly = freshOnly ?? true,
            MinQuantity = minQuantity,
            Page = 1,
            PageSize = Math.Clamp(pageSize ?? 20, 1, 100),
        }, ct));

    [Function("McpSearchMedicalResources")]
    public async Task<string> SearchMedicalResources(
        [McpToolTrigger("search_medical_resources", "Searches medical resource availability (beds, ventilators, oxygen, ambulances, etc.) across facilities.")]
        ToolInvocationContext context,
        [McpToolProperty("categoryId", "Optional resource category ID from get_public_lookups.", isRequired: false)] int? categoryId,
        [McpToolProperty("resourceTypeId", "Optional resource type ID from get_public_lookups.", isRequired: false)] int? resourceTypeId,
        [McpToolProperty("areaId", "Optional area ID from get_public_lookups.", isRequired: false)] int? areaId,
        [McpToolProperty("search", "Free-text search term (facility name, resource name, city).", isRequired: false)] string? search,
        [McpToolProperty("availableOnly", "If true, only return resources with available quantity.", isRequired: false)] bool? availableOnly,
        [McpToolProperty("freshOnly", "If true, only return fresh records (default true).", isRequired: false)] bool? freshOnly,
        [McpToolProperty("pageSize", "Number of results to return (default 20, max 100).", isRequired: false)] int? pageSize,
        CancellationToken ct)
        => Serialize(await publicService.SearchResourcesAsync(new ResourceAvailabilityQuery
        {
            CategoryId = categoryId,
            ResourceTypeId = resourceTypeId,
            AreaId = areaId,
            Search = search,
            AvailableOnly = availableOnly ?? false,
            FreshOnly = freshOnly ?? true,
            Page = 1,
            PageSize = Math.Clamp(pageSize ?? 20, 1, 100),
        }, ct));

    [Function("McpSearchPublicFacilities")]
    public async Task<string> SearchPublicFacilities(
        [McpToolTrigger("search_public_facilities", "Searches the public directory of verified hospitals and blood banks.")]
        ToolInvocationContext context,
        [McpToolProperty("facilityType", "Filter by facility type: Hospital or BloodBank.", isRequired: false)] string? facilityType,
        [McpToolProperty("areaId", "Optional area ID from get_public_lookups.", isRequired: false)] int? areaId,
        [McpToolProperty("search", "Free-text search by facility name, city, or address.", isRequired: false)] string? search,
        [McpToolProperty("pageSize", "Number of results to return (default 20, max 100).", isRequired: false)] int? pageSize,
        CancellationToken ct)
        => Serialize(await publicService.SearchFacilitiesAsync(new PublicFacilityQuery
        {
            FacilityType = facilityType,
            AreaId = areaId,
            Search = search,
            Page = 1,
            PageSize = Math.Clamp(pageSize ?? 20, 1, 100),
        }, ct));

    // ------------------------------------------------------------------ Facilities & Inventory

    [Function("McpGetFacilities")]
    public async Task<string> GetFacilities(
        [McpToolTrigger("get_facilities", "Lists facilities visible to the operational user.")]
        ToolInvocationContext context,
        [McpToolProperty("facilityType", "Optional filter: Hospital or BloodBank.", isRequired: false)] string? facilityType,
        [McpToolProperty("search", "Optional search term.", isRequired: false)] string? search,
        [McpToolProperty("pageSize", "Number of results (default 20).", isRequired: false)] int? pageSize,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await facilityService.SearchMineAsync(actor, new FacilitySearchQuery
        {
            FacilityType = facilityType,
            Search = search,
            Page = 1,
            PageSize = Math.Clamp(pageSize ?? 20, 1, 100),
        }, ct));
    }

    [Function("McpGetBloodStock")]
    public async Task<string> GetBloodStock(
        [McpToolTrigger("get_blood_stock", "Gets current blood stock records for a specific facility.")]
        ToolInvocationContext context,
        [McpToolProperty("facilityId", "The facility ID.", isRequired: true)] int facilityId,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await inventoryService.GetBloodStockAsync(actor, facilityId, ct));
    }

    [Function("McpSubmitBloodStockUpdate")]
    public async Task<string> SubmitBloodStockUpdate(
        [McpToolTrigger("submit_blood_stock_update", "Submits a blood stock quantity update for a facility.")]
        ToolInvocationContext context,
        [McpToolProperty("facilityId", "The facility ID.", isRequired: true)] int facilityId,
        [McpToolProperty("componentId", "Blood component ID.", isRequired: true)] int componentId,
        [McpToolProperty("aboGroup", "ABO group: A, B, AB, or O.", isRequired: true)] string aboGroup,
        [McpToolProperty("rhFactor", "Rh factor: Positive or Negative.", isRequired: true)] string rhFactor,
        [McpToolProperty("quantity", "Updated quantity in units.", isRequired: true)] decimal quantity,
        [McpToolProperty("reason", "Optional reason for update.", isRequired: false)] string? reason,
        [McpToolProperty("earliestExpiryDate", "Optional ISO earliest expiry date.", isRequired: false)] string? earliestExpiryDate,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await inventoryService.SubmitBloodStockUpdateAsync(actor, facilityId, new BloodStockUpdateDto
        {
            ComponentId = componentId,
            AboGroup = aboGroup,
            RhFactor = rhFactor,
            Quantity = quantity,
            Reason = reason,
            EarliestExpiryDate = ParseDate(earliestExpiryDate),
        }, Guid.NewGuid().ToString("N"), ct));
    }

    [Function("McpConfirmBloodStock")]
    public async Task<string> ConfirmBloodStock(
        [McpToolTrigger("confirm_blood_stock", "Confirms current blood stock inventory records as still accurate for a facility.")]
        ToolInvocationContext context,
        [McpToolProperty("facilityId", "The facility ID.", isRequired: true)] int facilityId,
        [McpToolProperty("inventoryIdsCsv", "Comma-separated inventory IDs to confirm (e.g. '101,102,103').", isRequired: true)] string inventoryIdsCsv,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        var ids = inventoryIdsCsv
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => int.TryParse(s, out var id) ? id : 0)
            .Where(id => id > 0)
            .ToArray();
        return Serialize(await inventoryService.ConfirmBloodStockAsync(actor, facilityId, new BloodStockConfirmDto
        {
            InventoryIds = ids,
        }, Guid.NewGuid().ToString("N"), ct));
    }

    [Function("McpGetResourceInventory")]
    public async Task<string> GetResourceInventory(
        [McpToolTrigger("get_resource_inventory", "Gets current medical resource inventory for a specific facility.")]
        ToolInvocationContext context,
        [McpToolProperty("facilityId", "The facility ID.", isRequired: true)] int facilityId,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await inventoryService.GetResourcesAsync(actor, facilityId, ct));
    }

    [Function("McpSubmitResourceUpdate")]
    public async Task<string> SubmitResourceUpdate(
        [McpToolTrigger("submit_resource_update", "Submits a medical resource inventory update for a facility.")]
        ToolInvocationContext context,
        [McpToolProperty("facilityId", "The facility ID.", isRequired: true)] int facilityId,
        [McpToolProperty("resourceTypeId", "Resource type ID.", isRequired: true)] int resourceTypeId,
        [McpToolProperty("totalQuantity", "Total capacity/quantity.", isRequired: true)] decimal totalQuantity,
        [McpToolProperty("availableQuantity", "Currently available quantity.", isRequired: true)] decimal availableQuantity,
        [McpToolProperty("operationalStatus", "Available, Limited, Unavailable, or Unknown.", isRequired: true)] string operationalStatus,
        [McpToolProperty("notes", "Optional notes.", isRequired: false)] string? notes,
        [McpToolProperty("reason", "Optional reason for update.", isRequired: false)] string? reason,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await inventoryService.SubmitResourceUpdateAsync(actor, facilityId, new ResourceUpdateDto
        {
            ResourceTypeId = resourceTypeId,
            TotalQuantity = totalQuantity,
            AvailableQuantity = availableQuantity,
            OperationalStatus = operationalStatus,
            Notes = notes,
            Reason = reason,
        }, Guid.NewGuid().ToString("N"), ct));
    }

    // ------------------------------------------------------------------ Dashboard Insights

    [Function("McpGetDashboardSummary")]
    public async Task<string> GetDashboardSummary(
        [McpToolTrigger("get_dashboard_summary", "Gets operational dashboard KPI summary.")]
        ToolInvocationContext context,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await dashboardService.GetSummaryAsync(actor, ct));
    }

    [Function("McpGetDashboardCharts")]
    public async Task<string> GetDashboardCharts(
        [McpToolTrigger("get_dashboard_charts", "Gets dashboard chart datasets.")]
        ToolInvocationContext context,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await dashboardService.GetChartsAsync(actor, ct));
    }

    [Function("McpGetDashboardWorklist")]
    public async Task<string> GetDashboardWorklist(
        [McpToolTrigger("get_dashboard_worklist", "Gets the operational dashboard action worklist.")]
        ToolInvocationContext context,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await dashboardService.GetWorklistAsync(actor, ct));
    }

    [Function("McpGetDashboardActivity")]
    public async Task<string> GetDashboardActivity(
        [McpToolTrigger("get_dashboard_activity", "Gets recent system activity for the dashboard.")]
        ToolInvocationContext context,
        [McpToolProperty("top", "Max number of activity entries (default 20).", isRequired: false)] int? top,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await dashboardService.GetActivityAsync(actor, Math.Clamp(top ?? 20, 1, 100), ct));
    }

    // ------------------------------------------------------------------ Administration

    [Function("McpGetUsers")]
    public async Task<string> GetUsers(
        [McpToolTrigger("get_users", "Lists SBMRAS users (admin view).")]
        ToolInvocationContext context,
        [McpToolProperty("search", "Optional search term.", isRequired: false)] string? search,
        [McpToolProperty("roleCode", "Optional role code filter.", isRequired: false)] string? roleCode,
        [McpToolProperty("isActive", "Optional active status filter.", isRequired: false)] bool? isActive,
        [McpToolProperty("pageSize", "Number of results (default 20).", isRequired: false)] int? pageSize,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await adminService.SearchUsersAsync(actor, new AdminUserSearchQuery
        {
            Search = search,
            RoleCode = roleCode,
            IsActive = isActive,
            Page = 1,
            PageSize = Math.Clamp(pageSize ?? 20, 1, 100),
        }, ct));
    }

    [Function("McpGetUser")]
    public async Task<string> GetUser(
        [McpToolTrigger("get_user", "Gets detailed information for a specific SBMRAS user by ID.")]
        ToolInvocationContext context,
        [McpToolProperty("userId", "The user ID.", isRequired: true)] int userId,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await adminService.GetUserAsync(actor, userId, ct));
    }

    [Function("McpGetRoles")]
    public async Task<string> GetRoles(
        [McpToolTrigger("get_roles", "Lists all SBMRAS roles and their assigned permissions.")]
        ToolInvocationContext context,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await adminService.GetRolesAsync(actor, ct));
    }

    [Function("McpGetPermissions")]
    public async Task<string> GetPermissions(
        [McpToolTrigger("get_permissions", "Lists all SBMRAS permission definitions.")]
        ToolInvocationContext context,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await adminService.GetPermissionsAsync(actor, ct));
    }

    [Function("McpGetAdminFacilities")]
    public async Task<string> GetAdminFacilities(
        [McpToolTrigger("get_admin_facilities", "Searches all facilities including pending/rejected/inactive ones (admin view).")]
        ToolInvocationContext context,
        [McpToolProperty("status", "Status: Pending, Verified, Rejected, Suspended, Active, or Inactive.", isRequired: false)] string? status,
        [McpToolProperty("facilityType", "Hospital or BloodBank.", isRequired: false)] string? facilityType,
        [McpToolProperty("search", "Optional search term.", isRequired: false)] string? search,
        [McpToolProperty("pageSize", "Number of results (default 20).", isRequired: false)] int? pageSize,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await adminService.SearchFacilitiesAsync(actor, new AdminFacilitySearchQuery
        {
            Status = status,
            FacilityType = facilityType,
            Search = search,
            Page = 1,
            PageSize = Math.Clamp(pageSize ?? 20, 1, 100),
        }, ct));
    }
}
