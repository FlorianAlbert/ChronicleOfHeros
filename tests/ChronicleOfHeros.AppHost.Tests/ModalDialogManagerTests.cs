using ChronicleOfHeros.Web.Components;

using Microsoft.AspNetCore.Components.Rendering;

namespace ChronicleOfHeros.AppHost.Tests;

/// <summary>Verifies modal manager request and cancellation behavior.</summary>
public sealed class ModalDialogManagerTests
{
#pragma warning disable CA1707 // Identifiers should not contain underscores

    /// <summary>Verifies that overlapping requests fail and cancellation releases the active request.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task ShowAsync_rejects_overlapping_requests_and_cancellation_releases_the_manager()
    {
        ModalDialogManager manager = new();
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Task<ModalDialogResult<bool>> active = manager.ShowAsync<TestDialog, bool>(
            new Dictionary<string, object?>(),
            cancellationToken: cancellation.Token);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => manager.ShowAsync<TestDialog, bool>(
                    new Dictionary<string, object?>(),
                cancellationToken: TestContext.Current.CancellationToken))
            .ConfigureAwait(true);

        await cancellation.CancelAsync().ConfigureAwait(true);
        ModalDialogResult<bool> result = await active.ConfigureAwait(true);

        Assert.True(result.IsCancelled);
    }

    /// <summary>Verifies that cancelling the active request completes it with a cancelled result.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task CancelActive_completes_the_request_as_cancelled()
    {
        ModalDialogManager manager = new();
        Task<ModalDialogResult<bool>> active = manager.ShowAsync<TestDialog, bool>(
            new Dictionary<string, object?>(),
            cancellationToken: TestContext.Current.CancellationToken);

        manager.CancelActive();

        ModalDialogResult<bool> result = await active.ConfigureAwait(true);
        Assert.True(result.IsCancelled);
    }

 #pragma warning restore CA1707 // Identifiers should not contain underscores

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1812:Avoid uninstantiated internal classes",
        Justification = "The modal host instantiates dialog components dynamically from their Type.")]
    private sealed class TestDialog : ModalDialog<bool>
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
        }
    }
}
