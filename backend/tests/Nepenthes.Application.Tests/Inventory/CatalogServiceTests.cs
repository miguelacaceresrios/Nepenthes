using Nepenthes.Application.Common.Exceptions;
using Nepenthes.Application.Inventory.Catalogs;
using Nepenthes.Application.Tests.Support;

namespace Nepenthes.Application.Tests.Inventory;

public sealed class CatalogServiceTests
{
    [Fact]
    public async Task ListAsync_ReturnsCatalogsOrderedByNameWithProductCounts()
    {
        await using var database = await TestDatabase.CreateAsync();
        var cancellationToken = TestContext.Current.CancellationToken;
        await database.AddProductAsync("AGU-600", 1000m, 2500m, stock: 0, minimumStock: 0);
        var categories = new CategoryService(database.Context);
        var inactive = await categories.CreateAsync(new SaveCategoryRequest("Agua", null), cancellationToken);
        await categories.SetActiveAsync(inactive.Id, isActive: false, cancellationToken);

        var active = await categories.ListAsync(includeInactive: false, cancellationToken);
        var all = await categories.ListAsync(includeInactive: true, cancellationToken);
        var brands = await new BrandService(database.Context).ListAsync(includeInactive: true, cancellationToken);
        var units = await new UnitOfMeasureService(database.Context).ListAsync(includeInactive: true, cancellationToken);

        active.Select(category => category.Name).ShouldBe(["Nepenthesntes"]);
        all.Select(category => category.Name).ShouldBe(["Agua", "Nepenthesntes"]);
        all.Single(category => category.Name == "Nepenthesntes").ProductCount.ShouldBe(1);
        brands.ShouldHaveSingleItem().ProductCount.ShouldBe(1);
        units.ShouldHaveSingleItem().ProductCount.ShouldBe(1);
    }

    [Fact]
    public async Task CreateAsync_WithDuplicateName_IsRejected()
    {
        await using var database = await TestDatabase.CreateAsync();

        await Should.ThrowAsync<ConflictException>(() =>
            new CategoryService(database.Context).CreateAsync(new SaveCategoryRequest(" Nepenthesntes ", null), TestContext.Current.CancellationToken));
    }
}
