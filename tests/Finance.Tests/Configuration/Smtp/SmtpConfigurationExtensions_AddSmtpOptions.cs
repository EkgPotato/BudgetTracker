using System;
using System.Collections.Generic;
using Finance.Api.Configuration.Smtp;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Finance.Tests.Configuration.Smtp;

public sealed class SmtpConfigurationExtensions_AddSmtpOptions
{
    [Theory]
    [InlineData("Host", "mailpit")]
    [InlineData("Host", " ")]
    [InlineData("Port", "0")]
    [InlineData("Port", "65536")]
    [InlineData("UseSsl", "false")]
    [InlineData("User", " ")]
    [InlineData("Password", " ")]
    [InlineData("From", " ")]
    [InlineData("TimeoutSeconds", "0")]
    [InlineData("FrontendUrl", "http://example.test")]
    [InlineData("FrontendUrl", "https://example.test/path")]
    [InlineData("FrontendUrl", "https://user@example.test")]
    [InlineData("FrontendUrl", "https://example.test/?query=1")]
    [InlineData("FrontendUrl", "https://example.test/#fragment")]
    public void AddSmtpOptions_ShouldRejectInvalidConfiguration_WhenProduction(string property, string value)
    {
        // Arrange
        var values = ValidSettings();
        values[$"Smtp:{property}"] = value;
        using var provider = CreateProvider(values, production: true);

        // Act
        var exception = Record.Exception(() => provider.GetRequiredService<IOptions<SmtpOptions>>().Value);

        // Assert
        Assert.IsType<OptionsValidationException>(exception);
    }

    [Fact]
    public void AddSmtpOptions_ShouldBindSettings_WhenProductionConfigurationIsValid()
    {
        // Arrange
        using var provider = CreateProvider(ValidSettings(), production: true);

        // Act
        var options = provider.GetRequiredService<IOptions<SmtpOptions>>().Value;

        // Assert
        Assert.Equal("smtp.example.test", options.Host);
        Assert.Equal(587, options.Port);
        Assert.True(options.UseSsl);
    }

    [Fact]
    public void AddSmtpOptions_ShouldUseMailpitSettings_WhenNotProduction()
    {
        // Arrange
        var settings = new Dictionary<string, string?> { ["Mailpit:Host"] = "mailpit" };
        using var provider = CreateProvider(settings, production: false);

        // Act
        var options = provider.GetRequiredService<IOptions<SmtpOptions>>().Value;

        // Assert
        Assert.Equal("mailpit", options.Host);
    }

    private static ServiceProvider CreateProvider(Dictionary<string, string?> settings, bool production)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new ServiceCollection().AddSmtpOptions(configuration, production).BuildServiceProvider();
    }

    private static Dictionary<string, string?> ValidSettings() => new()
    {
        ["Smtp:From"] = "sender@example.test",
        ["Smtp:FrontendUrl"] = "https://example.test",
        ["Smtp:Host"] = "smtp.example.test",
        ["Smtp:Password"] = "password",
        ["Smtp:Port"] = "587",
        ["Smtp:TimeoutSeconds"] = "15",
        ["Smtp:UseSsl"] = "true",
        ["Smtp:User"] = "user"
    };
}