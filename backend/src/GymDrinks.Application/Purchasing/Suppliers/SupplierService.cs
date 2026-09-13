using System.Linq.Expressions;
using GymDrinks.Application.Common.Abstractions;
using GymDrinks.Application.Common.Exceptions;
using GymDrinks.Application.Common.Paging;
using GymDrinks.Domain.Purchasing;
using Microsoft.EntityFrameworkCore;

namespace GymDrinks.Application.Purchasing.Suppliers;

public sealed class SupplierService(IAppDbContext db)
{
    public async Task<PagedResult<SupplierDto>> SearchAsync(SupplierSearchQuery query, CancellationToken cancellationToken)
    {
        var suppliers = db.Suppliers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            suppliers = suppliers.Where(supplier =>
                supplier.Name.Contains(term)
                || (supplier.TaxId != null && supplier.TaxId.Contains(term))
                || (supplier.ContactName != null && supplier.ContactName.Contains(term)));
        }

        if (!query.IncludeInactive)
        {
            suppliers = suppliers.Where(supplier => supplier.IsActive);
        }

        return await suppliers
            .OrderBy(supplier => supplier.Name)
            .ThenBy(supplier => supplier.Id)
            .ToPagedResultAsync(ToDto(), query, cancellationToken);
    }

    public async Task<IReadOnlyList<SupplierOptionDto>> ListActiveOptionsAsync(CancellationToken cancellationToken) =>
        await db.Suppliers
            .AsNoTracking()
            .Where(supplier => supplier.IsActive)
            .OrderBy(supplier => supplier.Name)
            .Select(supplier => new SupplierOptionDto(supplier.Id, supplier.Name))
            .ToListAsync(cancellationToken);

    public async Task<SupplierDto> GetAsync(int id, CancellationToken cancellationToken) =>
        await db.Suppliers.AsNoTracking().Where(supplier => supplier.Id == id).Select(ToDto()).FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Proveedor", id);

    public async Task<SupplierDto> CreateAsync(SaveSupplierRequest request, CancellationToken cancellationToken)
    {
        await EnsureTaxIdIsAvailableAsync(request.TaxId, excludeId: null, cancellationToken);

        var supplier = new Supplier(ToDetails(request));
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync(cancellationToken);

        return await GetAsync(supplier.Id, cancellationToken);
    }

    public async Task<SupplierDto> UpdateAsync(int id, SaveSupplierRequest request, CancellationToken cancellationToken)
    {
        var supplier = await FindAsync(id, cancellationToken);
        await EnsureTaxIdIsAvailableAsync(request.TaxId, id, cancellationToken);

        supplier.Update(ToDetails(request));
        await db.SaveChangesAsync(cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken)
    {
        var supplier = await FindAsync(id, cancellationToken);
        supplier.SetActive(isActive);
        await db.SaveChangesAsync(cancellationToken);
    }

    private Expression<Func<Supplier, SupplierDto>> ToDto() => supplier => new SupplierDto(
        supplier.Id,
        supplier.Name,
        supplier.TaxId,
        supplier.ContactName,
        supplier.Phone,
        supplier.Email,
        supplier.Address,
        supplier.Notes,
        supplier.IsActive,
        db.Purchases.Count(purchase => purchase.SupplierId == supplier.Id && purchase.Status == PurchaseStatus.Received),
        db.Purchases
            .Where(purchase => purchase.SupplierId == supplier.Id && purchase.Status == PurchaseStatus.Received)
            .Max(purchase => (DateOnly?)purchase.PurchaseDate),
        supplier.CreatedAt);

    private async Task<Supplier> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Suppliers.FirstOrDefaultAsync(supplier => supplier.Id == id, cancellationToken)
        ?? throw new NotFoundException("Proveedor", id);

    private async Task EnsureTaxIdIsAvailableAsync(string? taxId, int? excludeId, CancellationToken cancellationToken)
    {
        var normalized = taxId?.Trim();
        if (string.IsNullOrEmpty(normalized))
        {
            return;
        }

        if (await db.Suppliers.AnyAsync(supplier => supplier.TaxId == normalized && supplier.Id != excludeId, cancellationToken))
        {
            throw new ConflictException("supplier.duplicate_tax_id", $"Ya existe un proveedor con la identificación '{normalized}'.");
        }
    }

    private static SupplierDetails ToDetails(SaveSupplierRequest request) =>
        new(request.Name, request.TaxId, request.ContactName, request.Phone, request.Email, request.Address, request.Notes);
}
