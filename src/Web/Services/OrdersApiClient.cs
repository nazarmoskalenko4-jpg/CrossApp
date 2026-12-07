using System.Net;
using System.Net.Http.Json;
using Contracts;
using Web.Contracts;

namespace Web.Services;

public sealed class OrdersApiClient(HttpClient http)
{
    private const string UnavailableMessage = "API недоступний. Перевірте, чи запущено src/Api.";

    public async Task<ApiResult<PagedResponse<OrderResponseDto>>> ListAsync(
        int page = 1,
        int pageSize = 20,
        string? search = null,
        string sortBy = "createdAt",
        string sortDir = "desc",
        CancellationToken ct = default)
    {
        try
        {
            var queryParts = new List<string>
            {
                $"page={page}",
                $"pageSize={pageSize}",
                $"sortBy={Uri.EscapeDataString(sortBy)}",
                $"sortDir={Uri.EscapeDataString(sortDir)}"
            };

            if (!string.IsNullOrWhiteSpace(search))
            {
                queryParts.Add($"search={Uri.EscapeDataString(search.Trim())}");
            }

            var url = $"api/orders?{string.Join("&", queryParts)}";
            using var response = await http.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode)
                return await ReadErrorAsync<PagedResponse<OrderResponseDto>>(response, ct);

            var data = await response.Content.ReadFromJsonAsync<PagedResponse<OrderResponseDto>>(ct);
            return new ApiResult<PagedResponse<OrderResponseDto>>(true, data);
        }
        catch (HttpRequestException)
        {
            return new ApiResult<PagedResponse<OrderResponseDto>>(false, Message: UnavailableMessage);
        }
    }

    public async Task<ApiResult<OrderResponseDto>> GetByIdAsync(string id, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.GetAsync($"api/orders/{Uri.EscapeDataString(id)}", ct);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new ApiResult<OrderResponseDto>(
                    false,
                    Message: "Замовлення не знайдено — можливо, його вже видалили.",
                    IsNotFound: true);
            }

            if (!response.IsSuccessStatusCode)
                return await ReadErrorAsync<OrderResponseDto>(response, ct);

            var data = await response.Content.ReadFromJsonAsync<OrderResponseDto>(ct);
            return new ApiResult<OrderResponseDto>(true, data);
        }
        catch (HttpRequestException)
        {
            return new ApiResult<OrderResponseDto>(false, Message: UnavailableMessage);
        }
    }

    public Task<ApiResult<OrderResponseDto>> CreateAsync(SaveOrderRequest request, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/orders", request, ct);

    public Task<ApiResult<OrderResponseDto>> UpdateAsync(string id, SaveOrderRequest request, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, $"api/orders/{Uri.EscapeDataString(id)}", request, ct);

    public async Task<ApiResult<OrderResponseDto>> ConfirmAsync(string id, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.PostAsync($"api/orders/{Uri.EscapeDataString(id)}/confirm", null, ct);

            if (response.IsSuccessStatusCode)
            {
                var updated = await response.Content.ReadFromJsonAsync<OrderResponseDto>(ct);
                return new ApiResult<OrderResponseDto>(true, updated);
            }

            return await ReadErrorAsync<OrderResponseDto>(response, ct);
        }
        catch (HttpRequestException)
        {
            return new ApiResult<OrderResponseDto>(false, Message: UnavailableMessage);
        }
    }

    public async Task<ApiResult> DeleteAsync(string id, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.DeleteAsync($"api/orders/{Uri.EscapeDataString(id)}", ct);

            if (response.IsSuccessStatusCode)
                return new ApiResult(true);

            var error = await ReadErrorAsync<object>(response, ct);
            return new ApiResult(false, error.Message, error.Errors, error.IsNotFound, error.IsConflict);
        }
        catch (HttpRequestException)
        {
            return new ApiResult(false, UnavailableMessage);
        }
    }

    private async Task<ApiResult<OrderResponseDto>> SendAsync(
        HttpMethod method,
        string url,
        SaveOrderRequest payload,
        CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url)
            {
                Content = JsonContent.Create(payload)
            };

            using var response = await http.SendAsync(request, ct);

            if (response.IsSuccessStatusCode)
            {
                var dto = await response.Content.ReadFromJsonAsync<OrderResponseDto>(ct);
                return new ApiResult<OrderResponseDto>(true, dto);
            }

            return await ReadErrorAsync<OrderResponseDto>(response, ct);
        }
        catch (HttpRequestException)
        {
            return new ApiResult<OrderResponseDto>(false, Message: UnavailableMessage);
        }
    }

    private static async Task<ApiResult<T>> ReadErrorAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return new ApiResult<T>(
                false,
                Message: "Замовлення не знайдено — можливо, його вже видалили.",
                IsNotFound: true);
        }

        ValidationProblemResponse? problem = null;
        try
        {
            problem = await response.Content.ReadFromJsonAsync<ValidationProblemResponse>(ct);
        }
        catch
        {
            // Відповідь може не містити JSON (наприклад, порожній 404/500)
        }

        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            return new ApiResult<T>(
                false,
                Message: problem?.Detail ?? problem?.Title ?? "Конфлікт доменного правила.",
                IsConflict: true);
        }

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            return new ApiResult<T>(
                false,
                Message: problem?.Detail ?? problem?.Title ?? "Дані не пройшли перевірку.",
                Errors: problem?.Errors);
        }

        return new ApiResult<T>(false, Message: $"Сервер повернув {(int)response.StatusCode}.");
    }
}