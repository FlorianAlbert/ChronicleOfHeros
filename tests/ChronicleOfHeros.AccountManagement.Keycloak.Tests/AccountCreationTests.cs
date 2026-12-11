using System.Net;
using System.Text.Json;

using ChronicleOfHeros.AccountManagement.Contracts;
using ChronicleOfHeros.AccountManagement.Keycloak.DependencyInjection;

using Microsoft.Extensions.Hosting;

using static ChronicleOfHeros.AccountManagement.Keycloak.Tests.KeycloakScenario;

namespace ChronicleOfHeros.AccountManagement.Keycloak.Tests;

/// <summary>Verifies account provisioning through the registered capability.</summary>
public sealed class AccountCreationTests
{
    private const string UsersPath = AdminPath + "/users";
    private const string UserPath = UsersPath + "/2c790c07-0427-472e-ab64-5d54d809470b";

    /// <summary>Startup rejects a missing or blank Keycloak administration secret.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void AdministrationSecretIsRequiredAtStartup(string? secret)
    {
        HostApplicationBuilder builder = new(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.Configuration["KeycloakAdministration:ClientSecret"] = secret;

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            builder.AddAccountManagement(options => options.EnableKeycloakAdministration()));

        Assert.Contains("KeycloakAdministration:ClientSecret", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Invalid usernames are rejected without contacting the identity provider.</summary>
    [Theory]
    [InlineData("  ab  ")]
    [InlineData("ab cd")]
    [InlineData("ab\0cd")]
    public async Task InvalidUsernameDoesNotContactKeycloak(string username)
    {
        using KeycloakScenario keycloak = new();

        CreateUserResult result = await keycloak.RunAsync(users =>
            users.CreateAsync(new(username, null, null, true, false), TestContext.Current.CancellationToken));

        Assert.Equal(new(CreateUserStatus.InvalidInput), result);
    }

    /// <summary>All role combinations provision a disabled user before enabling sign-in.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task CreatesDisabledAccountBeforeAssigningRolesAndEnabling(bool player, bool @operator)
    {
        using KeycloakScenario keycloak = new();
        List<string> roles = [];
        if (player)
        {
            roles.Add("Player");
        }

        if (@operator)
        {
            roles.Add("Operator");
        }

        keycloak.ExpectToken();
        foreach (string role in roles)
        {
            keycloak.Expect(HttpMethod.Get, $"{AdminPath}/roles/{role}", HttpStatusCode.OK,
                json: new { id = $"{role}-id", name = role });
        }

        string? submittedPassword = null;
        keycloak.Expect(HttpMethod.Post, UsersPath, HttpStatusCode.Created, body =>
        {
            using JsonDocument json = JsonDocument.Parse(body);
            JsonElement user = json.RootElement;
            Assert.Equal("new-user", user.GetProperty("username").GetString());
            Assert.Equal("Ada", user.GetProperty("firstName").GetString());
            Assert.False(user.TryGetProperty("lastName", out _));
            Assert.False(user.TryGetProperty("email", out _));
            Assert.False(user.GetProperty("enabled").GetBoolean());
            Assert.Equal("UPDATE_PASSWORD", Assert.Single(user.GetProperty("requiredActions").EnumerateArray()).GetString());
            JsonElement credential = Assert.Single(user.GetProperty("credentials").EnumerateArray());
            Assert.Equal("password", credential.GetProperty("type").GetString());
            Assert.True(credential.GetProperty("temporary").GetBoolean());
            submittedPassword = credential.GetProperty("value").GetString();
        }, location: UserPath);

        if (roles.Count > 0)
        {
            keycloak.Expect(HttpMethod.Post, $"{UserPath}/role-mappings/realm", HttpStatusCode.NoContent, body =>
            {
                using JsonDocument json = JsonDocument.Parse(body);
                Assert.Equal(roles.Select(role => $"{role}-id"),
                    json.RootElement.EnumerateArray().Select(role => role.GetProperty("id").GetString()));
            });
        }

        keycloak.Expect(HttpMethod.Put, UserPath, HttpStatusCode.NoContent, body =>
        {
            using JsonDocument json = JsonDocument.Parse(body);
            Assert.True(json.RootElement.GetProperty("enabled").GetBoolean());
        });

        CreateUserResult result = await keycloak.RunAsync(users =>
            users.CreateAsync(new("  new-user  ", " Ada ", " ", player, @operator), TestContext.Current.CancellationToken));

        Assert.Equal(CreateUserStatus.Created, result.Status);
        Assert.Equal("new-user", result.Username);
        Assert.NotNull(result.TemporaryPassword);
        Assert.Matches(@"\A[0-9A-Fa-f]{32}\z", result.TemporaryPassword);
        Assert.Equal(submittedPassword, result.TemporaryPassword);
        Assert.DoesNotContain(result.TemporaryPassword, result.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Keycloak rejections are mapped without disclosing any credential.</summary>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, CreateUserStatus.InvalidInput)]
    [InlineData(HttpStatusCode.Conflict, CreateUserStatus.UsernameExists)]
    public async Task RejectedCreationReturnsNoCredential(HttpStatusCode responseStatus, CreateUserStatus expected)
    {
        using KeycloakScenario keycloak = new();
        keycloak.ExpectToken();
        keycloak.Expect(HttpMethod.Post, UsersPath, responseStatus);

        CreateUserResult result = await keycloak.RunAsync(users =>
            users.CreateAsync(new("new-user", null, null, false, false), TestContext.Current.CancellationToken));

        Assert.Equal(new(expected), result);
    }

    /// <summary>Failed provisioning cleans up without retrying the mutation or returning credentials.</summary>
    [Fact]
    public async Task FailedEnableDeletesTheNewAccount()
    {
        using KeycloakScenario keycloak = new();
        keycloak.ExpectToken();
        keycloak.Expect(HttpMethod.Post, UsersPath, HttpStatusCode.Created, location: UserPath);
        keycloak.Expect(HttpMethod.Put, UserPath, HttpStatusCode.ServiceUnavailable);
        keycloak.Expect(HttpMethod.Delete, UserPath, HttpStatusCode.NoContent);

        CreateUserResult result = await keycloak.RunAsync(users =>
            users.CreateAsync(new("new-user", null, null, false, false), TestContext.Current.CancellationToken));

        Assert.Equal(new(CreateUserStatus.ProvisioningFailed), result);
    }
}
