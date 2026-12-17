using Microsoft.AspNetCore.Components;

namespace ChronicleOfHeros.Web.Components;

/// <summary>Base contract for dialog components that complete through a modal host.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1515:Consider making public types internal",
    Justification = "Public Razor dialog components in the Web host inherit this base type.")]
public abstract class ModalDialog : ComponentBase
{
    /// <summary>Gets or sets the ID of the dialog's accessible title.</summary>
    [Parameter, EditorRequired]
    public string TitleId { get; set; } = string.Empty;

    /// <summary>Gets or sets the ID of the dialog's accessible description.</summary>
    [Parameter, EditorRequired]
    public string DescriptionId { get; set; } = string.Empty;

    /// <summary>Gets or sets the host callback that completes this dialog.</summary>
    [Parameter, EditorRequired]
    public Func<object?, Task>? Complete { get; set; }

    /// <summary>Cancels this dialog unless the concrete dialog disallows cancellation.</summary>
    public abstract Task CancelAsync();
}

/// <summary>Base contract for dialog components that return a typed result.</summary>
/// <typeparam name="TResult">The type of result returned when the dialog completes.</typeparam>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1515:Consider making public types internal",
    Justification = "Public Razor dialog components in the Web host inherit this base type.")]
public abstract class ModalDialog<TResult> : ModalDialog
{
    /// <summary>Completes this dialog with a result.</summary>
    /// <param name="result">The value returned to the caller.</param>
    /// <returns>A task representing completion notification.</returns>
    protected Task CompleteAsync(TResult result) =>
        (Complete ?? throw new InvalidOperationException("The modal dialog completion callback was not set."))(
            new ModalDialogResult<TResult>(false, result));

    /// <inheritdoc />
    public override Task CancelAsync() =>
        (Complete ?? throw new InvalidOperationException("The modal dialog completion callback was not set."))(
            new ModalDialogResult<TResult>(true, default));
}

/// <summary>Represents a completed or cancelled modal dialog result.</summary>
/// <typeparam name="TResult">The type of value returned by the dialog.</typeparam>
/// <param name="IsCancelled">Whether the dialog was cancelled.</param>
/// <param name="Value">The value returned when the dialog completed.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Design",
    "CA1515:Consider making public types internal",
    Justification = "The public modal manager returns typed dialog results.")]
public readonly record struct ModalDialogResult<TResult>(bool IsCancelled, TResult? Value);
