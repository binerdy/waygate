namespace Waygate.App.Services;

public static class Toaster
{
    public static Action<string, bool>? Shown { get; set; }

    public static void Say(string text) => Shown?.Invoke(text, false);

    public static void Fail(string text) => Shown?.Invoke(Read(text), true);
}
