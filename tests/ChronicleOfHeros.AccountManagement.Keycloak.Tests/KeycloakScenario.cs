using System.Net;

using ChronicleOfHeros.AccountManagement.Contracts;
using ChronicleOfHeros.AccountManagement.Keycloak.DependencyInjection;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ChronicleOfHeros.AccountManagement.Keycloak.Tests;

internal sealed class KeycloakScenario : HttpMessageHandler
{
    internal const string AdminPath = "/admin/realms/chronicleofheroes";
    internal const string TokenPath = "/realms/chronicleofheroes/protocol/openid-connect/token";
    private const string Token = "test-access-token";
    private readonly Queue<Step> _steps = new();

    internal void Expect(HttpMethod method, string path, HttpStatusCode status,
        Action<string>? inspectBody = null, object? json = null, string? location = null)
        => _steps.Enqueue(new(method, path, status, inspectBody, json, location));

    internal void ExpectToken()
        => Expect(HttpMethod.Post, TokenPath, HttpStatusCode.OK, body =>
        {
            Assert.Contains("grant_type=client_credentials", body, StringComparison.Ordinal);
            Assert.Contains("client_id=chronicleofheroes-account-management", body, StringComparison.Ordinal);
            Assert.Contains("client_secret=test-secret", body, StringComparison.Ordinal);
        }, new { access_token = Token });

    internal async Task<TResult> RunAsync<TResult>(Func<IUserAdministration, Task<TResult>> operation)
    {
        HostApplicationBuilder builder = new(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.Configuration["KeycloakAdministration:ClientSecret"] = "test-secret";
        _ = builder.Services.ConfigureHttpClientDefaults(client =>
            client.ConfigurePrimaryHttpMessageHandler(() => this).AddStandardResilienceHandler());
        _ = builder.AddAccountManagement(options => options.EnableKeycloakAdministration());
        using ServiceProvider services = builder.Services.BuildServiceProvider();
        using IServiceScope scope = services.CreateScope();

        TResult result = await operation(scope.ServiceProvider.GetRequiredService<IUserAdministration>()).ConfigureAwait(false);
        Assert.Empty(_steps);
        return result;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Assert.True(_steps.TryDequeue(out Step? step), $"Unexpected request: {request.Method} {request.RequestUri}");
        Assert.Equal(step.Method, request.Method);
        Assert.NotNull(request.RequestUri);
        Assert.Equal("https", request.RequestUri.Scheme);
        Assert.Equal("keycloak", request.RequestUri.Host);
        Assert.Equal(step.Path, request.RequestUri.PathAndQuery);
        if (step.Path.StartsWith(AdminPath, StringComparison.Ordinal))
        {
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal(Token, request.Headers.Authorization?.Parameter);
        }

        if (step.InspectBody is not null)
        {
            Assert.NotNull(request.Content);
            step.InspectBody(await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        }

        HttpResponseMessage response = new(step.Status);
        if (step.Json is not null)
        {
            response.Content = JsonContent.Create(step.Json);
        }

        if (step.Location is not null)
        {
            response.Headers.Location = new Uri(step.Location, UriKind.Relative);
        }

        return response;
    }

    private sealed record Step(HttpMethod Method, string Path, HttpStatusCode Status,
        Action<string>? InspectBody, object? Json, string? Location);
}
