using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Core.Domain;

namespace Core.Abstractions;

public interface IBookCatalogStore
{
    Task<IReadOnlyList<Book>> ListAsync(string? author = null, string? search = null, CancellationToken ct = default);
    Task<Book?> GetByIdAsync(string id, CancellationToken ct = default);
    Task AddAsync(Book book, CancellationToken ct = default);
    Task<bool> UpdateAsync(Book book, CancellationToken ct = default);
    Task<bool> RemoveAsync(string id, CancellationToken ct = default);
}
