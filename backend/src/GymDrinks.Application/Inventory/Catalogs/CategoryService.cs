using GymDrinks.Application.Common.Abstractions;
using GymDrinks.Application.Common.Exceptions;
using GymDrinks.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace GymDrinks.Application.Inventory.Catalogs;

public sealed class CategoryService(IAppDbContext db)
{
    public async Task<IReadOnlyList<CategoryDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken) =>
        await Project(db.Categories.Where(category => includeInactive || category.IsActive))
            .OrderBy(category => category.Name)
            .ToListAsync(cancellationToken);

    public async Task<CategoryDto> CreateAsync(SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        await EnsureNameIsAvailableAsync(request.Name, excludeId: null, cancellationToken);

        var category = new Category(request.Name, request.Description);
        db.Categories.Add(category);
        await db.SaveChangesAsync(cancellationToken);

        return new CategoryDto(category.Id, category.Name, category.Description, category.IsActive, 0);
    }

    public async Task<CategoryDto> UpdateAsync(int id, SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await FindAsync(id, cancellationToken);
        await EnsureNameIsAvailableAsync(request.Name, id, cancellationToken);

        category.Update(request.Name, request.Description);
        await db.SaveChangesAsync(cancellationToken);

        return await Project(db.Categories.Where(item => item.Id == id)).FirstAsync(cancellationToken);
    }

    public async Task SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken)
    {
        var category = await FindAsync(id, cancellationToken);
        category.SetActive(isActive);
        await db.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<CategoryDto> Project(IQueryable<Category> categories) =>
        categories
            .AsNoTracking()
            .Select(category => new CategoryDto(
                category.Id,
                category.Name,
                category.Description,
                category.IsActive,
                db.Products.Count(product => product.CategoryId == category.Id)));

    private async Task<Category> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Categories.FirstOrDefaultAsync(category => category.Id == id, cancellationToken)
        ?? throw new NotFoundException("Categoría", id);

    private async Task EnsureNameIsAvailableAsync(string name, int? excludeId, CancellationToken cancellationToken)
    {
        var normalized = name.Trim();
        var exists = await db.Categories.AnyAsync(
            category => category.Name == normalized && category.Id != excludeId,
            cancellationToken);

        if (exists)
        {
            throw new ConflictException("category.duplicate_name", $"Ya existe una categoría llamada '{normalized}'.");
        }
    }
}
