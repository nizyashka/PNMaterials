using System;
using System.Collections.Generic;
using System.Net.Http.Json;
using System.Text;
using PNMaterialsContracts;

namespace PNMaterialsClient.Services;

public class UsersApiClient
{
    private readonly HttpClient _http;

    public UsersApiClient(HttpClient http)
    {
        _http = http;
    }

    public async Task<List<UserDto>> GetAllUsersAsync(CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.GetAsync("api/users", cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<List<UserDto>>(response)
            ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул пользователей.");
    }

    public async Task<UserDto> GetUserByIdAsync(int id, CancellationToken cancellationToken)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.GetAsync($"api/users/{id}", cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<UserDto>(response)
            ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул пользователя.");
    }

    public async Task<UserDto> CreateUserAsync(CreateUserDto dto, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PostAsJsonAsync("api/users", dto, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<UserDto>(response)
            ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул созданного пользователя.");
    }

    public async Task<UserDto> EditUserAsync(int id, UserEditDto dto, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PutAsJsonAsync($"api/users/{id}", dto, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<UserDto>(response)
            ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул измененный профиль пользователя.");
    }

    public async Task<List<string>> GetAllRoles(CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.GetAsync($"api/users/roles", cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<List<string>>(response)
            ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул список ролей.");
    }

    public async Task<UserDto> BlockUserAsync(int id, CancellationToken cancellationToken)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PutAsync($"api/users/{id}/block", null, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<UserDto>(response)
           ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул заблокированного пользователя.");
    }

    public async Task<UserDto> UnblockUserAsync(int id, CancellationToken cancellationToken = default)
    {
        var response = await ApiRequestExecutor.SendAsync(_http.PutAsync($"api/users/{id}/unblock", null, cancellationToken), cancellationToken);
        return await ApiRequestExecutor.ReadAsync<UserDto>(response)
           ?? throw new ApiException(ApiErrorKind.InvalidResponse, "Сервер не вернул разблокированного пользователя.");
    }
}
