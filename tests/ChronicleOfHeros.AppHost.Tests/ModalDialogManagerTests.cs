using ChronicleOfHeros.Web.Components;

using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;
using Microsoft.Extensions.Logging.Abstractions;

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
        TestJsRuntime jsRuntime = new();
        ModalDialogManager manager = new(jsRuntime, NullLogger<ModalDialogManager>.Instance);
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
        Assert.Equal(1, jsRuntime.Module.MountCount);
        Assert.Equal(1, jsRuntime.Module.UnmountCount);
        await manager.DisposeAsync().ConfigureAwait(true);
    }

    /// <summary>Verifies that cancelling the active request completes it with a cancelled result.</summary>
    /// <returns>The test task.</returns>
    [Fact]
    public async Task CancelActive_completes_the_request_as_cancelled()
    {
        TestJsRuntime jsRuntime = new();
        ModalDialogManager manager = new(jsRuntime, NullLogger<ModalDialogManager>.Instance);
        Task<ModalDialogResult<bool>> active = manager.ShowAsync<TestDialog, bool>(
            new Dictionary<string, object?>(),
            cancellationToken: TestContext.Current.CancellationToken);

        manager.CancelActive();

        ModalDialogResult<bool> result = await active.ConfigureAwait(true);
        Assert.True(result.IsCancelled);
        Assert.Equal(1, jsRuntime.Module.MountCount);
        Assert.Equal(1, jsRuntime.Module.UnmountCount);
        await manager.DisposeAsync().ConfigureAwait(true);
    }

 #pragma warning restore CA1707 // Identifiers should not contain underscores

#pragma warning disable BL0016 // These fakes return test values without invoking JavaScript.
    private sealed class TestJsRuntime : IJSRuntime
    {
        public TestJsModule Module { get; } = new();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            Assert.Equal("import", identifier);
            return ValueTask.FromResult((TValue)(object)Module);
        }
    }

    private sealed class TestJsModule : IJSObjectReference
    {
        private int NextHostId { get; set; }

        public int MountCount { get; private set; }

        public int UnmountCount { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier == "mountHost")
            {
                MountCount++;
                return ValueTask.FromResult((TValue)(object)++NextHostId);
            }

            Assert.Equal("unmountHost", identifier);
            UnmountCount++;
            return ValueTask.FromResult(default(TValue)!);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
#pragma warning restore BL0016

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
