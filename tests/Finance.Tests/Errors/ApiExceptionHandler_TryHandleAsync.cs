using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Finance.Api.Errors;
using Finance.Localization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Finance.Tests.Errors;

public sealed class ApiExceptionHandler_TryHandleAsync
{
    [Fact]
    public async Task TryHandleAsync_ShouldIgnoreException_WhenExceptionIsNotAnApiProblem()
    {
        // Arrange
        var writer = new TestProblemDetailsService(true);
        var handler = new ApiExceptionHandler(writer);
        var context = new DefaultHttpContext();

        // Act
        var handled = await handler.TryHandleAsync(context, new InvalidOperationException(), CancellationToken.None);

        // Assert
        Assert.False(handled);
        Assert.Null(writer.Context);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task TryHandleAsync_ShouldWriteJsonFallback_WhenAcceptHeaderDoesNotMatchWriter()
    {
        // Arrange
        using var services = new ServiceCollection()
            .AddLogging()
            .AddProblemDetails()
            .BuildServiceProvider();
        var handler = new ApiExceptionHandler(services.GetRequiredService<IProblemDetailsService>());
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers.Accept = "text/plain";
        await using var body = new MemoryStream();
        context.Response.Body = body;
        var exception = new ApiProblemException(StatusCodes.Status401Unauthorized, ApiErrorCodes.MissingUserIdentifier);

        // Act
        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        Assert.StartsWith("application/problem+json", context.Response.ContentType);
        body.Position = 0;
        using var json = await JsonDocument.ParseAsync(body);
        Assert.Equal(ApiErrorCodes.MissingUserIdentifier, json.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task TryHandleAsync_ShouldWriteJsonFallback_WhenWriterCannotWriteProblem()
    {
        // Arrange
        var handler = new ApiExceptionHandler(new TestProblemDetailsService(false));
        var context = new DefaultHttpContext();
        await using var body = new MemoryStream();
        context.Response.Body = body;
        var exception = new ApiProblemException(StatusCodes.Status401Unauthorized, ApiErrorCodes.MissingUserIdentifier);

        // Act
        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        Assert.StartsWith("application/problem+json", context.Response.ContentType);
        body.Position = 0;
        using var json = await JsonDocument.ParseAsync(body);
        Assert.Equal(StatusCodes.Status401Unauthorized, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(ValidationMessages.Get(ApiErrorCodes.MissingUserIdentifier), json.RootElement.GetProperty("detail").GetString());
        Assert.Equal(ApiErrorCodes.MissingUserIdentifier, json.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task TryHandleAsync_ShouldWriteLocalizedProblem_WhenWriterAcceptsException()
    {
        // Arrange
        var writer = new TestProblemDetailsService(true);
        var handler = new ApiExceptionHandler(writer);
        var context = new DefaultHttpContext();
        var exception = new ApiProblemException(StatusCodes.Status401Unauthorized, ApiErrorCodes.MissingUserIdentifier);

        // Act
        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        Assert.NotNull(writer.Context);
        Assert.Same(context, writer.Context.HttpContext);
        Assert.Equal(StatusCodes.Status401Unauthorized, writer.Context.ProblemDetails.Status);
        Assert.Equal(ValidationMessages.Get(ApiErrorCodes.MissingUserIdentifier), writer.Context.ProblemDetails.Detail);
        Assert.Equal(ApiErrorCodes.MissingUserIdentifier, writer.Context.ProblemDetails.Extensions["code"]);
    }

    private sealed class TestProblemDetailsService(bool canWrite) : IProblemDetailsService
    {
        public ProblemDetailsContext? Context { get; private set; }

        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context)
        {
            Context = context;
            return ValueTask.FromResult(canWrite);
        }

        public ValueTask WriteAsync(ProblemDetailsContext context) => throw new NotSupportedException();
    }
}