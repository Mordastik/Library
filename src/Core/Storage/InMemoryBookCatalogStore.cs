using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Abstractions;
using Core.Domain;

namespace Core.Storage;

public sealed class InMemoryBookCatalogStore : IBookCatalogStore
{
    private readonly ConcurrentDictionary<string, Book> _books = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _writeLock = new();

    public InMemoryBookCatalogStore() : this(DefaultSeed())
    {
    }

    private InMemoryBookCatalogStore(IEnumerable<Book> seed)
    {
        ArgumentNullException.ThrowIfNull(seed);
        foreach (var book in seed)
        {
            _books[book.Id] = book;
        }
    }

    public static InMemoryBookCatalogStore WithSeed(IEnumerable<Book> seed) => new(seed);

    private static IEnumerable<Book> DefaultSeed() =>
    [
        Book.Create("bk000001", "978-966-10-1234-1", "Кобзар", "Тарас Шевченко", 1840, 12),
        Book.Create("bk000002", "978-617-12-8351-0", "Захар Беркут", "Іван Франко", 1883, 8),
        Book.Create("bk000003", "978-966-03-8911-3", "Перехресні стежки", "Іван Франко", 1900, 5),
        Book.Create("bk000004", "978-617-75-4412-7", "Лісова пісня", "Леся Українка", 1911, 9),
        Book.Create("bk000005", "978-0-13-235088-4", "Clean Code", "Robert C. Martin", 2008, 4)
    ];

    public Task<IReadOnlyList<Book>> ListAsync(string? author = null, string? search = null, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        IEnumerable<Book> query = _books.Values;

        if (!string.IsNullOrWhiteSpace(author))
        {
            var authorFilter = author.Trim();
            query = query.Where(b => b.Author.Contains(authorFilter, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var searchFilter = search.Trim();
            query = query.Where(b =>
                b.Title.Contains(searchFilter, StringComparison.OrdinalIgnoreCase) ||
                b.Author.Contains(searchFilter, StringComparison.OrdinalIgnoreCase) ||
                b.Isbn.Contains(searchFilter, StringComparison.OrdinalIgnoreCase));
        }

        IReadOnlyList<Book> result = query
            .OrderBy(b => b.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(b => b.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Task.FromResult(result);
    }

    public Task<Book?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _books.TryGetValue(id, out var book);
        return Task.FromResult(book);
    }

    public Task AddAsync(Book book, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(book);

        lock (_writeLock)
        {
            if (_books.ContainsKey(book.Id))
                throw new DomainException($"Книга з ідентифікатором '{book.Id}' уже існує.");

            if (_books.Values.Any(b => b.Isbn.Equals(book.Isbn, StringComparison.OrdinalIgnoreCase)))
                throw new DomainException($"Книга з ISBN '{book.Isbn}' уже існує в каталозі.");

            _books[book.Id] = book;
        }

        return Task.CompletedTask;
    }

    public Task<bool> UpdateAsync(Book book, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(book);

        lock (_writeLock)
        {
            if (!_books.ContainsKey(book.Id))
                return Task.FromResult(false);

            if (_books.Values.Any(b =>
                !b.Id.Equals(book.Id, StringComparison.OrdinalIgnoreCase) &&
                b.Isbn.Equals(book.Isbn, StringComparison.OrdinalIgnoreCase)))
            {
                throw new DomainException($"Книга з ISBN '{book.Isbn}' уже існує в каталозі.");
            }

            _books[book.Id] = book;
            return Task.FromResult(true);
        }
    }

    public Task<bool> RemoveAsync(string id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        lock (_writeLock)
        {
            return Task.FromResult(_books.TryRemove(id, out _));
        }
    }
}
