using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

using ChronicleOfHeros.AccountManagement.Contracts;
using ChronicleOfHeros.AccountManagement.Keycloak.Application;
using ChronicleOfHeros.AccountManagement.Keycloak.Domain;

using Microsoft.Extensions.Logging;

namespace ChronicleOfHeros.AccountManagement.Keycloak.Infrastructure;

internal sealed partial class KeycloakAccountAdministration(
    HttpClient client,
    KeycloakAdministrationOptions options,
    ILogger<KeycloakAccountAdministration> logger) : IAccountAdministration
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
            await AuthenticateAsync(cancellationToken).ConfigureAwait(false);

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

            string password = GenerateTemporaryPassword();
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

    public async Task<UserListResult> ListAsync(CancellationToken cancellationToken)
    {
        try
        {
            await AuthenticateAsync(cancellationToken).ConfigureAwait(false);
            List<UserSummary> users = [];
            const int pageSize = 100;
            for (int first = 0; ; first += pageSize)
            {
                using HttpResponseMessage response = await client.GetAsync(
                    new Uri($"{AdminPath}/users?first={first}&max={pageSize}&briefRepresentation=false", UriKind.Relative),
                    cancellationToken).ConfigureAwait(false);
                _ = response.EnsureSuccessStatusCode();
                using JsonDocument page = await ReadJsonAsync(response, cancellationToken).ConfigureAwait(false);
                JsonElement accounts = RequireJsonKind(page.RootElement, JsonValueKind.Array);
                foreach (JsonElement user in accounts.EnumerateArray())
                {
                    _ = RequireJsonKind(user, JsonValueKind.Object);
                    if (user.TryGetProperty("serviceAccountClientId", out _))
                    {
                        continue;
                    }

                    string id = ReadRequiredString(user, "id");
                    string username = ReadRequiredString(user, "username");
                    bool enabled = ReadRequiredProperty(user, "enabled").ValueKind switch
                    {
                        JsonValueKind.True => true,
                        JsonValueKind.False => false,
                        _ => throw new JsonException("Keycloak returned a non-boolean enabled status."),
                    };
                    bool setupPending = user.TryGetProperty("requiredActions", out JsonElement actions)
                        && RequireJsonKind(actions, JsonValueKind.Array).GetArrayLength() > 0;
                    using HttpResponseMessage rolesResponse = await GetRolesResponseAsync(id, cancellationToken).ConfigureAwait(false);
                    _ = rolesResponse.EnsureSuccessStatusCode();
                    using JsonDocument roles = await ReadJsonAsync(rolesResponse, cancellationToken).ConfigureAwait(false);
                    string[] names = [.. ReadRoles(roles).Select(role => role.Name)];
                    users.Add(new(id, username, enabled, setupPending,
                        names.Contains("Player", StringComparer.Ordinal), names.Contains("Operator", StringComparer.Ordinal)));
                }

                if (accounts.GetArrayLength() < pageSize)
                {
                    break;
                }
            }

            return new(UserManagementStatus.Succeeded, users.OrderBy(user => user.Username, StringComparer.OrdinalIgnoreCase).ToArray());
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or OperationCanceledException)
        {
            LogAdministrationFailure(logger, "list", exception.GetType().Name);
            return new(UserManagementStatus.Failed);
        }
    }

    public async Task<UserManagementStatus> UpdateAsync(UpdateUserRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await AuthenticateAsync(cancellationToken).ConfigureAwait(false);
            using HttpResponseMessage rolesResponse = await GetRolesResponseAsync(request.UserId, cancellationToken).ConfigureAwait(false);
            if (rolesResponse.StatusCode == HttpStatusCode.NotFound)
            {
                return UserManagementStatus.NotFound;
            }

            _ = rolesResponse.EnsureSuccessStatusCode();
            using JsonDocument rolesDocument = await ReadJsonAsync(rolesResponse, cancellationToken).ConfigureAwait(false);
            (string Name, JsonElement Role)[] currentRoles = [.. ReadRoles(rolesDocument)];
            foreach ((string name, bool selected) in new[] { ("Player", request.Player), ("Operator", request.Operator) })
            {
                JsonElement? assigned = currentRoles.Where(role => role.Name == name)
                    .Select(role => (JsonElement?)role.Role).FirstOrDefault();
                if (selected == assigned.HasValue)
                {
                    continue;
                }

                JsonElement role;
                if (assigned.HasValue)
                {
                    role = assigned.Value;
                }
                else
                {
                    using HttpResponseMessage roleResponse = await client.GetAsync(
                        new Uri($"{AdminPath}/roles/{name}", UriKind.Relative), cancellationToken).ConfigureAwait(false);
                    _ = roleResponse.EnsureSuccessStatusCode();
                    using JsonDocument roleDocument = await ReadJsonAsync(roleResponse, cancellationToken).ConfigureAwait(false);
                    role = roleDocument.RootElement.Clone();
                }

                using HttpRequestMessage change = new(selected ? HttpMethod.Post : HttpMethod.Delete,
                    $"{AdminPath}/users/{Uri.EscapeDataString(request.UserId)}/role-mappings/realm")
                {
                    Content = JsonContent.Create(new[] { role }),
                };
                using HttpResponseMessage changeResponse = await client.SendAsync(change, cancellationToken).ConfigureAwait(false);
                if (changeResponse.StatusCode == HttpStatusCode.NotFound)
                {
                    return UserManagementStatus.NotFound;
                }

                _ = changeResponse.EnsureSuccessStatusCode();
            }

            string userPath = $"{AdminPath}/users/{Uri.EscapeDataString(request.UserId)}";
            using HttpResponseMessage userResponse = await client.GetAsync(
                new Uri(userPath, UriKind.Relative), cancellationToken).ConfigureAwait(false);
            if (userResponse.StatusCode == HttpStatusCode.NotFound)
            {
                return UserManagementStatus.NotFound;
            }

            _ = userResponse.EnsureSuccessStatusCode();
            JsonObject user = await userResponse.Content.ReadFromJsonAsync<JsonObject>(cancellationToken).ConfigureAwait(false)
                ?? throw new JsonException("Keycloak returned an empty account.");
            user["enabled"] = request.Enabled;
            using HttpResponseMessage response = await client.PutAsJsonAsync(
                userPath, user, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return UserManagementStatus.NotFound;
            }

            _ = response.EnsureSuccessStatusCode();
            return UserManagementStatus.Succeeded;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or OperationCanceledException)
        {
            LogAdministrationFailure(logger, "update", exception.GetType().Name);
            return UserManagementStatus.Failed;
        }
    }

    public async Task<UserManagementStatus> DeleteAsync(string userId, CancellationToken cancellationToken)
    {
        try
        {
            await AuthenticateAsync(cancellationToken).ConfigureAwait(false);
            using HttpResponseMessage response = await client.DeleteAsync(
                new Uri($"{AdminPath}/users/{Uri.EscapeDataString(userId)}", UriKind.Relative), cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return UserManagementStatus.NotFound;
            }

            _ = response.EnsureSuccessStatusCode();
            return UserManagementStatus.Succeeded;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or OperationCanceledException)
        {
            LogAdministrationFailure(logger, "delete", exception.GetType().Name);
            return UserManagementStatus.Failed;
        }
    }

    public async Task<ResetPasswordResult> ResetPasswordAsync(string userId, CancellationToken cancellationToken)
    {
        try
        {
            await AuthenticateAsync(cancellationToken).ConfigureAwait(false);
            string userPath = $"{AdminPath}/users/{Uri.EscapeDataString(userId)}";
            using HttpResponseMessage userResponse = await client.GetAsync(
                new Uri(userPath, UriKind.Relative), cancellationToken).ConfigureAwait(false);
            if (userResponse.StatusCode == HttpStatusCode.NotFound)
            {
                return new(UserManagementStatus.NotFound);
            }

            _ = userResponse.EnsureSuccessStatusCode();
            using JsonDocument user = await ReadJsonAsync(userResponse, cancellationToken).ConfigureAwait(false);
            string username = ReadRequiredString(user.RootElement, "username");
            string password = GenerateTemporaryPassword();
            using HttpResponseMessage response = await client.PutAsJsonAsync(
                $"{userPath}/reset-password", new { type = "password", value = password, temporary = true },
                cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new(UserManagementStatus.NotFound);
            }

            _ = response.EnsureSuccessStatusCode();
            return new(UserManagementStatus.Succeeded, username, password);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or OperationCanceledException)
        {
            LogAdministrationFailure(logger, "reset password", exception.GetType().Name);
            return new(UserManagementStatus.Failed);
        }
    }

    private static string GenerateTemporaryPassword() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    private Task<HttpResponseMessage> GetRolesResponseAsync(string userId, CancellationToken cancellationToken)
        => client.GetAsync(
            new Uri($"{AdminPath}/users/{Uri.EscapeDataString(userId)}/role-mappings/realm", UriKind.Relative),
            cancellationToken);

    private static IEnumerable<(string Name, JsonElement Role)> ReadRoles(JsonDocument document)
        => RequireJsonKind(document.RootElement, JsonValueKind.Array).EnumerateArray()
            .Select(role => (ReadRequiredString(role, "name"), role));

    private static string ReadRequiredString(JsonElement element, string name)
    {
        string? value = RequireJsonKind(ReadRequiredProperty(element, name), JsonValueKind.String).GetString();
        return !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new JsonException($"Keycloak returned an empty '{name}' property.");
    }

    private static JsonElement ReadRequiredProperty(JsonElement element, string name)
        => RequireJsonKind(element, JsonValueKind.Object).TryGetProperty(name, out JsonElement value)
            ? value
            : throw new JsonException($"Keycloak did not return the '{name}' property.");

    private static JsonElement RequireJsonKind(JsonElement element, JsonValueKind kind)
        => element.ValueKind == kind
            ? element
            : throw new JsonException($"Keycloak returned an unexpected JSON type; expected {kind}.");

    [LoggerMessage(Level = LogLevel.Error, Message = "Keycloak account administration failed during {Operation} ({FailureType}). Changes may have partially applied.")]
    private static partial void LogAdministrationFailure(ILogger logger, string operation, string failureType);

    private async Task AuthenticateAsync(CancellationToken cancellationToken)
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
