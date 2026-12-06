using System.Linq;
using Finance.Api.Auth;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Finance.Tests.Auth;

public sealed class AuthenticatedRoutes_Endpoints : IClassFixture<ApiContractTests.TestApiFactory>
{
    private readonly ApiContractTests.TestApiFactory factory;

    public AuthenticatedRoutes_Endpoints(ApiContractTests.TestApiFactory factory)
    {
        this.factory = factory;
    }

    [Fact]
    public void Endpoints_ShouldUseApiPrefix_WhenControllerIsAuthenticated()
    {
        // Arrange
        var source = factory.Services.GetRequiredService<EndpointDataSource>();

        // Act
        var routes = source.Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is { } action
                && typeof(AuthenticatedController).IsAssignableFrom(action.ControllerTypeInfo.AsType()))
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .ToArray();

        // Assert
        Assert.NotEmpty(routes);
        Assert.All(routes, route => Assert.StartsWith("api/", route));
    }
}