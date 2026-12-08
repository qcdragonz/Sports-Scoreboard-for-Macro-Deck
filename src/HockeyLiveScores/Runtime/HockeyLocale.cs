using System.Globalization;
using MacroDeck.Sdk.Locale;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// Holds the host locale for formatting local start times. The host can change its language while the
/// plugin runs, so the current culture is read through a volatile reference.
/// </summary>
public sealed class HockeyLocale
{
    private CultureInfo _culture = CultureInfo.InvariantCulture;
    private ILocaleApi? _localeApi;

    public CultureInfo Culture => Volatile.Read(ref _culture);

    public async Task BindAsync(ILocaleApi localeApi, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(localeApi);

        Unbind();
        _localeApi = localeApi;

        try
        {
            _culture = await localeApi.GetLanguageAsync(cancellationToken).ConfigureAwait(false)
                ?? CultureInfo.InvariantCulture;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _culture = CultureInfo.InvariantCulture;
        }

        localeApi.LanguageChanged += OnLanguageChanged;
    }

    public void Unbind()
    {
        if (_localeApi is not null)
        {
            _localeApi.LanguageChanged -= OnLanguageChanged;
            _localeApi = null;
        }
    }

    private void OnLanguageChanged(object? sender, LanguageChangedEventArgs e)
    {
        if (e.Language is not null)
        {
            Volatile.Write(ref _culture, e.Language);
        }
    }
}
