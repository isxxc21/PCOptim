namespace PCOpti.Services;

public enum ToastKind { Success, Info, Error }

public sealed record ToastMessage(string Text, ToastKind Kind);

/// <summary>
/// Small in-app notifications shown in the bottom-right corner after an action finishes.
/// Static so any view model can report a result without extra plumbing. Never used for adverts or nagging.
/// </summary>
public static class ToastService
{
    public static event EventHandler<ToastMessage>? Raised;

    public static void Success(string text) => Raised?.Invoke(null, new ToastMessage(text, ToastKind.Success));
    public static void Info(string text) => Raised?.Invoke(null, new ToastMessage(text, ToastKind.Info));
    public static void Error(string text) => Raised?.Invoke(null, new ToastMessage(text, ToastKind.Error));
}
