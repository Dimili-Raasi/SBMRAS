using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using SBMRAS.API.Authorization;
using SBMRAS.Application.Common;
using SBMRAS.Application.Constants;
using SBMRAS.Application.DTOs;
using SBMRAS.Application.Interfaces;

namespace SBMRAS.API.Functions;

public sealed class DashboardFunctions(IDashboardService service, ICurrentUserAccessor currentUser) : FunctionBase
{
    [Function("GetDashboardSummary")]
    [RequirePermission(Permissions.DashboardView)]
    public async Task<IActionResult> GetDashboardSummary([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "dashboard/summary")] HttpRequest req)
        => Ok(await service.GetSummaryAsync(RequestsHttp.User(currentUser), req.HttpContext.RequestAborted));

    [Function("GetDashboardCharts")]
    [RequirePermission(Permissions.DashboardView)]
    public async Task<IActionResult> GetDashboardCharts([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "dashboard/charts")] HttpRequest req)
        => Ok(await service.GetChartsAsync(RequestsHttp.User(currentUser), req.HttpContext.RequestAborted));

    [Function("GetDashboardWorklist")]
    [RequirePermission(Permissions.DashboardView)]
    public async Task<IActionResult> GetDashboardWorklist([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "dashboard/worklist")] HttpRequest req)
        => Ok(await service.GetWorklistAsync(RequestsHttp.User(currentUser), req.HttpContext.RequestAborted));

    [Function("GetDashboardActivity")]
    [RequirePermission(Permissions.DashboardView)]
    public async Task<IActionResult> GetDashboardActivity([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "dashboard/activity")] HttpRequest req)
    {
        var top = RequestsHttp.QueryInt(req, "top") ?? DashboardValues.DefaultActivityTop;
        return Ok(await service.GetActivityAsync(RequestsHttp.User(currentUser), top, req.HttpContext.RequestAborted));
    }
}
