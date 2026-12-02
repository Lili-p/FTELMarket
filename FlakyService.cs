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

public record FlakyProductDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("reference")] string? Reference,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("category")] string? Category,
    [property: JsonPropertyName("price")] decimal Price,
    [property: JsonPropertyName("stock")] int Stock
);

public record FlakyOrderLineDto(
    [property: JsonPropertyName("productId")] Guid ProductId,
    [property: JsonPropertyName("productReference")] string? ProductReference,
    [property: JsonPropertyName("quantity")] int Quantity,
    [property: JsonPropertyName("unitPrice")] decimal UnitPrice
);

public record FlakyOrderDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("orderNumber")] string? OrderNumber,
    [property: JsonPropertyName("customerId")] Guid CustomerId,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("lines")] List<FlakyOrderLineDto>? Lines,
    [property: JsonPropertyName("total")] decimal Total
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

    public async Task<FlakyPagedResponse<FlakyProductDto>?> GetProductsPageAsync(
        int page = 1,
        int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        var url = $"/api/products?page={page}&pageSize={pageSize}";
        const int maxAttempts = 4;

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                return await httpClient.GetFromJsonAsync<FlakyPagedResponse<FlakyProductDto>>(url, cancellationToken);
            }
            catch (HttpRequestException) when (attempt < maxAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250 * attempt), cancellationToken);
            }
        }

        return null;
    }

    public async Task<List<FlakyProductDto>> GetAllProductsAsync(
        int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        var allProducts = new List<FlakyProductDto>();
        var page = 1;

        while (true)
        {
            var response = await GetProductsPageAsync(page, pageSize, cancellationToken);
            if (response is null || response.Items.Count == 0)
            {
                break;
            }

            allProducts.AddRange(response.Items);

            if (allProducts.Count >= response.Total || response.Items.Count < pageSize)
            {
                break;
            }

            page++;
        }

        return allProducts;
    }

    public async Task<FlakyPagedResponse<FlakyOrderDto>?> GetOrdersPageAsync(
        int page = 1,
        int pageSize = 100,
        Guid? customerId = null,
        CancellationToken cancellationToken = default)
    {
        var url = customerId.HasValue ? $"/api/orders?customerId={customerId.Value}&page={page}&pageSize={pageSize}" : $"/api/orders?page={page}&pageSize={pageSize}";
        const int maxAttempts = 4;

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                return await httpClient.GetFromJsonAsync<FlakyPagedResponse<FlakyOrderDto>>(url, cancellationToken);
            }
            catch (HttpRequestException) when (attempt < maxAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250 * attempt), cancellationToken);
            }
        }

        return null;
    }

    public async Task<List<FlakyOrderDto>> GetAllOrdersAsync(
        int pageSize = 100,
        Guid? customerId = null,
        CancellationToken cancellationToken = default)
    {
        var allOrders = new List<FlakyOrderDto>();
        var page = 1;

        while (true)
        {
            var response = await GetOrdersPageAsync(page, pageSize, customerId, cancellationToken);
            if (response is null || response.Items.Count == 0)
            {
                break;
            }

            allOrders.AddRange(response.Items);

            if (allOrders.Count >= response.Total || response.Items.Count < pageSize)
            {
                break;
            }

            page++;
        }

        return allOrders;
    }
}

