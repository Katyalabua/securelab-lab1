using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Text.Json.Nodes;

namespace SecureLab.Api.Tests;

public static class CookieClient
{
    public const string CsrfHeader = "X-CSRF-TOKEN";
    public static async Task<string> CsrfAsync(this HttpClient client)
    {
        var body = await client.GetFromJsonAsync<JsonObject>("/api/auth/csrf-token");
        return body!["token"]!.GetValue<string>();
    }

    public static async Task<HttpResponseMessage> SendWithCsrfAsync(
        this HttpClient client, HttpMethod method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null) request.Content = JsonContent.Create(body);
        request.Headers.Add(CsrfHeader, await client.CsrfAsync());
        return await client.SendAsync(request);
    }
    public static async Task<HttpClient> LoginAsync(this WebApplicationFactory<Program> factory, string userName, string password)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { userName, password });
        if (!response.IsSuccessStatusCode)
        {
            client.Dispose();
            throw new InvalidOperationException("Study login failed (credentials omitted).");
        }
        return client;
    }
}