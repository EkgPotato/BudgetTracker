using System.Collections.Generic;
using Finance.Api.Configuration.AuthRateLimit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Finance.Tests.Configuration.AuthRateLimit;

public sealed class AuthRateLimitExtensions_AddAuthRateLimits
{
    [Theory]
    [InlineData("AuthenticatedEmailRequests")]
    [InlineData("PublicEmailRequests")]
    [InlineData("RecipientDeliveries")]
    public void AddAuthRateLimits_ShouldRejectNonPositiveLimit_WhenConfigured(string property)
    {
        // Arrange
        var settings = new Dictionary<string, string?> { [$"AuthRateLimits:{property}"] = "0" };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        using var provider = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddAuthRateLimits()
            .BuildServiceProvider();

        // Act
        var exception = Record.Exception(() => provider.GetRequiredService<IOptions<AuthRateLimitOptions>>().Value);

        // Assert
        Assert.IsType<OptionsValidationException>(exception);
    }
}