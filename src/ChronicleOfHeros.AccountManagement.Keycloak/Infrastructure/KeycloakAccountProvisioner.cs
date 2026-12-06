using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

using ChronicleOfHeros.AccountManagement.Contracts;
using ChronicleOfHeros.AccountManagement.Keycloak.Application;
using ChronicleOfHeros.AccountManagement.Keycloak.Domain;

using Microsoft.Extensions.Logging;

namespace ChronicleOfHeros.AccountManagement.Keycloak.Infrastructure;

internal sealed partial class KeycloakAccountProvisioner(
    HttpClient client,
    KeycloakAdministrationOptions options,
    ILogger<KeycloakAccountProvisioner> logger) : IAccountProvisioner
{
    private const string AdminPath = "/admin/realms/chronicleofheroes";
    private static readonly string[] PasswordRequiredActions = ["UPDATE_PASSWORD"];
    private static readonly JsonSerializerOptions CreationJsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task<CreateUserResult> CreateAsync(NewAccount account, CancellationToken cancellationToken)
    {
        string? userId = null;
        string operation = "authenticate";
        try
        {
            using FormUrlEncodedContent tokenRequest = new(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = "chronicleofheroes-account-management",
                ["client_secret"] = options.ClientSecret,
            });
            using HttpResponseMessage tokenResponse = await client.PostAsync(
                new Uri("/realms/chronicleofheroes/protocol/openid-connect/token", UriKind.Relative), tokenRequest, cancellationToken).ConfigureAwait(false);
            _ = tokenResponse.EnsureSuccessStatusCode();
            using JsonDocument token = await ReadJsonAsync(tokenResponse, cancellationToken).ConfigureAwait(false);
            if (token.RootElement.ValueKind != JsonValueKind.Object
                || !token.RootElement.TryGetProperty("access_token", out JsonElement accessToken)
                || accessToken.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(accessToken.GetString()))
            {
                throw new JsonException("Keycloak did not return an access token.");
            }

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.GetString());

            List<JsonElement> roles = [];
            operation = "resolve roles";
            foreach (string role in SelectedRoles(account))
            {
                using HttpResponseMessage roleResponse = await client.GetAsync(
                    new Uri($"{AdminPath}/roles/{role}", UriKind.Relative), cancellationToken).ConfigureAwait(false);
                _ = roleResponse.EnsureSuccessStatusCode();
                using JsonDocument roleDocument = await ReadJsonAsync(roleResponse, cancellationToken).ConfigureAwait(false);
                if (roleDocument.RootElement.ValueKind != JsonValueKind.Object)
                {
                    throw new JsonException("Keycloak did not return a realm role.");
                }
                roles.Add(roleDocument.RootElement.Clone());
            }

            string password = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            operation = "create disabled account";
            using HttpResponseMessage createResponse = await client.PostAsJsonAsync($"{AdminPath}/users", new
            {
                username = account.Username,
                firstName = account.FirstName,
                lastName = account.LastName,
                enabled = false,
                requiredActions = PasswordRequiredActions,
                credentials = new[] { new { type = "password", value = password, temporary = true } },
            }, CreationJsonOptions, cancellationToken).ConfigureAwait(false);
            if (createResponse.StatusCode == HttpStatusCode.Conflict)
            {
                return new(CreateUserStatus.UsernameExists);
            }

            if (createResponse.StatusCode == HttpStatusCode.BadRequest)
            {
                return new(CreateUserStatus.InvalidInput);
            }

            _ = createResponse.EnsureSuccessStatusCode();
            Uri location = createResponse.Headers.Location
                ?? throw new JsonException("Keycloak did not return the created account location.");
            string createdId = location.OriginalString.TrimEnd('/').Split('/')[^1];
            if (!Guid.TryParse(createdId, out _))
            {
                throw new JsonException("Keycloak returned an invalid account identifier.");
            }
            userId = createdId;

            if (roles.Count > 0)
            {
                operation = "assign roles";
                using HttpResponseMessage roleResponse = await client.PostAsJsonAsync(
                    $"{AdminPath}/users/{userId}/role-mappings/realm", roles, cancellationToken).ConfigureAwait(false);
                _ = roleResponse.EnsureSuccessStatusCode();
            }

            operation = "enable account";
            using HttpResponseMessage enableResponse = await client.PutAsJsonAsync(
                $"{AdminPath}/users/{userId}", new { enabled = true }, cancellationToken).ConfigureAwait(false);
            _ = enableResponse.EnsureSuccessStatusCode();
            return new(CreateUserStatus.Created, account.Username, password);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or OperationCanceledException)
        {
            // Never log response bodies or request payloads: they may contain credentials.
            LogProvisioningFailure(logger, exception.GetType().Name, operation,
                exception is HttpRequestException httpException ? (int?)httpException.StatusCode : null);
            if (userId is not null)
            {
                await CleanupAsync(userId).ConfigureAwait(false);
            }

            return new(CreateUserStatus.ProvisioningFailed);
        }
    }

    private async Task CleanupAsync(string userId)
    {
        using CancellationTokenSource cleanup = new(TimeSpan.FromSeconds(15));
        try
        {
            using HttpResponseMessage response = await client.DeleteAsync(
                new Uri($"{AdminPath}/users/{userId}", UriKind.Relative), cleanup.Token).ConfigureAwait(false);
            _ = response.EnsureSuccessStatusCode();
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            LogCleanupFailure(logger, exception.GetType().Name, userId);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Keycloak account provisioning failed during {Operation} ({FailureType}, HTTP {StatusCode}). An incomplete account may require administrator cleanup.")]
    private static partial void LogProvisioningFailure(ILogger logger, string failureType, string operation, int? statusCode);

    [LoggerMessage(Level = LogLevel.Error, Message = "Keycloak incomplete-account cleanup failed ({FailureType}) for account {AccountId}. Administrator intervention is required.")]
    private static partial void LogCleanupFailure(ILogger logger, string failureType, string accountId);

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static IEnumerable<string> SelectedRoles(NewAccount account)
    {
        if (account.Player)
        {
            yield return "Player";
        }

        if (account.Operator)
        {
            yield return "Operator";
        }
    }
}
