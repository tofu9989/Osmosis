using System.Net;
using System.Net.Http.Json;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;
using Osmosis.Api.Endpoints;

namespace Osmosis.Api.Tests;

public sealed class InventoryTests : IAsyncLifetime
{
    private readonly ApiFactory api = new();
    private HttpClient admin = null!;
    private HttpClient keeper = null!;

    public async Task InitializeAsync()
    {
        admin = await api.AdminClientAsync();
        (keeper, _) = await api.SignInWithAsync(admin, "keeper@test.local", Permissions.InventoryManage);
    }

    public async Task DisposeAsync() => await api.DisposeAsync();

    [Fact]
    public async Task Movements_change_the_quantity_and_record_the_balance()
    {
        var id = await CreateAsync("PEN-1", minimum: 3);

        Assert.Equal(HttpStatusCode.NoContent, (await MoveAsync(id, 10, "Delivery")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await MoveAsync(id, -7)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await MoveAsync(id, -4)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await MoveAsync(id, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await MoveAsync(id, InventoryEndpoints.MaxQuantity)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await MoveAsync(Guid.NewGuid(), 1)).StatusCode);

        var product = await keeper.GetFromJsonAsync<ProductResponse>($"/api/products/{id}", ApiFactory.Json);
        Assert.Equal((3, true), (product!.Quantity, product.IsLow));
        Assert.Equal([(-7, 3, null), (10, 10, "Delivery")],
            (await HistoryAsync(id)).Select(m => (m.Change, m.BalanceAfter, m.Note)));
    }

    [Fact]
    public async Task Movements_identify_who_made_them_whatever_name_they_use()
    {
        var id = await CreateAsync("PEN-1");
        (await keeper.PutAsJsonAsync("/api/auth/me", new UpdateProfileRequest("Somebody Else"))).EnsureSuccessStatusCode();

        await MoveAsync(id, 5);
        await MoveAsync(id, -9);

        var movement = Assert.Single(await HistoryAsync(id));
        Assert.Equal(("Somebody Else", "keeper@test.local"), (movement.UserName, movement.UserEmail));
        var audit = await admin.GetFromJsonAsync<PagedResponse<AuditEntry>>("/api/audit?action=stock.moved", ApiFactory.Json);
        var entry = Assert.Single(audit!.Items);
        Assert.Equal(("keeper@test.local", "PEN-1", "change: 5; balance: 5"), (entry.ActorEmail, entry.Target, entry.Details));
    }

    [Fact]
    public async Task Simultaneous_issues_never_take_more_than_there_is()
    {
        var id = await CreateAsync("PEN-1");
        await MoveAsync(id, 5);

        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => MoveAsync(id, -1)));

        Assert.Equal(5, results.Count(r => r.StatusCode == HttpStatusCode.NoContent));
        Assert.Equal(7, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal([0, 1, 2, 3, 4, 5], (await HistoryAsync(id)).Select(m => m.BalanceAfter).Order());
    }

    [Fact]
    public async Task Lists_can_be_searched_and_limited_to_low_stock()
    {
        await CreateAsync("PEN-1", minimum: 5);
        await MoveAsync(await CreateAsync("INK-1", minimum: 5), 6);

        Assert.Equal("PEN-1", Assert.Single(await ListAsync("?low=true")).Sku);
        Assert.Equal("INK-1", Assert.Single(await ListAsync("?search=ink")).Sku);
    }

    [Fact]
    public async Task Skus_are_unique_and_products_with_history_are_kept()
    {
        var used = await CreateAsync("PEN-1");
        var unused = await CreateAsync("INK-1");
        await MoveAsync(used, 1);

        Assert.Equal(HttpStatusCode.Conflict,
            (await keeper.PostAsJsonAsync("/api/products", new ProductRequest("pen-1", "Copy", "pcs"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await keeper.PutAsJsonAsync($"/api/products/{unused}", new ProductRequest("pen-1", "Ink", "pcs"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await keeper.DeleteAsync($"/api/products/{used}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await keeper.DeleteAsync($"/api/products/{unused}")).StatusCode);
    }

    [Fact]
    public async Task Viewers_cannot_change_anything_and_others_see_nothing()
    {
        var id = await CreateAsync("PEN-1");
        var (viewer, _) = await api.SignInWithAsync(admin, "viewer@test.local", Permissions.InventoryView);
        var (outsider, _) = await api.SignInWithAsync(admin, "outsider@test.local");

        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync("/api/products")).StatusCode);
        HttpResponseMessage[] refused =
        [
            await viewer.PostAsJsonAsync("/api/products", new ProductRequest("X", "X", "pcs")),
            await viewer.PutAsJsonAsync($"/api/products/{id}", new ProductRequest("X", "X", "pcs")),
            await viewer.PostAsJsonAsync($"/api/products/{id}/movements", new StockMovementRequest(1)),
            await viewer.DeleteAsync($"/api/products/{id}"),
            await outsider.GetAsync("/api/products"),
            await outsider.GetAsync($"/api/products/{id}/movements"),
        ];
        Assert.All(refused, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
    }

    private async Task<Guid> CreateAsync(string sku, int minimum = 0)
    {
        (await keeper.PostAsJsonAsync("/api/products", new ProductRequest(sku, $"Product {sku}", "pcs", minimum)))
            .EnsureSuccessStatusCode();
        return Assert.Single(await ListAsync($"?search={sku}")).Id;
    }

    private Task<HttpResponseMessage> MoveAsync(Guid id, int change, string? note = null) =>
        keeper.PostAsJsonAsync($"/api/products/{id}/movements", new StockMovementRequest(change, note));

    private async Task<IReadOnlyList<ProductResponse>> ListAsync(string query) =>
        (await keeper.GetFromJsonAsync<PagedResponse<ProductResponse>>($"/api/products{query}", ApiFactory.Json))!.Items;

    private async Task<IReadOnlyList<StockMovementResponse>> HistoryAsync(Guid id) =>
        (await keeper.GetFromJsonAsync<PagedResponse<StockMovementResponse>>(
            $"/api/products/{id}/movements", ApiFactory.Json))!.Items;
}
