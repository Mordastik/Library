using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Api.Contracts;
using Api.Filters;
using Core.Abstractions;
using Core.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Endpoints;

public static class BookEndpoints
{
    public static void MapBooks(this WebApplication app)
    {
        var group = app.MapGroup("/api/books").WithTags("Books");

        group.MapGet("/", async Task<Results<Ok<PagedResponse<BookDto>>, ValidationProblem>> (
            IBookCatalogStore store,
            string? author,
            string? search,
            int page = 1,
            int pageSize = 20,
            CancellationToken ct = default) =>
        {
            var errors = new Dictionary<string, string[]>();
            if (page < 1)
                errors["page"] = ["Номер сторінки має бути не меншим за 1."];
            if (pageSize is < 1 or > 100)
                errors["pageSize"] = ["Розмір сторінки має бути в межах 1–100."];
            if (errors.Count > 0)
                return TypedResults.ValidationProblem(errors);

            var all = await store.ListAsync(author, search, ct);
            var total = all.Count;
            var items = all
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(BookDto.FromDomain)
                .ToList();

            return TypedResults.Ok(new PagedResponse<BookDto>(items, total, page, pageSize));
        })
        .WithSummary("Отримати список книг із фільтрацією за автором, пошуком і пагінацією");

        group.MapGet("/{id}", async Task<Results<Ok<BookDto>, NotFound>> (
            string id,
            IBookCatalogStore store,
            CancellationToken ct) =>
        {
            var found = await store.GetByIdAsync(id, ct);
            return found is not null
                ? TypedResults.Ok(BookDto.FromDomain(found))
                : TypedResults.NotFound();
        })
        .WithSummary("Отримати книгу за ідентифікатором");

        group.MapPost("/", async Task<Results<Created<BookDto>, ValidationProblem>> (
            SaveBookRequest request,
            IBookCatalogStore store,
            CancellationToken ct) =>
        {
            var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
            var created = Book.Create(
                id,
                request.Isbn!,
                request.Title!,
                request.Author!,
                request.Year,
                request.Copies);

            await store.AddAsync(created, ct);
            return TypedResults.Created($"/api/books/{created.Id}", BookDto.FromDomain(created));
        })
        .AddEndpointFilter<ValidationFilter<SaveBookRequest>>()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .WithSummary("Створити нову книгу в каталозі");

        group.MapPut("/{id}", async Task<Results<Ok<BookDto>, NotFound, ValidationProblem>> (
            string id,
            SaveBookRequest request,
            IBookCatalogStore store,
            CancellationToken ct) =>
        {
            if (await store.GetByIdAsync(id, ct) is null)
                return TypedResults.NotFound();

            var replacement = Book.Create(
                id,
                request.Isbn!,
                request.Title!,
                request.Author!,
                request.Year,
                request.Copies);

            var updated = await store.UpdateAsync(replacement, ct);
            return updated
                ? TypedResults.Ok(BookDto.FromDomain(replacement))
                : TypedResults.NotFound();
        })
        .AddEndpointFilter<ValidationFilter<SaveBookRequest>>()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .WithSummary("Повністю оновити книгу за ідентифікатором");

        group.MapDelete("/{id}", async Task<Results<NoContent, NotFound>> (
            string id,
            IBookCatalogStore store,
            CancellationToken ct) =>
        {
            return await store.RemoveAsync(id, ct)
                ? TypedResults.NoContent()
                : TypedResults.NotFound();
        })
        .WithSummary("Видалити книгу за ідентифікатором");
    }
}
