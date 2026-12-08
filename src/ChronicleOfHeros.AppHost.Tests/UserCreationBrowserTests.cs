using System.Net;
using System.Text.Json;

using Microsoft.Playwright;

namespace ChronicleOfHeros.AppHost.Tests;

/// <summary>Verifies Operator-mediated enrollment against the real identity provider.</summary>
/// <param name="fixture">The isolated distributed application.</param>
[Collection("AppHost integration")]
public sealed class UserCreationBrowserTests(LandingPageFixture fixture) : IClassFixture<LandingPageFixture>
{
    private static readonly int[] ViewportWidths = [320, 390, 1280];

#pragma warning disable CA1707 // Identifiers should not contain underscores

    /// <summary>Verifies all independent role combinations, one-time credentials, and mandatory password replacement.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task Operator_creates_users_with_independent_roles_and_one_time_credentials()
    {
        await fixture.WithPublicPageAsync(async (page, origin) =>
        {
            _ = await page.GotoAsync(origin.AbsoluteUri).ConfigureAwait(false);
            await SignInAsync(page, fixture.BootstrapUsername, fixture.BootstrapPassword).ConfigureAwait(false);
            string operatorPassword = Guid.NewGuid().ToString("N");
            await ChangePasswordAsync(page, operatorPassword).ConfigureAwait(false);
            await CompleteProfileAsync(page, "Test", "Operator").ConfigureAwait(false);
            await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Users", Exact = true }))
                .ToBeVisibleAsync().ConfigureAwait(false);
            await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Create user", Exact = true }))
                .ToHaveCountAsync(0).ConfigureAwait(false);

            using HttpClient admin = await fixture.CreateKeycloakAdministrationClientAsync().ConfigureAwait(false);
            await VerifySelfProtectionAsync(page, origin, admin).ConfigureAwait(false);
            await page.GetByRole(AriaRole.Link, new() { Name = "Create user", Exact = true }).ClickAsync().ConfigureAwait(false);
            IResponse? creationPage = await page.GotoAsync(new Uri(origin, "/users/create").AbsoluteUri).ConfigureAwait(false);
            Assert.NotNull(creationPage);
            Assert.Contains("no-store", (await creationPage.AllHeadersAsync().ConfigureAwait(false))["cache-control"], StringComparison.Ordinal);
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }))
                .ToBeEnabledAsync().ConfigureAwait(false);
            string paperColor = await page.Locator(".application-header")
                .EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor").ConfigureAwait(false);
            await Assertions.Expect(page.Locator(".account-creation-page")).ToHaveCSSAsync("background-color", paperColor).ConfigureAwait(false);
            string buttonColor = await page.GetByRole(AriaRole.Button, new() { Name = "Sign out", Exact = true })
                .EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor").ConfigureAwait(false);
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }))
                .ToHaveCSSAsync("background-color", buttonColor).ConfigureAwait(false);
            foreach (int width in ViewportWidths)
            {
                await page.SetViewportSizeAsync(width, 900).ConfigureAwait(false);
                Assert.True(await page.Locator(".account-creation").EvaluateAsync<bool>(
                    "element => [element, ...element.querySelectorAll('input, button')].every(item => { const rect = item.getBoundingClientRect(); return rect.left >= 0 && rect.right <= window.innerWidth; })")
                    .ConfigureAwait(false), $"The account-creation form overflows at {width}px.");
            }
            await page.GetByLabel("Username", new() { Exact = true }).FillAsync("invalid username").ConfigureAwait(false);
            await page.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }).ClickAsync().ConfigureAwait(false);
            await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Check the account details").ConfigureAwait(false);
            await Assertions.Expect(page.Locator("[data-temporary-password]")).ToHaveCountAsync(0).ConfigureAwait(false);

            await CreateDisposableUserAsync(page, origin).ConfigureAwait(false);
            Assert.True(await page.EvaluateAsync<bool>("() => Blazor.pauseCircuit()").ConfigureAwait(false));
            Assert.True(await page.EvaluateAsync<bool>("() => Blazor.resumeCircuit()").ConfigureAwait(false));
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }))
                .ToBeEnabledAsync().ConfigureAwait(false);
            await Assertions.Expect(page.Locator("[data-temporary-password]")).ToHaveCountAsync(0).ConfigureAwait(false);

            await CreateDisposableUserAsync(page, origin).ConfigureAwait(false);
            await page.GetByRole(AriaRole.Link, new() { Name = "ChronicleOfHeros", Exact = true }).ClickAsync().ConfigureAwait(false);
            await Assertions.Expect(page).ToHaveURLAsync(origin.AbsoluteUri).ConfigureAwait(false);
            await Assertions.Expect(page.Locator(".account-creation-page")).ToHaveCountAsync(0).ConfigureAwait(false);
            _ = await page.GoBackAsync().ConfigureAwait(false);
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }))
                .ToBeEnabledAsync().ConfigureAwait(false);
            await Assertions.Expect(page.Locator("[data-temporary-password]")).ToHaveCountAsync(0).ConfigureAwait(false);

            await CreateDisposableUserAsync(page, origin).ConfigureAwait(false);
            _ = await page.ReloadAsync().ConfigureAwait(false);
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }))
                .ToBeEnabledAsync().ConfigureAwait(false);
            await Assertions.Expect(page.Locator("[data-temporary-password]")).ToHaveCountAsync(0).ConfigureAwait(false);

            foreach ((bool player, bool @operator) in new[] { (true, false), (false, true), (true, true), (false, false) })
            {
                _ = await page.GotoAsync(new Uri(origin, "/users/create").AbsoluteUri).ConfigureAwait(false);
                await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }))
                    .ToBeEnabledAsync().ConfigureAwait(false);
                await Assertions.Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Player", Exact = true }))
                    .ToBeCheckedAsync().ConfigureAwait(false);
                await Assertions.Expect(page.GetByRole(AriaRole.Checkbox, new() { Name = "Operator", Exact = true }))
                    .Not.ToBeCheckedAsync().ConfigureAwait(false);
                await Assertions.Expect(page.GetByLabel("Email", new() { Exact = true })).ToHaveCountAsync(0).ConfigureAwait(false);
                string username = $"enrolled-{Guid.NewGuid():N}";
                await page.GetByLabel("Username", new() { Exact = true }).FillAsync(username).ConfigureAwait(false);
                if (@operator)
                {
                    await page.GetByLabel("First name (optional)").FillAsync(" New ").ConfigureAwait(false);
                }
                if (player && @operator)
                {
                    await page.GetByLabel("Last name (optional)").FillAsync(" User ").ConfigureAwait(false);
                }
                else
                {
                    await page.GetByLabel("Last name (optional)").FillAsync("   ").ConfigureAwait(false);
                }

                await page.GetByRole(AriaRole.Checkbox, new() { Name = "Player", Exact = true }).SetCheckedAsync(player).ConfigureAwait(false);
                await page.GetByRole(AriaRole.Checkbox, new() { Name = "Operator", Exact = true }).SetCheckedAsync(@operator).ConfigureAwait(false);
                await page.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }).ClickAsync().ConfigureAwait(false);
                await Assertions.Expect(page.Locator("[data-created-username]")).ToHaveTextAsync(username).ConfigureAwait(false);
                string temporaryPassword = await page.Locator("[data-temporary-password]").InnerTextAsync().ConfigureAwait(false);
                Assert.True(temporaryPassword.Length >= 24);

                using JsonDocument users = JsonDocument.Parse(await admin.GetStringAsync(new Uri(
                    $"/admin/realms/chronicleofheroes/users?username={username}&exact=true", UriKind.Relative)).ConfigureAwait(false));
                JsonElement account = Assert.Single(users.RootElement.EnumerateArray());
                Assert.False(account.TryGetProperty("email", out JsonElement email) && !string.IsNullOrEmpty(email.GetString()));
                Assert.Contains(account.GetProperty("requiredActions").EnumerateArray(), value => value.GetString() == "UPDATE_PASSWORD");
                string id = account.GetProperty("id").GetString()!;
                using JsonDocument roles = JsonDocument.Parse(await admin.GetStringAsync(new Uri(
                    $"/admin/realms/chronicleofheroes/users/{id}/role-mappings/realm/composite", UriKind.Relative)).ConfigureAwait(false));
                string?[] roleNames = [.. roles.RootElement.EnumerateArray().Select(role => role.GetProperty("name").GetString())];
                Assert.Equal(player, roleNames.Contains("Player", StringComparer.Ordinal));
                Assert.Equal(@operator, roleNames.Contains("Operator", StringComparer.Ordinal));
                if (player && @operator)
                {
                    Assert.Equal("New", account.GetProperty("firstName").GetString());
                    Assert.Equal("User", account.GetProperty("lastName").GetString());
                }
                else
                {
                    Assert.False(account.TryGetProperty("lastName", out JsonElement lastName) && !string.IsNullOrEmpty(lastName.GetString()));
                    if (@operator)
                    {
                        Assert.Equal("New", account.GetProperty("firstName").GetString());
                    }
                    else
                    {
                        Assert.False(account.TryGetProperty("firstName", out JsonElement firstName) && !string.IsNullOrEmpty(firstName.GetString()));
                    }
                }

                await page.GetByRole(AriaRole.Link, new() { Name = "Done", Exact = true }).ClickAsync().ConfigureAwait(false);
                await Assertions.Expect(page).ToHaveURLAsync(new Uri(origin, "/users").AbsoluteUri).ConfigureAwait(false);
                await Assertions.Expect(page.Locator($"[data-user-id='{id}']"))
                    .ToContainTextAsync("Setup pending").ConfigureAwait(false);
                await Assertions.Expect(page.Locator("[data-temporary-password]")).ToHaveCountAsync(0).ConfigureAwait(false);
                _ = await page.GoBackAsync().ConfigureAwait(false);
                await Assertions.Expect(page.Locator("[data-temporary-password]")).ToHaveCountAsync(0).ConfigureAwait(false);
                _ = await page.GotoAsync(new Uri(origin, "/users/create").AbsoluteUri).ConfigureAwait(false);
                await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }))
                    .ToBeEnabledAsync().ConfigureAwait(false);
                await page.GetByLabel("Username", new() { Exact = true }).FillAsync(username).ConfigureAwait(false);
                await page.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }).ClickAsync().ConfigureAwait(false);
                await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("already in use").ConfigureAwait(false);
                await Assertions.Expect(page.Locator("[data-temporary-password]")).ToHaveCountAsync(0).ConfigureAwait(false);

                await page.GetByRole(AriaRole.Button, new() { Name = "Sign out", Exact = true }).ClickAsync().ConfigureAwait(false);
                await SignInAsync(page, username, temporaryPassword).ConfigureAwait(false);
                await Assertions.Expect(page.Locator("#password-new")).ToBeVisibleAsync().ConfigureAwait(false);
                string newPassword = Guid.NewGuid().ToString("N");
                await ChangePasswordAsync(page, newPassword).ConfigureAwait(false);
                if (player && @operator)
                {
                    await Assertions.Expect(page.Locator("#firstName")).ToHaveCountAsync(0).ConfigureAwait(false);
                }
                else
                {
                    await Assertions.Expect(page.Locator("#firstName")).ToHaveValueAsync(@operator ? "New" : string.Empty).ConfigureAwait(false);
                    await CompleteProfileAsync(page, "New", "User").ConfigureAwait(false);
                }
                await Assertions.Expect(page).ToHaveURLAsync(origin.AbsoluteUri).ConfigureAwait(false);
                await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Users", Exact = true }))
                    .ToHaveCountAsync(@operator ? 1 : 0).ConfigureAwait(false);
                if (!@operator)
                {
                    _ = await page.GotoAsync(new Uri(origin, "/users").AbsoluteUri).ConfigureAwait(false);
                    await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Access denied" }))
                        .ToBeVisibleAsync().ConfigureAwait(false);
                    _ = await page.GotoAsync(new Uri(origin, "/users/create").AbsoluteUri).ConfigureAwait(false);
                    await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Access denied" }))
                        .ToBeVisibleAsync().ConfigureAwait(false);
                    await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }))
                        .ToHaveCountAsync(0).ConfigureAwait(false);
                    using HttpClient sessionClient = await CreateWebSessionClientAsync(page, origin).ConfigureAwait(false);
                    using HttpRequestMessage deniedRequest = new(HttpMethod.Post, new Uri("/users/create", UriKind.Relative));
                    using HttpResponseMessage denied = await sessionClient.SendAsync(deniedRequest).ConfigureAwait(false);
                    Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
                    Assert.Contains("/access-denied", denied.Headers.Location!.OriginalString, StringComparison.Ordinal);
                }

                await page.GetByRole(AriaRole.Button, new() { Name = "Sign out", Exact = true }).ClickAsync().ConfigureAwait(false);
                await SignInAsync(page, username, temporaryPassword).ConfigureAwait(false);
                await Assertions.Expect(page.Locator("#input-error")).ToBeVisibleAsync().ConfigureAwait(false);
                _ = await page.GotoAsync(origin.AbsoluteUri).ConfigureAwait(false);
                await SignInAsync(page, fixture.BootstrapUsername, operatorPassword).ConfigureAwait(false);
                await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Users", Exact = true }))
                    .ToBeVisibleAsync().ConfigureAwait(false);
                if (player && @operator)
                {
                    await VerifyAdministrationAsync(page, origin, admin, id).ConfigureAwait(false);
                }
            }

            using HttpClient operatorSession = await CreateWebSessionClientAsync(page, origin).ConfigureAwait(false);
            using HttpRequestMessage crossSiteRequest = new(HttpMethod.Post, new Uri("/users/create", UriKind.Relative));
            crossSiteRequest.Headers.Add("Sec-Fetch-Site", "cross-site");
            crossSiteRequest.Headers.Add("Origin", "https://example.invalid");
            using HttpResponseMessage crossSite = await operatorSession.SendAsync(crossSiteRequest).ConfigureAwait(false);
            Assert.Equal(HttpStatusCode.BadRequest, crossSite.StatusCode);
        });
    }

    private async Task VerifySelfProtectionAsync(IPage page, Uri origin, HttpClient admin)
    {
        await page.GetByRole(AriaRole.Link, new() { Name = "Users", Exact = true }).ClickAsync().ConfigureAwait(false);
        await Assertions.Expect(page).ToHaveURLAsync(new Uri(origin, "/users").AbsoluteUri).ConfigureAwait(false);
        using JsonDocument users = JsonDocument.Parse(await admin.GetStringAsync(new Uri(
            $"/admin/realms/chronicleofheroes/users?username={fixture.BootstrapUsername}&exact=true", UriKind.Relative)).ConfigureAwait(false));
        string id = Assert.Single(users.RootElement.EnumerateArray()).GetProperty("id").GetString()!;
        ILocator row = page.Locator($"[data-user-id='{id}']");
        await Assertions.Expect(row).ToContainTextAsync("You").ConfigureAwait(false);
        await row.GetByRole(AriaRole.Button).ClickAsync().ConfigureAwait(false);
        ILocator panel = page.Locator(".user-panel");
        await Assertions.Expect(panel).ToContainTextAsync("First-sign-in setup completed").ConfigureAwait(false);
        await Assertions.Expect(panel.GetByRole(AriaRole.Checkbox, new() { Name = "Operator", Exact = true }))
            .ToBeDisabledAsync().ConfigureAwait(false);
        await Assertions.Expect(panel.GetByRole(AriaRole.Switch)).ToBeDisabledAsync().ConfigureAwait(false);
        await Assertions.Expect(panel.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }))
            .ToBeDisabledAsync().ConfigureAwait(false);

        foreach (ILocator checkbox in new[] { panel.GetByRole(AriaRole.Checkbox, new() { Name = "Operator", Exact = true }), panel.GetByRole(AriaRole.Switch) })
        {
            await checkbox.EvaluateAsync("element => element.disabled = false").ConfigureAwait(false);
            await checkbox.UncheckAsync(new() { Force = true }).ConfigureAwait(false);
            await panel.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync().ConfigureAwait(false);
            await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("your own account").ConfigureAwait(false);
            await Assertions.Expect(checkbox).ToBeCheckedAsync().ConfigureAwait(false);
        }

        await panel.GetByRole(AriaRole.Checkbox, new() { Name = "Player", Exact = true }).UncheckAsync().ConfigureAwait(false);
        await panel.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync().ConfigureAwait(false);
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("settings have been saved").ConfigureAwait(false);
        await panel.GetByRole(AriaRole.Checkbox, new() { Name = "Player", Exact = true }).CheckAsync().ConfigureAwait(false);
        await panel.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync().ConfigureAwait(false);
        await Assertions.Expect(panel.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }))
            .ToBeEnabledAsync().ConfigureAwait(false);

        ILocator delete = panel.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true });
        await delete.EvaluateAsync("element => element.disabled = false").ConfigureAwait(false);
        await delete.ClickAsync().ConfigureAwait(false);
        ILocator confirm = panel.GetByRole(AriaRole.Button, new() { Name = "Confirm deletion", Exact = true });
        await confirm.EvaluateAsync("element => element.disabled = false").ConfigureAwait(false);
        await confirm.ClickAsync().ConfigureAwait(false);
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("your own account").ConfigureAwait(false);
        using JsonDocument account = JsonDocument.Parse(await admin.GetStringAsync(new Uri(
            $"/admin/realms/chronicleofheroes/users/{id}", UriKind.Relative)).ConfigureAwait(false));
        Assert.True(account.RootElement.GetProperty("enabled").GetBoolean());
        using JsonDocument roles = JsonDocument.Parse(await admin.GetStringAsync(new Uri(
            $"/admin/realms/chronicleofheroes/users/{id}/role-mappings/realm", UriKind.Relative)).ConfigureAwait(false));
        Assert.Contains(roles.RootElement.EnumerateArray(), role => role.GetProperty("name").GetString() == "Operator");
    }

    private static async Task VerifyAdministrationAsync(IPage page, Uri origin, HttpClient admin, string id)
    {
        await page.GetByRole(AriaRole.Link, new() { Name = "Users", Exact = true }).ClickAsync().ConfigureAwait(false);
        ILocator row = page.Locator($"[data-user-id='{id}']");
        await Assertions.Expect(row).ToContainTextAsync("Enabled").ConfigureAwait(false);
        await Assertions.Expect(row).Not.ToContainTextAsync("Setup pending").ConfigureAwait(false);
        foreach (int width in ViewportWidths)
        {
            await page.SetViewportSizeAsync(width, 900).ConfigureAwait(false);
            Assert.True(await page.Locator(".users-layout").EvaluateAsync<bool>(
                "element => { const rect = element.getBoundingClientRect(); return rect.left >= 0 && rect.right <= window.innerWidth; }")
                .ConfigureAwait(false), $"The user list overflows at {width}px.");
        }
        await row.GetByRole(AriaRole.Button).ClickAsync().ConfigureAwait(false);
        ILocator panel = page.Locator(".user-panel");
        await Assertions.Expect(panel).ToContainTextAsync("First-sign-in setup completed").ConfigureAwait(false);
        foreach ((bool player, bool @operator) in new[] { (false, false), (true, false), (false, true), (true, true) })
        {
            await Assertions.Expect(panel.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }))
                .ToBeEnabledAsync().ConfigureAwait(false);
            await panel.GetByRole(AriaRole.Checkbox, new() { Name = "Player", Exact = true }).SetCheckedAsync(player).ConfigureAwait(false);
            await panel.GetByRole(AriaRole.Checkbox, new() { Name = "Operator", Exact = true }).SetCheckedAsync(@operator).ConfigureAwait(false);
            await panel.GetByRole(AriaRole.Switch).SetCheckedAsync(player, new() { Force = true }).ConfigureAwait(false);
            await panel.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync().ConfigureAwait(false);
            await Assertions.Expect(row).ToContainTextAsync(player ? "Enabled" : "Disabled").ConfigureAwait(false);
            await Assertions.Expect(panel.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }))
                .ToBeEnabledAsync().ConfigureAwait(false);
            using JsonDocument roles = JsonDocument.Parse(await admin.GetStringAsync(new Uri(
                $"/admin/realms/chronicleofheroes/users/{id}/role-mappings/realm", UriKind.Relative)).ConfigureAwait(false));
            string?[] names = [.. roles.RootElement.EnumerateArray().Select(role => role.GetProperty("name").GetString())];
            Assert.Equal(player, names.Contains("Player", StringComparer.Ordinal));
            Assert.Equal(@operator, names.Contains("Operator", StringComparer.Ordinal));
            using JsonDocument account = JsonDocument.Parse(await admin.GetStringAsync(new Uri(
                $"/admin/realms/chronicleofheroes/users/{id}", UriKind.Relative)).ConfigureAwait(false));
            Assert.Equal(player, account.RootElement.GetProperty("enabled").GetBoolean());
            Assert.Equal("New", account.RootElement.GetProperty("firstName").GetString());
        }

        await panel.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync().ConfigureAwait(false);
        await panel.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync().ConfigureAwait(false);
        await Assertions.Expect(panel.GetByRole(AriaRole.Button, new() { Name = "Confirm deletion", Exact = true }))
            .ToHaveCountAsync(0).ConfigureAwait(false);
        await panel.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync().ConfigureAwait(false);
        await panel.GetByRole(AriaRole.Button, new() { Name = "Confirm deletion", Exact = true }).ClickAsync().ConfigureAwait(false);
        await Assertions.Expect(row).ToHaveCountAsync(0).ConfigureAwait(false);
        using HttpResponseMessage deleted = await admin.GetAsync(new Uri(
            $"/admin/realms/chronicleofheroes/users/{id}", UriKind.Relative)).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.NotFound, deleted.StatusCode);
        _ = await page.GotoAsync(origin.AbsoluteUri).ConfigureAwait(false);
    }

    private async Task<HttpClient> CreateWebSessionClientAsync(IPage page, Uri origin)
    {
        HttpClient client = fixture.CreateHttpClient(allowAutoRedirect: false);
        IReadOnlyList<BrowserContextCookiesResult> cookies = await page.Context.CookiesAsync(origin.AbsoluteUri).ConfigureAwait(false);
        Assert.NotEmpty(cookies);
        client.DefaultRequestHeaders.Add("Cookie", string.Join("; ", cookies.Select(cookie => $"{cookie.Name}={cookie.Value}")));
        return client;
    }

    private static async Task CreateDisposableUserAsync(IPage page, Uri origin)
    {
        _ = await page.GotoAsync(new Uri(origin, "/users/create").AbsoluteUri).ConfigureAwait(false);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }))
            .ToBeEnabledAsync().ConfigureAwait(false);
        await page.GetByLabel("Username", new() { Exact = true }).FillAsync($"disposable-{Guid.NewGuid():N}").ConfigureAwait(false);
        await page.GetByRole(AriaRole.Button, new() { Name = "Create user", Exact = true }).ClickAsync().ConfigureAwait(false);
        await Assertions.Expect(page.Locator("[data-temporary-password]")).ToHaveCountAsync(1).ConfigureAwait(false);
    }

    private static async Task SignInAsync(IPage page, string username, string password)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync().ConfigureAwait(false);
        await page.Locator("#username").FillAsync(username).ConfigureAwait(false);
        await page.Locator("#password").FillAsync(password).ConfigureAwait(false);
        await page.Locator("#kc-login").ClickAsync().ConfigureAwait(false);
    }

    private static async Task ChangePasswordAsync(IPage page, string password)
    {
        await page.Locator("#password-new").FillAsync(password).ConfigureAwait(false);
        await page.Locator("#password-confirm").FillAsync(password).ConfigureAwait(false);
        await page.Locator("#password-confirm").PressAsync("Enter").ConfigureAwait(false);
    }

    private static async Task CompleteProfileAsync(IPage page, string firstName, string lastName)
    {
        await Assertions.Expect(page.Locator("#firstName")).ToBeVisibleAsync().ConfigureAwait(false);
        await page.Locator("#firstName").FillAsync(firstName).ConfigureAwait(false);
        await page.Locator("#lastName").FillAsync(lastName).ConfigureAwait(false);
        await page.Locator("#lastName").PressAsync("Enter").ConfigureAwait(false);
    }

#pragma warning restore CA1707
}
