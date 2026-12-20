using System.Linq.Expressions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Application.Common.Paging;

public abstract record PageQuery
{
    public const int MaxPageSize = 100;

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public abstract class PageQueryValidator<T> : AbstractValidator<T>
    where T : PageQuery
{
    protected PageQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1).WithName("página");
        RuleFor(query => query.PageSize).InclusiveBetween(1, PageQuery.MaxPageSize).WithName("tamaño de página");
    }
}

public static class PagingExtensions
{
    /// <summary>
    /// Cuenta sobre la consulta original y proyecta solo la página solicitada.
    /// </summary>
    public static async Task<PagedResult<TResult>> ToPagedResultAsync<TSource, TResult>(
        this IQueryable<TSource> query,
        Expression<Func<TSource, TResult>> selector,
        PageQuery page,
        CancellationToken cancellationToken)
    {
        var pageNumber = Math.Max(page.Page, 1);
        var pageSize = Math.Clamp(page.PageSize, 1, PageQuery.MaxPageSize);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(selector)
            .ToListAsync(cancellationToken);

        return new PagedResult<TResult>(items, pageNumber, pageSize, totalCount);
    }
}
