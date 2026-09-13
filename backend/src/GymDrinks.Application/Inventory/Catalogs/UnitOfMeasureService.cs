using GymDrinks.Application.Common.Abstractions;
using GymDrinks.Application.Common.Exceptions;
using GymDrinks.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace GymDrinks.Application.Inventory.Catalogs;

public sealed class UnitOfMeasureService(IAppDbContext db)
{
    public async Task<IReadOnlyList<UnitOfMeasureDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken) =>
        await Project(db.UnitsOfMeasure.Where(unit => includeInactive || unit.IsActive))
            .OrderBy(unit => unit.Name)
            .ToListAsync(cancellationToken);

    public async Task<UnitOfMeasureDto> CreateAsync(SaveUnitOfMeasureRequest request, CancellationToken cancellationToken)
    {
        await EnsureNameIsAvailableAsync(request.Name, excludeId: null, cancellationToken);

        var unit = new UnitOfMeasure(request.Name, request.Abbreviation);
        db.UnitsOfMeasure.Add(unit);
        await db.SaveChangesAsync(cancellationToken);

        return new UnitOfMeasureDto(unit.Id, unit.Name, unit.Abbreviation, unit.IsActive, 0);
    }

    public async Task<UnitOfMeasureDto> UpdateAsync(int id, SaveUnitOfMeasureRequest request, CancellationToken cancellationToken)
    {
        var unit = await FindAsync(id, cancellationToken);
        await EnsureNameIsAvailableAsync(request.Name, id, cancellationToken);

        unit.Update(request.Name, request.Abbreviation);
        await db.SaveChangesAsync(cancellationToken);

        return await Project(db.UnitsOfMeasure.Where(item => item.Id == id)).FirstAsync(cancellationToken);
    }

    public async Task SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken)
    {
        var unit = await FindAsync(id, cancellationToken);
        unit.SetActive(isActive);
        await db.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<UnitOfMeasureDto> Project(IQueryable<UnitOfMeasure> units) =>
        units
            .AsNoTracking()
            .Select(unit => new UnitOfMeasureDto(
                unit.Id,
                unit.Name,
                unit.Abbreviation,
                unit.IsActive,
                db.Products.Count(product => product.UnitOfMeasureId == unit.Id)));

    private async Task<UnitOfMeasure> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.UnitsOfMeasure.FirstOrDefaultAsync(unit => unit.Id == id, cancellationToken)
        ?? throw new NotFoundException("Unidad de medida", id);

    private async Task EnsureNameIsAvailableAsync(string name, int? excludeId, CancellationToken cancellationToken)
    {
        var normalized = name.Trim();
        var exists = await db.UnitsOfMeasure.AnyAsync(unit => unit.Name == normalized && unit.Id != excludeId, cancellationToken);

        if (exists)
        {
            throw new ConflictException("unit.duplicate_name", $"Ya existe una unidad de medida llamada '{normalized}'.");
        }
    }
}
