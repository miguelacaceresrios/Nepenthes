using GymDrinks.Application.Common.Abstractions;
using GymDrinks.Application.Common.Exceptions;
using GymDrinks.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace GymDrinks.Application.Inventory.Catalogs;

public sealed class BrandService(IAppDbContext db)
{
    public async Task<IReadOnlyList<BrandDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken) =>
        await Project(db.Brands.Where(brand => includeInactive || brand.IsActive))
            .OrderBy(brand => brand.Name)
            .ToListAsync(cancellationToken);

    public async Task<BrandDto> CreateAsync(SaveBrandRequest request, CancellationToken cancellationToken)
    {
        await EnsureNameIsAvailableAsync(request.Name, excludeId: null, cancellationToken);

        var brand = new Brand(request.Name);
        db.Brands.Add(brand);
        await db.SaveChangesAsync(cancellationToken);

        return new BrandDto(brand.Id, brand.Name, brand.IsActive, 0);
    }

    public async Task<BrandDto> UpdateAsync(int id, SaveBrandRequest request, CancellationToken cancellationToken)
    {
        var brand = await FindAsync(id, cancellationToken);
        await EnsureNameIsAvailableAsync(request.Name, id, cancellationToken);

        brand.Rename(request.Name);
        await db.SaveChangesAsync(cancellationToken);

        return await Project(db.Brands.Where(item => item.Id == id)).FirstAsync(cancellationToken);
    }

    public async Task SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken)
    {
        var brand = await FindAsync(id, cancellationToken);
        brand.SetActive(isActive);
        await db.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<BrandDto> Project(IQueryable<Brand> brands) =>
        brands
            .AsNoTracking()
            .Select(brand => new BrandDto(
                brand.Id,
                brand.Name,
                brand.IsActive,
                db.Products.Count(product => product.BrandId == brand.Id)));

    private async Task<Brand> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Brands.FirstOrDefaultAsync(brand => brand.Id == id, cancellationToken)
        ?? throw new NotFoundException("Marca", id);

    private async Task EnsureNameIsAvailableAsync(string name, int? excludeId, CancellationToken cancellationToken)
    {
        var normalized = name.Trim();
        var exists = await db.Brands.AnyAsync(brand => brand.Name == normalized && brand.Id != excludeId, cancellationToken);

        if (exists)
        {
            throw new ConflictException("brand.duplicate_name", $"Ya existe una marca llamada '{normalized}'.");
        }
    }
}
