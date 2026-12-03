using System.Net.Http.Json;
using PNMaterialsContracts;

namespace PNMaterialsClient.Services;

public class ApiClient
{
    private readonly HttpClient _http;

    public ApiClient(HttpClient http)
    {
        _http = http;
    }

    public async Task<List<MaterialGroupDto>> GetMaterialGroupsAsync(CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.GetAsync("api/materialgroups", cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<List<MaterialGroupDto>>(response) ?? new();
    }

    public async Task<MaterialGroupDto?> GetMaterialGroupAsync(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await ApiRequestExecutor.SendAsync(_http.GetAsync($"api/materialgroups/{id}", cancellationToken), cancellationToken);
            return await ApiRequestExecutor.ReadAsync<MaterialGroupDto>(response);
        }
        catch (ApiException ex) when (ex.Kind == ApiErrorKind.NotFound)
        {
            return null;
        }
    }

    public async Task<MaterialGroupDto> CreateMaterialGroupAsync(MaterialGroupEditDto dto, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PostAsJsonAsync("api/materialgroups", dto, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<MaterialGroupDto>(response)
               ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул созданную группу.");
    }

    public async Task<MaterialGroupDto> UpdateMaterialGroupAsync(int id, MaterialGroupEditDto dto, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PutAsJsonAsync($"api/materialgroups/{id}", dto, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<MaterialGroupDto>(response)
               ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул измененную группу.");
    }

    public async Task<List<UnitDto>> GetUnitsAsync(CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.GetAsync("api/units", cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<List<UnitDto>>(response) ?? new();
    }

    public async Task<List<MaterialDto>> GetMaterialsAsync(MaterialFilterDto filter, CancellationToken cancellationToken = default)
    {
        var url = $"api/materials?includeArchived={filter.IncludeArchived}";

        if (filter.GroupId is { } id)
            url += $"&groupId={id}";

        if (!string.IsNullOrWhiteSpace(filter.MaterialName))
            url += $"&materialName={Uri.EscapeDataString(filter.MaterialName.Trim())}";

        var response = await ApiRequestExecutor.SendAsync(_http.GetAsync(url, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<List<MaterialDto>>(response) ?? new();
    }

    public async Task<MaterialDto?> GetMaterialAsync(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await ApiRequestExecutor.SendAsync(_http.GetAsync($"api/materials/{id}", cancellationToken), cancellationToken);
            return await ApiRequestExecutor.ReadAsync<MaterialDto>(response);
        }
        catch (ApiException ex) when (ex.Kind == ApiErrorKind.NotFound)
        {
            return null;
        }
    }

    public async Task<MaterialDto?> GetMaterialByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await ApiRequestExecutor.SendAsync(_http.GetAsync($"api/materials/by-code/{code}", cancellationToken), cancellationToken);
            return await ApiRequestExecutor.ReadAsync<MaterialDto>(response);
        }
        catch (ApiException ex) when (ex.Kind == ApiErrorKind.NotFound)
        {
            return null;
        }
    }

    public async Task<MaterialDto> CreateMaterialAsync(MaterialEditDto dto, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PostAsJsonAsync("api/materials", dto, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<MaterialDto>(response)
               ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул созданный материал.");
    }

    public async Task<MaterialDto> UpdateMaterialAsync(int id, MaterialEditDto dto, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PutAsJsonAsync($"api/materials/{id}", dto, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<MaterialDto>(response)
            ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул измененный материал.");
    }

    public async Task<MaterialDto> ArchiveMaterialAsync(int id, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PostAsync($"api/materials/{id}/archive", null, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<MaterialDto>(response)
            ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул архивированный материал.");
    }

    public async Task<MaterialDto> RestoreMaterialAsync(int id, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PostAsync($"api/materials/{id}/restore", null, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<MaterialDto>(response)
            ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул восстановленный материал.");
    }

    public async Task<List<PurchaseRequestDto>> GetPurchaseRequestsListAsync(IEnumerable<int> ids, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PostAsJsonAsync($"api/purchaserequests/by-ids", ids, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<List<PurchaseRequestDto>>(response)
            ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул запрошенные заявки.");
    }

    public async Task<PurchaseRequestDto?> GetPurchaseRequestAsync(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await ApiRequestExecutor.SendAsync(_http.GetAsync($"api/purchaserequests/{id}", cancellationToken), cancellationToken);
            return await ApiRequestExecutor.ReadAsync<PurchaseRequestDto>(response);
        }
        catch (ApiException ex) when (ex.Kind == ApiErrorKind.NotFound)
        {
            return null;
        }
    }

    public async Task<PurchaseRequestDto> CreatePurchaseRequestAsync(PurchaseRequestEditDto dto, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PostAsJsonAsync("api/purchaserequests", dto, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<PurchaseRequestDto>(response)
               ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул созданную заявку.");
    }

    public async Task<PurchaseRequestDto> UpdatePurchaseRequestAsync(int id, PurchaseRequestEditDto dto, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PutAsJsonAsync($"api/purchaserequests/{id}", dto, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<PurchaseRequestDto>(response)
               ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул измененную заявку.");
    }

    public async Task<PurchaseRequestDto> ChangeRequestStatusAsync(int id, int statusId, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PostAsJsonAsync(
            $"api/purchaserequests/{id}/status",
            new RequestStatusChangeDto { StatusId = statusId },
            cancellationToken), cancellationToken);

        return await ApiRequestExecutor.ReadAsync<PurchaseRequestDto>(response)
               ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул обновленную заявку.");
    }

    public async Task<List<RequestStatusDto>> GetRequestStatusesAsync()
    {
        var response = await ApiRequestExecutor.SendAsync(_http.GetAsync("api/purchaserequests/statuses"));
        return await ApiRequestExecutor.ReadAsync<List<RequestStatusDto>>(response) ?? new();
    }

    public async Task<List<PurchaseRequestReportRowDto>> GetPurchaseRequestReportAsync(PurchaseRequestReportFilterDto filter, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PostAsJsonAsync("api/reports/purchase-requests", filter, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<List<PurchaseRequestReportRowDto>>(response) ?? new();
    }
}
