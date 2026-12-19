using System.Globalization;
using ROROROblox.App.Localization;

namespace ROROROblox.App.Plugins.Adapters;

/// <summary>
/// RoRoRo's UI language for plugins (contract 0.16.0): the current BCP 47 name and a change event.
/// </summary>
public interface IUiLanguageSource
{
    /// <summary>The UI language now, e.g. "en", "fr", "pt-BR". Never empty.</summary>
    string Current { get; }

    /// <summary>Raised with the new name after the person switches language in Settings.</summary>
    event Action<string>? Changed;
}

/// <summary>
/// <see cref="IUiLanguageSource"/> over <see cref="TranslationSource"/>, which the Settings picker sets
/// live on the UI thread. <see cref="Current"/> reads the source's culture, not the calling thread's:
/// the app sets the UI culture on the UI thread only, so a gRPC thread's own culture says nothing.
/// </summary>
public sealed class UiLanguageFeed : IUiLanguageSource
{
    private readonly Func<CultureInfo?> _culture;

    public UiLanguageFeed(TranslationSource source)
        : this(() => source.CurrentCulture, handler => source.CultureChanged += handler)
    {
    }

    /// <summary>The seam: <see cref="TranslationSource"/> has one private instance, so tests drive this.</summary>
    internal UiLanguageFeed(Func<CultureInfo?> culture, Action<EventHandler> subscribe)
    {
        _culture = culture ?? throw new ArgumentNullException(nameof(culture));
        ArgumentNullException.ThrowIfNull(subscribe);
        subscribe((_, _) => Changed?.Invoke(Current));
    }

    public string Current => NameOf(_culture());

    public event Action<string>? Changed;

    /// <summary>The invariant (neutral) culture is English: the neutral catalog is the English one.</summary>
    internal static string NameOf(CultureInfo? culture) =>
        culture is null || string.IsNullOrEmpty(culture.Name) ? "en" : culture.Name;
}
