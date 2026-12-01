using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Api.Contracts;
using Core.Abstractions;
using Core.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Api.Tests;

public sealed class BooksApiTests
{
    private static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IBookCatalogStore>();
                services.AddSingleton<IBookCatalogStore>(_ => new InMemoryBookCatalogStore());
            });
        });

    [Fact]
    public async Task Post_Then_Get_By_Location_Then_Put_Then_Delete_Works()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        // POST -> 201 Created + Location
        var createRequest = new SaveBookRequest(
            "978-617-12-5555-1",
            "Тіні забутих предків",
            "Михайло Коцюбинський",
            1911,
            6);

        var postResponse = await client.PostAsJsonAsync("/api/books", createRequest);
        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);
        Assert.NotNull(postResponse.Headers.Location);

        var created = await postResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(created);
        Assert.False(string.IsNullOrWhiteSpace(created.Id));
        Assert.Equal("Тіні забутих предків", created.Title);
        Assert.Equal($"/api/books/{created.Id}", postResponse.Headers.Location!.OriginalString);

        // GET by Location -> 200 OK
        var getResponse = await client.GetAsync(postResponse.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetched = await getResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.Equal(created, fetched);

        // PUT -> 200 OK
        var updateRequest = new SaveBookRequest(
            "978-617-12-5555-1",
            "Тіні забутих предків (оновлено)",
            "Михайло Коцюбинський",
            1911,
            10);

        var putResponse = await client.PutAsJsonAsync($"/api/books/{created.Id}", updateRequest);
        Assert.Equal(HttpStatusCode.OK, putResponse.StatusCode);
        var updated = await putResponse.Content.ReadFromJsonAsync<BookDto>();
        Assert.NotNull(updated);
        Assert.Equal(10, updated.Copies);
        Assert.Equal("Тіні забутих предків (оновлено)", updated.Title);

        // DELETE -> 204 No Content
        var deleteResponse = await client.DeleteAsync($"/api/books/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        // GET after DELETE -> 404 Not Found
        var afterDelete = await client.GetAsync($"/api/books/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task Post_WithInvalidFields_Returns400ValidationProblem()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var invalid = new SaveBookRequest("", "", "", 1200, -1);
        var response = await client.PostAsJsonAsync("/api/books", invalid);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Contains("Isbn", problem.Errors.Keys);
        Assert.Contains("Title", problem.Errors.Keys);
        Assert.Contains("Author", problem.Errors.Keys);
        Assert.Contains("Year", problem.Errors.Keys);
        Assert.Contains("Copies", problem.Errors.Keys);
    }

    [Fact]
    public async Task Post_WithMalformedJsonOrEmptyBody_Returns400WithoutExceptionDetails()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        // Wrong field type: copies is string
        using var badTypeContent = new StringContent(
            """{"isbn":"978-1","title":"Test","author":"Author","year":2020,"copies":"abc"}""",
            Encoding.UTF8,
            "application/json");

        var badTypeResponse = await client.PostAsync("/api/books", badTypeContent);
        var badTypeBody = await badTypeResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest, badTypeResponse.StatusCode);
        Assert.DoesNotContain("Exception", badTypeBody);

        // Empty POST body
        using var emptyContent = new StringContent("", Encoding.UTF8, "application/json");
        var emptyResponse = await client.PostAsync("/api/books", emptyContent);
        var emptyBody = await emptyResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest, emptyResponse.StatusCode);
        Assert.DoesNotContain("Exception", emptyBody);
    }

    [Fact]
    public async Task Post_WithDuplicateIsbn_Returns409Conflict()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        // ISBN 978-966-10-1234-1 already exists in default seed
        var duplicate = new SaveBookRequest("978-966-10-1234-1", "Інша назва", "Інший автор", 2020, 2);
        var response = await client.PostAsJsonAsync("/api/books", duplicate);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(409, problem.Status);
    }

    [Fact]
    public async Task Get_WithAuthorFilterAndPagination_ReturnsExpectedItems()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var authorResponse = await client.GetFromJsonAsync<PagedResponse<BookDto>>("/api/books?author=Франко");
        Assert.NotNull(authorResponse);
        Assert.Equal(2, authorResponse.Total);
        Assert.All(authorResponse.Items, b => Assert.Contains("Франко", b.Author));

        var pagedResponse = await client.GetFromJsonAsync<PagedResponse<BookDto>>("/api/books?page=1&pageSize=2");
        Assert.NotNull(pagedResponse);
        Assert.Equal(5, pagedResponse.Total);
        Assert.Equal(2, pagedResponse.Items.Count);
        Assert.Equal(1, pagedResponse.Page);
        Assert.Equal(2, pagedResponse.PageSize);
    }

    [Fact]
    public async Task OpenApi_Document_InDevelopment_Returns200WithBookPaths()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var paths = doc.RootElement.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/books", out _));
        Assert.True(paths.TryGetProperty("/api/books/{id}", out _));
    }
}
