using Core;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api;

// DomainException -> 409, ArgumentException -> 400, решта йде в загальний 500 без деталей
public sealed class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            BadHttpRequestException => (StatusCodes.Status400BadRequest, "Некоректний запит."),
            DomainException => (StatusCodes.Status409Conflict, "Порушено бізнес-правило."),
            ArgumentException => (StatusCodes.Status400BadRequest, "Некоректні дані."),
            _ => (0, "")
        };
        if (status == 0) return false;

        context.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = exception is BadHttpRequestException
                    ? "Тіло запиту порожнє або має неправильний формат."
                    : exception.Message.Split('\n')[0]
            }
        });
    }
}
