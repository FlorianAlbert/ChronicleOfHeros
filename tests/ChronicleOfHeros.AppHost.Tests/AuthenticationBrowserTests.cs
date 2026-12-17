using System.Text.RegularExpressions;

using Microsoft.Playwright;

namespace ChronicleOfHeros.AppHost.Tests;

/// <summary>
/// Browser tests for signing in and out through Keycloak.
/// </summary>
/// <param name="fixture">The application fixture with a freshly imported Keycloak realm.</param>
[Collection("AppHost integration")]
public class AuthenticationBrowserTests(LandingPageFixture fixture) : IClassFixture<LandingPageFixture>
{
    private static readonly int[] SelectorViewportWidths = [320, 1280];
    private readonly LandingPageFixture _fixture = fixture;

#pragma warning disable CA1707 // Identifiers should not contain underscores

    /// <summary>
    /// Verifies that the explicit Web language choice controls the Keycloak sign-in page over the browser language.
    /// </summary>
    /// <param name="browserLocale">The browser's preferred locale.</param>
    /// <param name="selectedLocale">The locale selected in Web.</param>
    /// <param name="language">The expected document language.</param>
    /// <param name="signIn">The Web sign-in button label.</param>
    /// <param name="username">The expected Keycloak username label.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Theory]
    [InlineData("en-US", "de-DE", "de", "Anmelden", "Benutzername")]
    [InlineData("de-DE", "en-US", "en", "Sign in", "Username")]
    public async Task Sign_in_uses_the_selected_display_language(
        string browserLocale, string selectedLocale, string language, string signIn, string username)
    {
        await _fixture.WithPublicPageAsync(async (page, baseAddress) =>
        {
            _ = await page.GotoAsync(baseAddress.AbsoluteUri).ConfigureAwait(false);
            _ = await page.Locator("select[name=locale]").SelectOptionAsync(selectedLocale).ConfigureAwait(false);
            await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("lang", language).ConfigureAwait(false);
            await page.GetByRole(AriaRole.Button, new() { Name = signIn, Exact = true }).ClickAsync().ConfigureAwait(false);

            await Assertions.Expect(page.GetByLabel(username, new() { Exact = true })).ToBeVisibleAsync().ConfigureAwait(false);
            await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("lang", language).ConfigureAwait(false);

            ILocator trigger = page.Locator("#kc-current-locale-link");
            ILocator menu = page.Locator("#kc-locale ul");
            foreach (int width in SelectorViewportWidths)
            {
                await page.SetViewportSizeAsync(width, 900).ConfigureAwait(false);
                await trigger.HoverAsync().ConfigureAwait(false);
                await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false").ConfigureAwait(false);
                await Assertions.Expect(menu).ToBeHiddenAsync().ConfigureAwait(false);

                await trigger.ClickAsync().ConfigureAwait(false);
                await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true").ConfigureAwait(false);
                await Assertions.Expect(menu).ToBeVisibleAsync().ConfigureAwait(false);
                await Assertions.Expect(menu).ToBeInViewportAsync(new() { Ratio = 1 }).ConfigureAwait(false);
                await Assertions.Expect(trigger).ToHaveCSSAsync("color", "rgb(29, 38, 48)").ConfigureAwait(false);
                await Assertions.Expect(menu.Locator("a:focus"))
                    .ToHaveCSSAsync("outline-color", "rgb(185, 65, 42)").ConfigureAwait(false);
                await page.Keyboard.PressAsync("Escape").ConfigureAwait(false);
                await Assertions.Expect(trigger).ToBeFocusedAsync().ConfigureAwait(false);
                await Assertions.Expect(menu).ToBeHiddenAsync().ConfigureAwait(false);

                Assert.True(await trigger.EvaluateAsync<bool>(
                    "element => element.closest('.card-pf').contains(element) && element.getBoundingClientRect().bottom <= document.querySelector('#kc-page-title').getBoundingClientRect().top").ConfigureAwait(false),
                    "The language selector must stay inside the card above the page title.");
            }

            await trigger.FocusAsync().ConfigureAwait(false);
            await page.Keyboard.PressAsync("ArrowDown").ConfigureAwait(false);
            await Assertions.Expect(menu).ToBeVisibleAsync().ConfigureAwait(false);
            await page.Keyboard.PressAsync("End").ConfigureAwait(false);
            await page.Keyboard.PressAsync("Enter").ConfigureAwait(false);
            await Assertions.Expect(page.Locator("html"))
                .ToHaveAttributeAsync("lang", language == "de" ? "en" : "de").ConfigureAwait(false);
        }, locale: browserLocale);
    }

    /// <summary>
    /// Verifies that the bootstrap Operator signs in, completes first-sign-in actions in German without email, then signs out.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Fact]
    public async Task Bootstrap_operator_signs_in_sees_their_name_and_signs_out()
    {
        await _fixture.WithPublicPageAsync(async (page, baseAddress) =>
        {
            _ = await page.GotoAsync(new Uri(baseAddress, "/?from=sign-in").AbsoluteUri).ConfigureAwait(false);
            _ = await page.GetByLabel("Display language").SelectOptionAsync("de-DE").ConfigureAwait(false);
            await Assertions.Expect(page.GetByLabel("Anzeigesprache")).ToHaveValueAsync("de-DE").ConfigureAwait(false);
            string paperColor = await page.Locator(".application-header")
                .EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor").ConfigureAwait(false);
            await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync().ConfigureAwait(false);

            await AssertAuthenticationThemeAsync(page, paperColor).ConfigureAwait(false);
            await Assertions.Expect(page.GetByLabel("Benutzername", new() { Exact = true })).ToBeVisibleAsync().ConfigureAwait(false);
            Uri accountPage = new(new Uri(page.Url), "/realms/chronicleofheroes/account/");
            await page.Locator("#username").FillAsync(_fixture.BootstrapUsername).ConfigureAwait(false);
            await page.Locator("#password").FillAsync("incorrect-password").ConfigureAwait(false);
            await page.Locator("#kc-login").ClickAsync().ConfigureAwait(false);
            await Assertions.Expect(page.Locator("#input-error")).ToBeVisibleAsync().ConfigureAwait(false);
            await Assertions.Expect(page.Locator("#input-error"))
                .ToHaveCSSAsync("color", "rgb(185, 65, 42)").ConfigureAwait(false);
            await AssertAuthenticationThemeAsync(page, paperColor).ConfigureAwait(false);

            await page.Locator("#username").FillAsync(_fixture.BootstrapUsername).ConfigureAwait(false);
            await page.Locator("#password").FillAsync(_fixture.BootstrapPassword).ConfigureAwait(false);
            await page.Locator("#kc-login").ClickAsync().ConfigureAwait(false);

            string newPassword = Guid.NewGuid().ToString("N");
            await Assertions.Expect(page.Locator("#password-new")).ToBeVisibleAsync().ConfigureAwait(false);
            await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("lang", "de").ConfigureAwait(false);
            await AssertAuthenticationThemeAsync(page, paperColor).ConfigureAwait(false);
            await page.Locator("#password-new").FillAsync(newPassword).ConfigureAwait(false);
            await page.Locator("#password-confirm").FillAsync(newPassword).ConfigureAwait(false);
            await page.Locator("#password-confirm").PressAsync("Enter").ConfigureAwait(false);

            await Assertions.Expect(page.Locator("#firstName")).ToBeVisibleAsync().ConfigureAwait(false);
            await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("lang", "de").ConfigureAwait(false);
            await Assertions.Expect(page.Locator("input[name='email']")).ToHaveCountAsync(0).ConfigureAwait(false);
            await page.Locator("#firstName").FillAsync("Test").ConfigureAwait(false);
            await page.Locator("#lastName").FillAsync("Operator").ConfigureAwait(false);
            await page.Locator("#lastName").PressAsync("Enter").ConfigureAwait(false);

            await Assertions.Expect(page).ToHaveURLAsync(new Uri(baseAddress, "/?from=sign-in").AbsoluteUri).ConfigureAwait(false);
            await Assertions.Expect(page.GetByText("Hallo, Test Operator!", new() { Exact = true })).ToBeVisibleAsync().ConfigureAwait(false);

            _ = await page.GotoAsync(accountPage.AbsoluteUri).ConfigureAwait(false);
            await Assertions.Expect(page.Locator("input[name='firstName']")).ToHaveValueAsync("Test").ConfigureAwait(false);
            await Assertions.Expect(page.Locator("input[name='email']")).ToHaveCountAsync(0).ConfigureAwait(false);
            _ = await page.GotoAsync(baseAddress.AbsoluteUri).ConfigureAwait(false);

            await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Mein Profil", Exact = true }))
                .ToBeVisibleAsync().ConfigureAwait(false);
            await page.GetByRole(AriaRole.Link, new() { Name = "Mein Profil", Exact = true }).ClickAsync().ConfigureAwait(false);
            await Assertions.Expect(page).ToHaveURLAsync(new Uri(baseAddress, "/profile").AbsoluteUri).ConfigureAwait(false);
            await Assertions.Expect(page.GetByText("Test", new() { Exact = true })).ToBeVisibleAsync().ConfigureAwait(false);
            await Assertions.Expect(page.GetByText("Operator", new() { Exact = true })).ToBeVisibleAsync().ConfigureAwait(false);
            IResponse? profileResponse = await page.ReloadAsync().ConfigureAwait(false);
            Assert.NotNull(profileResponse);
            Assert.Contains("no-store", (await profileResponse.AllHeadersAsync().ConfigureAwait(false))["cache-control"], StringComparison.Ordinal);

            await page.GetByRole(AriaRole.Button, new() { Name = "Persönliche Angaben bearbeiten", Exact = true }).ClickAsync().ConfigureAwait(false);
            await Assertions.Expect(page.Locator("input[name='firstName']")).ToHaveValueAsync("Test").ConfigureAwait(false);
            await Assertions.Expect(page.Locator("input[name='email']")).ToHaveCountAsync(0).ConfigureAwait(false);
            await page.Locator("#firstName").FillAsync("Updated").ConfigureAwait(false);
            await page.Locator("#lastName").FillAsync("Operator").ConfigureAwait(false);
            await page.Locator("#lastName").PressAsync("Enter").ConfigureAwait(false);
            await Assertions.Expect(page).ToHaveURLAsync(new Uri(baseAddress, "/profile").AbsoluteUri).ConfigureAwait(false);
            await Assertions.Expect(page.GetByText("Updated", new() { Exact = true })).ToBeVisibleAsync().ConfigureAwait(false);

            await page.GetByRole(AriaRole.Button, new() { Name = "Passwort ändern", Exact = true }).ClickAsync().ConfigureAwait(false);
            await Assertions.Expect(page.Locator("#password")).ToBeVisibleAsync().ConfigureAwait(false);
            await page.Locator("#password").FillAsync(newPassword).ConfigureAwait(false);
            await page.Locator("#kc-login").ClickAsync().ConfigureAwait(false);
            await Assertions.Expect(page.Locator("#password-new")).ToBeVisibleAsync().ConfigureAwait(false);
            string changedPassword = Guid.NewGuid().ToString("N");
            await page.Locator("#password-new").FillAsync(changedPassword).ConfigureAwait(false);
            await page.Locator("#password-confirm").FillAsync(changedPassword).ConfigureAwait(false);
            await page.Locator("#password-confirm").PressAsync("Enter").ConfigureAwait(false);
            await Assertions.Expect(page).ToHaveURLAsync(new Uri(baseAddress, "/profile").AbsoluteUri).ConfigureAwait(false);
            await Assertions.Expect(page.GetByText("Updated", new() { Exact = true })).ToBeVisibleAsync().ConfigureAwait(false);

            await page.GetByRole(AriaRole.Button, new() { Name = "Abmelden" }).ClickAsync().ConfigureAwait(false);

            await Assertions.Expect(page).ToHaveURLAsync(baseAddress.AbsoluteUri).ConfigureAwait(false);
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Anmelden" })).ToBeVisibleAsync().ConfigureAwait(false);

            // Ending the Keycloak session means signing in again asks for credentials.
            await page.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync().ConfigureAwait(false);
            await Assertions.Expect(page.Locator("#username")).ToBeVisibleAsync().ConfigureAwait(false);
            await Assertions.Expect(page).ToHaveURLAsync(new Regex("/realms/chronicleofheroes/")).ConfigureAwait(false);
        }, locale: "en-US");
    }

    /// <summary>
    /// Verifies that Keycloak confirmation and error pages inherit the same responsive theme.
    /// </summary>
    /// <returns>A task representing the asynchronous operation.</returns>
    [Fact]
    public async Task Authentication_confirmation_and_error_pages_use_the_frontend_theme()
    {
        await _fixture.WithPublicPageAsync(async (page, baseAddress) =>
        {
            _ = await page.GotoAsync(baseAddress.AbsoluteUri).ConfigureAwait(false);
            string paperColor = await page.Locator(".application-header")
                .EvaluateAsync<string>("element => getComputedStyle(element).backgroundColor").ConfigureAwait(false);
            await page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync().ConfigureAwait(false);
            await Assertions.Expect(page.Locator("#username")).ToBeVisibleAsync().ConfigureAwait(false);

            UriBuilder keycloakUrl = new(page.Url)
            {
                Path = "/realms/chronicleofheroes/protocol/openid-connect/logout",
                Query = "client_id=chronicleofheroes-web",
            };
            _ = await page.GotoAsync(keycloakUrl.Uri.AbsoluteUri).ConfigureAwait(false);
            await Assertions.Expect(page.Locator("#kc-logout")).ToBeVisibleAsync().ConfigureAwait(false);
            await AssertAuthenticationThemeAsync(page, paperColor).ConfigureAwait(false);

            keycloakUrl.Path = "/realms/chronicleofheroes/protocol/openid-connect/auth";
            keycloakUrl.Query = "client_id=chronicleofheroes-web&response_type=code&redirect_uri=https%3A%2F%2Fexample.invalid%2F";
            _ = await page.GotoAsync(keycloakUrl.Uri.AbsoluteUri).ConfigureAwait(false);
            await Assertions.Expect(page.Locator("#kc-error-message")).ToBeVisibleAsync().ConfigureAwait(false);
            await AssertAuthenticationThemeAsync(page, paperColor).ConfigureAwait(false);
        });
    }

    private static async Task AssertAuthenticationThemeAsync(IPage page, string paperColor)
    {
        await Assertions.Expect(page.Locator("#kc-header-wrapper"))
            .ToHaveTextAsync("ChronicleOfHeros").ConfigureAwait(false);
        await Assertions.Expect(page.Locator("body"))
            .ToHaveCSSAsync("background-color", paperColor).ConfigureAwait(false);
        await Assertions.Expect(page.Locator("#kc-page-title"))
            .ToHaveCSSAsync("font-family", new Regex("Georgia")).ConfigureAwait(false);
        await Assertions.Expect(page.Locator(".card-pf"))
            .ToHaveCSSAsync("border-top-width", "1px").ConfigureAwait(false);

        foreach (int width in new[] { 320, 390, 1280 })
        {
            await page.SetViewportSizeAsync(width, 900).ConfigureAwait(false);
            Assert.True(await page.EvaluateAsync<bool>(
                "() => document.documentElement.scrollWidth <= window.innerWidth").ConfigureAwait(false),
                $"Authentication page overflows at a viewport width of {width}px.");
            await Assertions.Expect(page.Locator(".card-pf")).ToBeInViewportAsync().ConfigureAwait(false);
        }
    }

#pragma warning restore CA1707 // Identifiers should not contain underscores
}
