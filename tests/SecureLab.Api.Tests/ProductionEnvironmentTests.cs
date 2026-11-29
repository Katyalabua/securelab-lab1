using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace SecureLab.Api.Tests;

public sealed class ProductionEnvironmentTests(SecureLabApiFactory factory)
    : IClassFixture<SecureLabApiFactory>
{
    [Fact]
    public async Task Production_Host_Returns_Expected_Statuses_For_Protected_Reads()
    {
        using var production = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:SecureLab",
                "Host=127.0.0.1;Port=54329;Database=securelab;Username=securelab;"
                + "Password=local-study-password;Include Error Detail=false");
        });

        Assert.Equal("Production",
            production.Services.GetRequiredService<IHostEnvironment>().EnvironmentName);

        var password = Environment.GetEnvironmentVariable("SeedUsers__Password")
            ?? throw new InvalidOperationException("SeedUsers__Password is not set.");
        using var client = await production.LoginAsync("alice", password);

        using var ok = await client.GetAsync("/api/incidents");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        using var validation = await client.GetAsync("/api/incidents?status=Unknown");
        Assert.Equal(HttpStatusCode.BadRequest, validation.StatusCode);

        using var notFound = await client.GetAsync(
            "/api/incidents/99999999-9999-9999-9999-999999999999");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
    }
}