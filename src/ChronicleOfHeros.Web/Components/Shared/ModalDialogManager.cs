namespace ChronicleOfHeros.Web.Components;

/// <summary>Coordinates the presentation and completion of modal dialog components.</summary>
/// <remarks>
/// Dialogs render only when the calling interactive page mounts a <c>ModalDialogHost</c>.
/// Static <c>App</c> and <c>MainLayout</c> intentionally do not host dialogs; see <c>docs/ui-style-guide.md</c>.
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1515:Consider making public types internal",
    Justification = "Dialog owners and their behavior tests use the generic modal manager.")]
public sealed class ModalDialogManager
{
    private readonly object Sync = new();
    private ModalDialogRequest? ActiveRequest { get; set; }

    internal event Action? Changed;

    /// <summary>Displays a dialog and returns its typed completion result.</summary>
    /// <typeparam name="TDialog">The concrete dialog component to display.</typeparam>
    /// <typeparam name="TResult">The type of result returned by the dialog.</typeparam>
    /// <param name="parameters">The parameters supplied to the concrete dialog component.</param>
    /// <param name="cssClass">An optional styling class applied to the native dialog frame.</param>
    /// <param name="cancellationToken">A token that cancels this dialog request.</param>
    /// <returns>The dialog's result, or a cancelled result when cancellation is requested.</returns>
    public async Task<ModalDialogResult<TResult>> ShowAsync<TDialog, TResult>(
        IReadOnlyDictionary<string, object?> parameters,
        string? cssClass = null,
        CancellationToken cancellationToken = default)
        where TDialog : ModalDialog<TResult>
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (typeof(TDialog).IsAbstract)
        {
            throw new ArgumentException("The dialog type must be concrete.", nameof(TDialog));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var request = new ModalDialogRequest(
            typeof(TDialog),
            cssClass,
            $"modal-title-{Guid.NewGuid():N}",
            $"modal-description-{Guid.NewGuid():N}",
            new Dictionary<string, object?>(parameters),
            typeof(ModalDialogResult<TResult>),
            new ModalDialogResult<TResult>(true, default));

        lock (Sync)
        {
            if (ActiveRequest is not null)
            {
                throw new InvalidOperationException("Only one modal dialog can be open at a time.");
            }

            ActiveRequest = request;
        }

        NotifyChanged();
        using CancellationTokenRegistration registration = cancellationToken.Register(() => Complete(request, request.CancelledResult));

        object? result = await request.Completion.Task.ConfigureAwait(false);
        return result is ModalDialogResult<TResult> typedResult
            ? typedResult
            : throw new InvalidOperationException($"The modal dialog returned an unexpected result type: {result?.GetType()}.");
    }

    internal ModalDialogRequest? GetActiveRequest()
    {
        lock (Sync)
        {
            return ActiveRequest;
        }
    }

    internal Task CompleteAsync(ModalDialogRequest request, object? result)
    {
        if (!request.ResultType.IsInstanceOfType(result))
        {
            throw new InvalidOperationException($"The modal dialog returned an unexpected result type: {result?.GetType()}.");
        }

        if (!Complete(request, result))
        {
            throw new InvalidOperationException("The modal dialog request is no longer active.");
        }

        return Task.CompletedTask;
    }

    /// <summary>Cancels the active dialog, for example when its host is disposed.</summary>
    public void CancelActive()
    {
        ModalDialogRequest? request = GetActiveRequest();
        if (request is not null)
        {
            _ = Complete(request, request.CancelledResult);
        }
    }

    private bool Complete(ModalDialogRequest request, object? result)
    {
        lock (Sync)
        {
            if (!ReferenceEquals(ActiveRequest, request))
            {
                return false;
            }

            ActiveRequest = null;
        }

        _ = request.Completion.TrySetResult(result);
        NotifyChanged();
        return true;
    }

    private void NotifyChanged() => Changed?.Invoke();
}

internal sealed class ModalDialogRequest(
    Type dialogType,
    string? cssClass,
    string titleId,
    string descriptionId,
    IReadOnlyDictionary<string, object?> parameters,
    Type resultType,
    object cancelledResult)
{
    public Type DialogType { get; } = dialogType;
    public string? CssClass { get; } = cssClass;
    public string TitleId { get; } = titleId;
    public string DescriptionId { get; } = descriptionId;
    public IReadOnlyDictionary<string, object?> Parameters { get; } = parameters;
    public Type ResultType { get; } = resultType;
    public object CancelledResult { get; } = cancelledResult;
    public TaskCompletionSource<object?> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}
