using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using SBMRAS.API.Authorization;
using SBMRAS.Application.Common;
using SBMRAS.Application.Constants;
using SBMRAS.Application.DTOs;
using SBMRAS.Application.Interfaces;

namespace SBMRAS.API.Functions;

public sealed class FacilitiesFunctions(IFacilityService service, ICurrentUserAccessor currentUser) : FunctionBase
{
    [Function("GetMyFacilities")]
    [RequirePermission(Permissions.FacilitiesView)]
    public async Task<IActionResult> GetMyFacilities([HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "facilities")] HttpRequest req)
    {
        var query = new FacilitySearchQuery
        {
            FacilityType = RequestsHttp.Query(req, "facilityType"),
            Search = RequestsHttp.Query(req, "search"),
            Page = RequestsHttp.QueryInt(req, "page") ?? 1,
            PageSize = RequestsHttp.QueryInt(req, "pageSize") ?? 20,
        };
        return Ok(await service.SearchMineAsync(RequestsHttp.User(currentUser), query, req.HttpContext.RequestAborted));
    }

}

public sealed class InventoryFunctions(IInventoryService service, ICurrentUserAccessor currentUser, IRequestContext requestContext) : FunctionBase
{
    [Function("GetResourceInventory")]
    [RequirePermission(Permissions.ResourcesManage)]
    public async Task<IActionResult> GetResourceInventory(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "facilities/{id:int}/resources")] HttpRequest req, int id)
        => Ok(await service.GetResourcesAsync(RequestsHttp.User(currentUser), id, req.HttpContext.RequestAborted));

    [Function("SubmitResourceUpdate")]
    [RequirePermission(Permissions.ResourcesManage)]
    public async Task<IActionResult> SubmitResourceUpdate(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "facilities/{id:int}/resources/updates")] HttpRequest req, int id)
        => Ok(await service.SubmitResourceUpdateAsync(RequestsHttp.User(currentUser), id,
            (await RequestsHttp.ReadBodyAsync<ResourceUpdateDto>(req))!, requestContext.CorrelationId, req.HttpContext.RequestAborted),
            "Resource inventory update submitted.");

    [Function("GetBloodStock")]
    [RequirePermission(Permissions.BloodStockManage)]
    public async Task<IActionResult> GetBloodStock(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "facilities/{id:int}/blood-stock")] HttpRequest req, int id)
        => Ok(await service.GetBloodStockAsync(RequestsHttp.User(currentUser), id, req.HttpContext.RequestAborted));

    [Function("SubmitBloodStockUpdate")]
    [RequirePermission(Permissions.BloodStockManage)]
    public async Task<IActionResult> SubmitBloodStockUpdate(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "facilities/{id:int}/blood-stock/updates")] HttpRequest req, int id)
        => Ok(await service.SubmitBloodStockUpdateAsync(RequestsHttp.User(currentUser), id,
            (await RequestsHttp.ReadBodyAsync<BloodStockUpdateDto>(req))!, requestContext.CorrelationId, req.HttpContext.RequestAborted),
            "Blood stock update submitted.");

    [Function("ConfirmBloodStock")]
    [RequirePermission(Permissions.BloodStockManage)]
    public async Task<IActionResult> ConfirmBloodStock(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "facilities/{id:int}/blood-stock/confirm")] HttpRequest req, int id)
        => Ok(await service.ConfirmBloodStockAsync(RequestsHttp.User(currentUser), id,
            (await RequestsHttp.ReadBodyAsync<BloodStockConfirmDto>(req))!, requestContext.CorrelationId, req.HttpContext.RequestAborted),
            "Blood stock confirmed.");
}
