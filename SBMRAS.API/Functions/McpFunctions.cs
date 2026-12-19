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
    IRequestsService requestsService,
    INotificationsService notificationsService,
    IFacilityService facilityService,
    IInventoryService inventoryService,
    IInventoryChangeService inventoryChangeService,
    IImportService importService,
    IDataQualityService dataQualityService,
    IDashboardService dashboardService,
    IReportService reportService,
    IAuditService auditService,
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

    // ------------------------------------------------------------------ Blood Requests & Matching

    [Function("McpSearchBloodRequests")]
    public async Task<string> SearchBloodRequests(
        [McpToolTrigger("search_blood_requests", "Searches blood requests across the system (or scoped to mine/all).")]
        ToolInvocationContext context,
        [McpToolProperty("scope", "Scope: 'all' or 'mine' (default 'all').", isRequired: false)] string? scope,
        [McpToolProperty("status", "Status filter: Submitted, UnderReview, Matched, Contacted, Fulfilled, UnableToFulfil, Closed, Cancelled.", isRequired: false)] string? status,
        [McpToolProperty("urgency", "Urgency filter: Routine, Urgent, or Emergency.", isRequired: false)] string? urgency,
        [McpToolProperty("aboGroup", "ABO group filter: A, B, AB, or O.", isRequired: false)] string? aboGroup,
        [McpToolProperty("areaId", "Optional area ID.", isRequired: false)] int? areaId,
        [McpToolProperty("search", "Free-text search term.", isRequired: false)] string? search,
        [McpToolProperty("pageSize", "Number of results (default 20, max 100).", isRequired: false)] int? pageSize,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await requestsService.SearchAsync(actor, new BloodRequestSearchQuery
        {
            Scope = scope ?? "all",
            Status = status,
            Urgency = urgency,
            AboGroup = aboGroup,
            AreaId = areaId,
            Search = search,
            Page = 1,
            PageSize = Math.Clamp(pageSize ?? 20, 1, 100),
        }, ct));
    }

    [Function("McpGetBloodRequest")]
    public async Task<string> GetBloodRequest(
        [McpToolTrigger("get_blood_request", "Gets full details, history, and allowed transitions for a single blood request.")]
        ToolInvocationContext context,
        [McpToolProperty("requestId", "The blood request ID.", isRequired: true)] int requestId,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await requestsService.GetAsync(actor, requestId, ct));
    }

    [Function("McpGetRequestMatches")]
    public async Task<string> GetRequestMatches(
        [McpToolTrigger("get_request_matches", "Finds matching available blood stock facilities for a specific blood request.")]
        ToolInvocationContext context,
        [McpToolProperty("requestId", "The blood request ID.", isRequired: true)] int requestId,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await requestsService.GetMatchesAsync(actor, requestId, ct));
    }

    [Function("McpCreateBloodRequest")]
    public async Task<string> CreateBloodRequest(
        [McpToolTrigger("create_blood_request", "Creates a new blood request. Always confirm key details with the user before calling.")]
        ToolInvocationContext context,
        [McpToolProperty("aboGroup", "ABO group: A, B, AB, or O.", isRequired: true)] string aboGroup,
        [McpToolProperty("rhFactor", "Rh factor: Positive or Negative.", isRequired: true)] string rhFactor,
        [McpToolProperty("componentId", "Component ID from get_public_lookups.", isRequired: true)] int componentId,
        [McpToolProperty("quantityRequested", "Units requested.", isRequired: true)] decimal quantityRequested,
        [McpToolProperty("unitId", "Unit ID from get_public_lookups.", isRequired: true)] int unitId,
        [McpToolProperty("urgency", "Routine, Urgent, or Emergency.", isRequired: true)] string urgency,
        [McpToolProperty("neededBy", "ISO date/time when blood is needed (e.g. 2026-12-20T18:00:00Z).", isRequired: true)] string neededBy,
        [McpToolProperty("areaId", "Area ID from get_public_lookups.", isRequired: true)] int areaId,
        [McpToolProperty("hospitalName", "Hospital name.", isRequired: true)] string hospitalName,
        [McpToolProperty("contactName", "Contact person name.", isRequired: true)] string contactName,
        [McpToolProperty("contactPhone", "Contact phone number.", isRequired: true)] string contactPhone,
        [McpToolProperty("patientReference", "Optional patient reference code.", isRequired: false)] string? patientReference,
        [McpToolProperty("preferredFacilityId", "Optional preferred facility ID.", isRequired: false)] int? preferredFacilityId,
        [McpToolProperty("notes", "Optional notes.", isRequired: false)] string? notes,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        var dto = new BloodRequestSaveDto
        {
            AboGroup = aboGroup,
            RhFactor = rhFactor,
            ComponentId = componentId,
            QuantityRequested = quantityRequested,
            UnitId = unitId,
            Urgency = urgency,
            NeededBy = ParseDate(neededBy) ?? DateTime.UtcNow.AddDays(1),
            AreaId = areaId,
            HospitalName = hospitalName,
            ContactName = contactName,
            ContactPhone = contactPhone,
            ContactConsent = true,
            PatientReference = patientReference,
            PreferredFacilityId = preferredFacilityId,
            Notes = notes,
        };
        return Serialize(await requestsService.CreateAsync(actor, dto, Guid.NewGuid().ToString("N"), ct));
    }

    [Function("McpCancelBloodRequest")]
    public async Task<string> CancelBloodRequest(
        [McpToolTrigger("cancel_blood_request", "Cancels an existing blood request with an optional reason.")]
        ToolInvocationContext context,
        [McpToolProperty("requestId", "The blood request ID to cancel.", isRequired: true)] int requestId,
        [McpToolProperty("reason", "Reason for cancellation.", isRequired: false)] string? reason,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await requestsService.CancelAsync(actor, requestId, new BloodRequestCancelDto { Reason = reason }, ct));
    }

    [Function("McpChangeBloodRequestStatus")]
    public async Task<string> ChangeBloodRequestStatus(
        [McpToolTrigger("change_blood_request_status", "Changes the status of a blood request.")]
        ToolInvocationContext context,
        [McpToolProperty("requestId", "The blood request ID.", isRequired: true)] int requestId,
        [McpToolProperty("toStatus", "Target status: Submitted, UnderReview, Matched, Contacted, Fulfilled, UnableToFulfil, Closed, Cancelled.", isRequired: true)] string toStatus,
        [McpToolProperty("note", "Optional status change note.", isRequired: false)] string? note,
        [McpToolProperty("matchedFacilityId", "Optional matched facility ID.", isRequired: false)] int? matchedFacilityId,
        [McpToolProperty("rowVersion", "Optional base64 rowVersion for optimistic concurrency.", isRequired: false)] string? rowVersion,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await requestsService.ChangeStatusAsync(actor, requestId, new BloodRequestStatusChangeDto
        {
            ToStatus = toStatus,
            Note = note,
            MatchedFacilityId = matchedFacilityId,
            RowVersion = rowVersion,
        }, ct));
    }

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

    [Function("McpGetFacility")]
    public async Task<string> GetFacility(
        [McpToolTrigger("get_facility", "Gets detailed information for a specific facility by ID.")]
        ToolInvocationContext context,
        [McpToolProperty("facilityId", "The facility ID.", isRequired: true)] int facilityId,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await facilityService.GetByIdAsync(actor, facilityId, ct));
    }

    [Function("McpGetFacilityHistory")]
    public async Task<string> GetFacilityHistory(
        [McpToolTrigger("get_facility_history", "Gets inventory snapshot history for a facility.")]
        ToolInvocationContext context,
        [McpToolProperty("facilityId", "The facility ID.", isRequired: true)] int facilityId,
        [McpToolProperty("kind", "Optional inventory kind: Blood or Resource.", isRequired: false)] string? kind,
        [McpToolProperty("top", "Max number of history rows (default 50).", isRequired: false)] int? top,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await facilityService.GetSnapshotsAsync(actor, facilityId, new InventoryHistoryQuery
        {
            Kind = kind,
            Top = top ?? 50,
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

    // ------------------------------------------------------------------ Verifications & Imports

    [Function("McpGetInventoryChanges")]
    public async Task<string> GetInventoryChanges(
        [McpToolTrigger("get_inventory_changes", "Searches inventory change requests (verification queue).")]
        ToolInvocationContext context,
        [McpToolProperty("status", "Status filter: Applied, PendingReview, or Rejected.", isRequired: false)] string? status,
        [McpToolProperty("facilityId", "Optional facility ID.", isRequired: false)] int? facilityId,
        [McpToolProperty("inventoryKind", "Optional kind: Blood or Resource.", isRequired: false)] string? inventoryKind,
        [McpToolProperty("pageSize", "Number of results (default 20).", isRequired: false)] int? pageSize,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await inventoryChangeService.SearchAsync(actor, new InventoryChangeSearchQuery
        {
            Status = status,
            FacilityId = facilityId,
            InventoryKind = inventoryKind,
            Page = 1,
            PageSize = Math.Clamp(pageSize ?? 20, 1, 100),
        }, ct));
    }

    [Function("McpDecideInventoryChange")]
    public async Task<string> DecideInventoryChange(
        [McpToolTrigger("decide_inventory_change", "Approves or rejects a pending inventory change request.")]
        ToolInvocationContext context,
        [McpToolProperty("changeId", "The inventory change ID.", isRequired: true)] int changeId,
        [McpToolProperty("decision", "Decision: Approve or Reject.", isRequired: true)] string decision,
        [McpToolProperty("reason", "Optional decision reason.", isRequired: false)] string? reason,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await inventoryChangeService.DecideAsync(actor, changeId, new InventoryChangeDecisionDto
        {
            Decision = decision,
            Reason = reason,
        }, Guid.NewGuid().ToString("N"), ct));
    }

    [Function("McpGetImportBatches")]
    public async Task<string> GetImportBatches(
        [McpToolTrigger("get_import_batches", "Lists bulk inventory import batches.")]
        ToolInvocationContext context,
        [McpToolProperty("facilityId", "Optional facility ID.", isRequired: false)] int? facilityId,
        [McpToolProperty("status", "Optional batch status.", isRequired: false)] string? status,
        [McpToolProperty("pageSize", "Number of results (default 20).", isRequired: false)] int? pageSize,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await importService.SearchAsync(actor, new ImportSearchQuery
        {
            FacilityId = facilityId,
            Status = status,
            Page = 1,
            PageSize = Math.Clamp(pageSize ?? 20, 1, 100),
        }, ct));
    }

    [Function("McpGetImportBatch")]
    public async Task<string> GetImportBatch(
        [McpToolTrigger("get_import_batch", "Gets details for a single import batch by ID.")]
        ToolInvocationContext context,
        [McpToolProperty("batchId", "The import batch ID.", isRequired: true)] int batchId,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await importService.GetByIdAsync(actor, batchId, ct));
    }

    // ------------------------------------------------------------------ Data Quality

    [Function("McpGetDataQualitySummary")]
    public async Task<string> GetDataQualitySummary(
        [McpToolTrigger("get_data_quality_summary", "Gets data quality summary metrics overall or for a facility.")]
        ToolInvocationContext context,
        [McpToolProperty("facilityId", "Optional facility ID.", isRequired: false)] int? facilityId,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await dataQualityService.GetSummaryAsync(actor, new DataQualitySummaryQuery { FacilityId = facilityId }, ct));
    }

    [Function("McpGetDataQualityIssues")]
    public async Task<string> GetDataQualityIssues(
        [McpToolTrigger("get_data_quality_issues", "Searches data quality issues (stale stock, large jumps, expiring units, etc.).")]
        ToolInvocationContext context,
        [McpToolProperty("status", "Status: Open, Resolved, or Dismissed.", isRequired: false)] string? status,
        [McpToolProperty("severity", "Severity: Low, Medium, or High.", isRequired: false)] string? severity,
        [McpToolProperty("issueCode", "Code: STALE, NEGATIVE, LARGE_JUMP, MISSING_FIELD, DUPLICATE, CONFLICT, EXPIRING.", isRequired: false)] string? issueCode,
        [McpToolProperty("facilityId", "Optional facility ID.", isRequired: false)] int? facilityId,
        [McpToolProperty("pageSize", "Number of results (default 20).", isRequired: false)] int? pageSize,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await dataQualityService.SearchIssuesAsync(actor, new DataQualityIssueQuery
        {
            Status = status,
            Severity = severity,
            IssueCode = issueCode,
            FacilityId = facilityId,
            Page = 1,
            PageSize = Math.Clamp(pageSize ?? 20, 1, 100),
        }, ct));
    }

    [Function("McpResolveDataQualityIssue")]
    public async Task<string> ResolveDataQualityIssue(
        [McpToolTrigger("resolve_data_quality_issue", "Resolves or dismisses a data quality issue.")]
        ToolInvocationContext context,
        [McpToolProperty("issueId", "The data quality issue ID.", isRequired: true)] int issueId,
        [McpToolProperty("resolution", "Resolution note.", isRequired: false)] string? resolution,
        [McpToolProperty("dismiss", "If true, dismiss instead of resolve.", isRequired: false)] bool? dismiss,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await dataQualityService.ResolveIssueAsync(actor, issueId, new DataQualityResolveDto
        {
            Resolution = resolution,
            Dismiss = dismiss ?? false,
        }, Guid.NewGuid().ToString("N"), ct));
    }

    [Function("McpRunDataQualityScan")]
    public async Task<string> RunDataQualityScan(
        [McpToolTrigger("run_data_quality_scan", "Runs a data quality scan across all facilities or for one facility.")]
        ToolInvocationContext context,
        [McpToolProperty("facilityId", "Optional facility ID to scan.", isRequired: false)] int? facilityId,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await dataQualityService.ScanAsync(actor, new DataQualityScanDto { FacilityId = facilityId }, Guid.NewGuid().ToString("N"), ct));
    }

    // ------------------------------------------------------------------ Dashboard, Reports, Audit & Notifications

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

    [Function("McpGetReports")]
    public async Task<string> GetReports(
        [McpToolTrigger("get_reports", "Lists all available SBMRAS report definitions and their codes.")]
        ToolInvocationContext context,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await reportService.GetDefinitionsAsync(actor, ct));
    }

    [Function("McpRunReport")]
    public async Task<string> RunReport(
        [McpToolTrigger("run_report", "Runs an SBMRAS report by code with optional date, facility, and area filters.")]
        ToolInvocationContext context,
        [McpToolProperty("code", "Report code from get_reports.", isRequired: true)] string code,
        [McpToolProperty("fromDate", "Optional ISO start date.", isRequired: false)] string? fromDate,
        [McpToolProperty("toDate", "Optional ISO end date.", isRequired: false)] string? toDate,
        [McpToolProperty("facilityId", "Optional facility ID.", isRequired: false)] int? facilityId,
        [McpToolProperty("areaId", "Optional area ID.", isRequired: false)] int? areaId,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await reportService.RunAsync(actor, new ReportQuery
        {
            Code = code,
            FromDate = ParseDate(fromDate),
            ToDate = ParseDate(toDate),
            FacilityId = facilityId,
            AreaId = areaId,
        }, ct));
    }

    [Function("McpSearchAuditLogs")]
    public async Task<string> SearchAuditLogs(
        [McpToolTrigger("search_audit_logs", "Searches SBMRAS audit logs.")]
        ToolInvocationContext context,
        [McpToolProperty("search", "Optional free-text search.", isRequired: false)] string? search,
        [McpToolProperty("entityType", "Optional entity type filter.", isRequired: false)] string? entityType,
        [McpToolProperty("action", "Optional action filter.", isRequired: false)] string? action,
        [McpToolProperty("facilityId", "Optional facility ID.", isRequired: false)] int? facilityId,
        [McpToolProperty("pageSize", "Number of results (default 20).", isRequired: false)] int? pageSize,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await auditService.SearchAsync(actor, new AuditSearchQuery
        {
            Search = search,
            EntityType = entityType,
            Action = action,
            FacilityId = facilityId,
            Page = 1,
            PageSize = Math.Clamp(pageSize ?? 20, 1, 100),
        }, ct));
    }

    [Function("McpGetNotifications")]
    public async Task<string> GetNotifications(
        [McpToolTrigger("get_notifications", "Gets notifications for the current operational account.")]
        ToolInvocationContext context,
        [McpToolProperty("unreadOnly", "If true, return only unread notifications.", isRequired: false)] bool? unreadOnly,
        [McpToolProperty("pageSize", "Number of results (default 20).", isRequired: false)] int? pageSize,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await notificationsService.SearchAsync(actor, new NotificationQuery
        {
            UnreadOnly = unreadOnly ?? false,
            Page = 1,
            PageSize = Math.Clamp(pageSize ?? 20, 1, 100),
        }, ct));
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

    [Function("McpGetRoles")]
    public async Task<string> GetRoles(
        [McpToolTrigger("get_roles", "Lists all SBMRAS roles and their assigned permissions.")]
        ToolInvocationContext context,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await adminService.GetRolesAsync(actor, ct));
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

    [Function("McpVerifyFacility")]
    public async Task<string> VerifyFacility(
        [McpToolTrigger("verify_facility", "Verifies, rejects, suspends, or reactivates a facility.")]
        ToolInvocationContext context,
        [McpToolProperty("facilityId", "The facility ID.", isRequired: true)] int facilityId,
        [McpToolProperty("decision", "Decision: Verify, Reject, Suspend, or Reactivate.", isRequired: true)] string decision,
        [McpToolProperty("notes", "Optional verification notes.", isRequired: false)] string? notes,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await adminService.VerifyFacilityAsync(actor, facilityId, new FacilityVerifyDto
        {
            Decision = decision,
            Notes = notes,
        }, ct));
    }

    [Function("McpGetMasterData")]
    public async Task<string> GetMasterData(
        [McpToolTrigger("get_master_data", "Gets master data rows for a given type: areas, components, units, resource-categories, or resource-types.")]
        ToolInvocationContext context,
        [McpToolProperty("type", "Type: areas, components, units, resource-categories, or resource-types.", isRequired: true)] string type,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await adminService.GetMasterDataAsync(actor, type, ct));
    }

    [Function("McpGetSettings")]
    public async Task<string> GetSettings(
        [McpToolTrigger("get_settings", "Gets all SBMRAS system settings.")]
        ToolInvocationContext context,
        CancellationToken ct)
    {
        var actor = await GetDemoActorAsync(ct);
        return Serialize(await adminService.GetSettingsAsync(actor, ct));
    }
}
