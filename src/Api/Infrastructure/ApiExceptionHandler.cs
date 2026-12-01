using System;
using System.Threading;
using System.Threading.Tasks;
using Core;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Api.Infrastructure;

public sealed class ApiExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, detail) = exception switch
        {
            DomainException domainEx => (
                StatusCodes.Status409Conflict,
                "Порушення бізнес-правила",
                domainEx.Message),

            BadHttpRequestException => (
                StatusCodes.Status400BadRequest,
                "Некоректний формат запиту",
                "Перевірте коректність JSON, типи полів та заголовок Content-Type: application/json."),

            ArgumentException argEx => (
                StatusCodes.Status400BadRequest,
                "Некоректні вхідні дані",
                argEx.Message),

            _ => (
                StatusCodes.Status500InternalServerError,
                "Внутрішня помилка сервера",
                "Сталася неочікувана помилка під час обробки запиту.")
        };

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Необроблена помилка під час запиту {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogWarning("Запит {Method} {Path} завершився зі статусом {StatusCode}: {Detail}",
                httpContext.Request.Method, httpContext.Request.Path, statusCode, detail);
        }

        httpContext.Response.StatusCode = statusCode;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails
        });
    }
}
