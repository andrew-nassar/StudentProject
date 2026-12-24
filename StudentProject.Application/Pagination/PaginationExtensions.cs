using System.Linq;
using System.Linq.Expressions;

namespace StudentProject.Application.Pagination;

public static class PaginationExtensions
{
    public static IQueryable<T> ApplyPagination<T>(this IQueryable<T> query, PaginationParams @params)
    {
        if (!string.IsNullOrEmpty(@params.OrderBy))
        {
            var parameter = Expression.Parameter(typeof(T), "x");
            var property = Expression.Property(parameter, @params.OrderBy);
            var selector = Expression.Lambda(property, parameter);

            query = @params.Ascending
                ? query.OrderBy(Expression.Lambda<Func<T, object>>(selector, parameter))
                : query.OrderByDescending(Expression.Lambda<Func<T, object>>(selector, parameter));
        }

        return query.Skip((@params.PageNumber - 1) * @params.PageSize)
                    .Take(@params.PageSize);
    }
}