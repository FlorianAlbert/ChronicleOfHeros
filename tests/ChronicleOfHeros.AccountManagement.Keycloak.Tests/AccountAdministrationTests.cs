using System.Net;
using System.Text.Json;

using ChronicleOfHeros.AccountManagement.Contracts;

using static ChronicleOfHeros.AccountManagement.Keycloak.Tests.KeycloakScenario;

namespace ChronicleOfHeros.AccountManagement.Keycloak.Tests;

/// <summary>Verifies account listing and mutations through the registered capability.</summary>
public sealed class AccountAdministrationTests
{
    private const string UsersPath = AdminPath + "/users";
    private const string UserPath = UsersPath + "/target";
    private const string RolesPath = UserPath + "/role-mappings/realm";
    private static readonly string[] SetupActions = ["UPDATE_PASSWORD"];

    /// <summary>Listing includes later pages, excludes service accounts, and maps setup and roles.</summary>
    [Fact]
    public async Task ListsAllPagesWithSortedUserSummaries()
    {
        using KeycloakScenario keycloak = new();
        keycloak.ExpectToken();
        object[] firstPage =
        [
            new { id = "z", username = "Zed", enabled = false, requiredActions = SetupActions },
            .. Enumerable.Range(1, 99).Select(index => new { serviceAccountClientId = $"service-{index}" }),
        ];
        keycloak.Expect(HttpMethod.Get, $"{UsersPath}?first=0&max=100&briefRepresentation=false", HttpStatusCode.OK, json: firstPage);
        keycloak.Expect(HttpMethod.Get, $"{UsersPath}/z/role-mappings/realm", HttpStatusCode.OK,
            json: new[] { new { name = "Player" }, new { name = "unrelated" } });
        keycloak.Expect(HttpMethod.Get, $"{UsersPath}?first=100&max=100&briefRepresentation=false", HttpStatusCode.OK,
            json: new[] { new { id = "a", username = "ada", enabled = true } });
        keycloak.Expect(HttpMethod.Get, $"{UsersPath}/a/role-mappings/realm", HttpStatusCode.OK,
            json: new[] { new { name = "Operator" } });

        UserListResult result = await keycloak.RunAsync(users => users.ListAsync(TestContext.Current.CancellationToken));

        Assert.Equal(UserManagementStatus.Succeeded, result.Status);
        Assert.NotNull(result.Users);
        Assert.Equal(
            [new("a", "ada", true, false, false, true), new("z", "Zed", false, true, true, false)],
            result.Users);
    }

    /// <summary>A malformed user representation reports an explicit failure rather than a partial list.</summary>
    [Fact]
    public async Task MalformedUserFailsListingWithoutReturningEarlierUsers()
    {
        using KeycloakScenario keycloak = new();
        keycloak.ExpectToken();
        keycloak.Expect(HttpMethod.Get, $"{UsersPath}?first=0&max=100&briefRepresentation=false", HttpStatusCode.OK,
            json: new object[] { new { id = "a", username = "ada", enabled = true }, new { id = "b", enabled = true } });
        keycloak.Expect(HttpMethod.Get, $"{UsersPath}/a/role-mappings/realm", HttpStatusCode.OK, json: Array.Empty<object>());

        UserListResult result = await keycloak.RunAsync(users => users.ListAsync(TestContext.Current.CancellationToken));

        Assert.Equal(new(UserManagementStatus.Failed), result);
    }

    /// <summary>An Operator cannot disable themselves or remove their own Operator role.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task ProtectsOperatorsFromLockingThemselvesOut(bool enabled, bool @operator)
    {
        using KeycloakScenario keycloak = new();

        UserManagementStatus result = await keycloak.RunAsync(users =>
            users.UpdateAsync("target", new("target", true, @operator, enabled), TestContext.Current.CancellationToken));

        Assert.Equal(UserManagementStatus.SelfProtected, result);
    }

    /// <summary>An Operator cannot delete their own account.</summary>
    [Fact]
    public async Task ProtectsOperatorsFromDeletingThemselves()
    {
        using KeycloakScenario keycloak = new();

        UserManagementStatus result = await keycloak.RunAsync(users =>
            users.DeleteAsync("target", "target", TestContext.Current.CancellationToken));

        Assert.Equal(UserManagementStatus.SelfProtected, result);
    }

    /// <summary>Updates only the selected application roles and preserves the user representation.</summary>
    [Fact]
    public async Task UpdatesBothRoleSelectionsAndEnabledStatus()
    {
        using KeycloakScenario keycloak = new();
        keycloak.ExpectToken();
        keycloak.Expect(HttpMethod.Get, RolesPath, HttpStatusCode.OK,
            json: new[] { new { id = "player-id", name = "Player" }, new { id = "other-id", name = "unrelated" } });
        keycloak.Expect(HttpMethod.Delete, RolesPath, HttpStatusCode.NoContent, body => AssertOnlyRole(body, "player-id"));
        keycloak.Expect(HttpMethod.Get, $"{AdminPath}/roles/Operator", HttpStatusCode.OK,
            json: new { id = "operator-id", name = "Operator" });
        keycloak.Expect(HttpMethod.Post, RolesPath, HttpStatusCode.NoContent, body => AssertOnlyRole(body, "operator-id"));
        keycloak.Expect(HttpMethod.Get, UserPath, HttpStatusCode.OK,
            json: new { username = "target-user", enabled = true, requiredActions = SetupActions });
        keycloak.Expect(HttpMethod.Put, UserPath, HttpStatusCode.NoContent, body =>
        {
            using JsonDocument json = JsonDocument.Parse(body);
            JsonElement user = json.RootElement;
            Assert.Equal("target-user", user.GetProperty("username").GetString());
            Assert.Equal("UPDATE_PASSWORD", Assert.Single(user.GetProperty("requiredActions").EnumerateArray()).GetString());
            Assert.False(user.GetProperty("enabled").GetBoolean());
        });

        UserManagementStatus result = await UpdateAsync(keycloak);

        Assert.Equal(UserManagementStatus.Succeeded, result);
    }

    /// <summary>A malformed role response must fail without performing any mutations.</summary>
    [Fact]
    public async Task MalformedRolesFailUpdate()
    {
        using KeycloakScenario keycloak = new();
        keycloak.ExpectToken();
        keycloak.Expect(HttpMethod.Get, RolesPath, HttpStatusCode.OK, json: new { error = "unexpected shape" });

        Assert.Equal(UserManagementStatus.Failed, await UpdateAsync(keycloak));
    }

    /// <summary>Only a missing account, not a missing realm role, is reported as not found.</summary>
    [Theory]
    [InlineData(true, UserManagementStatus.NotFound)]
    [InlineData(false, UserManagementStatus.Failed)]
    public async Task UpdateDistinguishesMissingAccountFromMissingRealmRole(bool accountMissing, UserManagementStatus expected)
    {
        using KeycloakScenario keycloak = new();
        keycloak.ExpectToken();
        if (accountMissing)
        {
            keycloak.Expect(HttpMethod.Get, RolesPath, HttpStatusCode.NotFound);
        }
        else
        {
            keycloak.Expect(HttpMethod.Get, RolesPath, HttpStatusCode.OK, json: Array.Empty<object>());
            keycloak.Expect(HttpMethod.Get, $"{AdminPath}/roles/Operator", HttpStatusCode.NotFound);
        }

        Assert.Equal(expected, await UpdateAsync(keycloak));
    }

    /// <summary>Deletion reports whether the account was deleted or already missing.</summary>
    [Theory]
    [InlineData(HttpStatusCode.NoContent, UserManagementStatus.Succeeded)]
    [InlineData(HttpStatusCode.NotFound, UserManagementStatus.NotFound)]
    public async Task DeleteMapsTheUserEndpointOutcome(HttpStatusCode responseStatus, UserManagementStatus expected)
    {
        using KeycloakScenario keycloak = new();
        keycloak.ExpectToken();
        keycloak.Expect(HttpMethod.Delete, UserPath, responseStatus);

        Assert.Equal(expected, await DeleteAsync(keycloak));
    }

    /// <summary>A missing token endpoint is a provider failure, not a missing account.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingTokenEndpointFailsMutations(bool delete)
    {
        using KeycloakScenario keycloak = new();
        keycloak.Expect(HttpMethod.Post, TokenPath, HttpStatusCode.NotFound);
        Assert.Equal(UserManagementStatus.Failed, delete ? await DeleteAsync(keycloak) : await UpdateAsync(keycloak));
    }

    private static Task<UserManagementStatus> UpdateAsync(KeycloakScenario keycloak) => keycloak.RunAsync(users =>
        users.UpdateAsync("operator", new("target", false, true, false), TestContext.Current.CancellationToken));

    private static Task<UserManagementStatus> DeleteAsync(KeycloakScenario keycloak) => keycloak.RunAsync(users =>
        users.DeleteAsync("operator", "target", TestContext.Current.CancellationToken));

    private static void AssertOnlyRole(string body, string expectedId)
    {
        using JsonDocument json = JsonDocument.Parse(body);
        Assert.Equal(expectedId, Assert.Single(json.RootElement.EnumerateArray()).GetProperty("id").GetString());
    }
}
