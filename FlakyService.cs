using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace FTELMarket.Services;

public record FlakyPagedResponse<T>(
    [property: JsonPropertyName("page")] int Page,
    [property: JsonPropertyName("pageSize")] int PageSize,
    [property: JsonPropertyName("total")] int Total,
    [property: JsonPropertyName("items")] List<T> Items
);

public record FlakyCustomerDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("firstName")] string? FirstName,
    [property: JsonPropertyName("lastName")] string? LastName,
    [property: JsonPropertyName("email")] string? Email
);

public class FlakyService(HttpClient httpClient)
{
    public async Task<string?> GetHealthAsync(CancellationToken cancellationToken = default)
    {
        var response = await httpClient.GetAsync("/health", cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    public async Task<T?> GetAsync<T>(string relativeUrl, CancellationToken cancellationToken = default)
    {
        return await httpClient.GetFromJsonAsync<T>(relativeUrl, cancellationToken);
    }

    public async Task<FlakyPagedResponse<FlakyCustomerDto>?> GetCustomersPageAsync(
    int page = 1,
    int pageSize = 50,
    CancellationToken cancellationToken = default)
{
    var url = $"/api/customers?page={page}&pageSize={pageSize}";
    const int maxAttempts = 4;

    for (int attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            return await httpClient.GetFromJsonAsync<FlakyPagedResponse<FlakyCustomerDto>>(url, cancellationToken);
        }
        catch (HttpRequestException) when (attempt < maxAttempts)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250 * attempt), cancellationToken);
        }
    }

    return null;
}

    public async Task<List<FlakyCustomerDto>> GetAllCustomersAsync(
        int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var allCustomers = new List<FlakyCustomerDto>();
        var page = 1;

        while (true)
        {
            var response = await GetCustomersPageAsync(page, pageSize, cancellationToken);
            if (response is null || response.Items.Count == 0)
            {
                break;
            }

            allCustomers.AddRange(response.Items);

            if (allCustomers.Count >= response.Total || response.Items.Count < pageSize)
            {
                break;
            }

            page++;
        }

        return allCustomers;
    }
}