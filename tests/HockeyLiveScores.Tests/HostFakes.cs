using System.Text.Json;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Android;
using MacroDeck.Sdk.Batteries;
using MacroDeck.Sdk.Colors;
using MacroDeck.Sdk.Companion;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Decks;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Http;
using MacroDeck.Sdk.Limits;
using MacroDeck.Sdk.Locale;
using MacroDeck.Sdk.Messaging;
using MacroDeck.Sdk.MusicPlayer;
using MacroDeck.Sdk.Notifications;
using MacroDeck.Sdk.Scripts;
using MacroDeck.Sdk.Storage;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Weather;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Model.Resources;

namespace HockeyLiveScores.Tests;

/// <summary>
/// The smallest host context the integration needs: variables, locale and the optional configuration
/// entry. Every other host capability is deliberately unsupported so an accidental dependency shows up
/// as a test failure.
/// </summary>
internal sealed class StubIntegrationContext : IIntegrationContext
{
    private readonly IIntegrationConfig? _config;
    private readonly IUiResourceRegistry _uiResources;

    public StubIntegrationContext(
        IVariableApi variables,
        ILocaleApi locale,
        IIntegrationConfig? config = null,
        IWidgetApi? widgets = null,
        IUiResourceRegistry? uiResources = null)
    {
        Variables = variables;
        Locale = locale;
        _config = config;
        Widgets = widgets ?? new StubWidgetApi();
        _uiResources = uiResources ?? new StubUiResourceRegistry();
    }

    public IVariableApi Variables { get; }

    public ILocaleApi Locale { get; }

    public IUserVariableApi UserVariables => throw new NotSupportedException();

    public IIntegrationConfig Config => _config ?? throw new NotSupportedException();

    public IDeckNavigator Deck => throw new NotSupportedException();

    public IScriptApi Scripts => throw new NotSupportedException();

    public IWidgetApi Widgets { get; }

    public IEventPublisher Events => throw new NotSupportedException();

    public IUserNotifier Notifications => throw new NotSupportedException();

    public IMessageChannel Messages => throw new NotSupportedException();

    public IUiResourceRegistry UiResources => _uiResources;

    public IColorApi Colors => throw new NotSupportedException();

    public INotificationService NotificationService => throw new NotSupportedException();

    public IBatteryApi Batteries => throw new NotSupportedException();

    public IAndroidDeviceManager AndroidDevices => throw new NotSupportedException();

    public IWeatherProviderApi WeatherProvider => throw new NotSupportedException();

    public IIntegrationStorage Storage => throw new NotSupportedException();

    public IHostHttp Http => throw new NotSupportedException();

    public ICompanionDeviceApi CompanionDevices => throw new NotSupportedException();

    public IMusicPlayerApi MusicPlayers => throw new NotSupportedException();

    public IDesktopNotifier DesktopNotifications => throw new NotSupportedException();

    public HostRateLimits RateLimits => throw new NotSupportedException();
}

/// <summary>
/// Minimal widget API for lifecycle and modal tests. Widget data is seeded by widget id.
/// </summary>
internal sealed class StubWidgetApi : IWidgetApi
{
    private readonly Dictionary<string, WidgetDataSnapshot> _data = new(StringComparer.Ordinal);

    public event EventHandler? WidgetsChanged
    {
        add { }
        remove { }
    }

    public void SetData(string widgetId, string widgetTypeId, JsonElement data) =>
        _data[widgetId] = new WidgetDataSnapshot(widgetId, widgetTypeId, data);

    public IReadOnlyList<WidgetTargetInfo> GetWidgets() => [];

    public bool Exists(string widgetId) => _data.ContainsKey(widgetId);

    public Task<bool> ApplyAsync(
        WidgetAppearanceRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    public WidgetDataSnapshot? GetData(string widgetId) => _data.GetValueOrDefault(widgetId);

    public Task<WidgetDataSnapshot?> GetWidgetDataAsync(
        string widgetId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_data.GetValueOrDefault(widgetId));

    public Task<OwnedWidgetList?> GetOwnedWidgetsAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult<OwnedWidgetList?>(null);
}

/// <summary>
/// Records refresh requests from the coordinator so tests can prove a published snapshot asks the host
/// to re-read variables without performing any HTTP of its own.
/// </summary>
internal sealed class StubVariableApi : IVariableApi
{
    private int _refreshRequests;

    public int RefreshRequests => Volatile.Read(ref _refreshRequests);

    public Task RequestRefreshAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref _refreshRequests);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<VariableHandle>> GetAllAsync() => throw new NotSupportedException();

    public Task<VariableHandle?> GetByNameAsync(string name) => throw new NotSupportedException();

    public Task<VariableHandle> CreateAsync(
        string name,
        VariableType type,
        object? initialValue,
        int? decimalPlaces,
        string? unit) => throw new NotSupportedException();

    public Task<VariableHandle> CreateAsync(VariableDefinition definition, object? initialValue) =>
        throw new NotSupportedException();

    public Task SetValueAsync(Guid id, object? value) => throw new NotSupportedException();

    public Task DeleteAsync(Guid id) => throw new NotSupportedException();

    public Task RequestDefinitionRefreshAsync(
        IReadOnlyCollection<string> variableNames,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task NotifyDeclarationsChangedAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<VariableBindingOutcome>> BindAsync(
        IReadOnlyCollection<VariableBindingRequest> requests,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<IVariableHistoryWindow> OpenHistoryAsync(
        string variableName,
        int capacity,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

/// <summary>
/// A config-flow context that fails if a flow touches OAuth or HTTP. The Sports Scoreboard flow must
/// validate locally and save without any network request.
/// </summary>
internal sealed class StubConfigFlowContext : IConfigFlowContext
{
    public IOAuthSession OAuth => throw new NotSupportedException("The hockey flow must not use OAuth.");

    public IHostHttp Http => throw new NotSupportedException("The hockey flow must not use HTTP.");
}

/// <summary>
/// A small in-memory <see cref="IIntegrationConfig"/>. Tests control the entries, the stored string
/// values and whether a read throws, so the production settings source is exercised without a host.
/// </summary>
internal sealed class FakeIntegrationConfig : IIntegrationConfig
{
    private readonly List<StoredConfigEntry> _entries = [];
    private readonly Dictionary<Guid, Dictionary<string, string?>> _values = [];

    public Exception? ReadException { get; set; }

    public Guid AddEntry(string title = "Sports Scoreboard")
    {
        var id = Guid.NewGuid();
        _entries.Add(new StoredConfigEntry
        {
            Id = id,
            Title = title,
            CreatedAt = DateTime.UtcNow,
            Values = new Dictionary<string, JsonElement>(),
        });
        _values[id] = new Dictionary<string, string?>(StringComparer.Ordinal);
        return id;
    }

    public void Clear()
    {
        _entries.Clear();
        _values.Clear();
    }

    public void Set(Guid entryId, string key, string? value) => _values[entryId][key] = value;

    public void Set(string key, string? value) => Set(_entries[^1].Id, key, value);

    public Guid Configure(
        string? version,
        string? mode,
        string? team,
        string? gameId)
    {
        var id = AddEntry();
        Set(id, Runtime.HockeyConfigKeys.Version, version);
        Set(id, Runtime.HockeyConfigKeys.Mode, mode);
        Set(id, Runtime.HockeyConfigKeys.Team, team);
        Set(id, Runtime.HockeyConfigKeys.GameId, gameId);
        return id;
    }

    public Task<IReadOnlyList<ConfigEntrySnapshot>> GetEntriesAsync(
        CancellationToken cancellationToken = default)
    {
        ThrowIfConfigured();
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<ConfigEntrySnapshot> snapshots = _entries
            .Select(entry => new ConfigEntrySnapshot(entry.Id, entry.Title))
            .ToList();
        return Task.FromResult(snapshots);
    }

    public Task<string?> GetStringAsync(
        Guid entryId,
        string key,
        CancellationToken cancellationToken = default)
    {
        ThrowIfConfigured();
        cancellationToken.ThrowIfCancellationRequested();
        var value = _values.TryGetValue(entryId, out var values)
            && values.TryGetValue(key, out var stored)
                ? stored
                : null;
        return Task.FromResult(value);
    }

    public Task<string?> GetSecretAsync(
        Guid entryId,
        string key,
        CancellationToken cancellationToken = default) =>
        GetStringAsync(entryId, key, cancellationToken);

    public Task SetStringAsync(
        Guid entryId,
        string key,
        string? value,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Set(entryId, key, value);
        return Task.CompletedTask;
    }

    public Task SetSecretAsync(
        Guid entryId,
        string key,
        string value,
        CancellationToken cancellationToken = default) =>
        SetStringAsync(entryId, key, value, cancellationToken);

    private void ThrowIfConfigured()
    {
        if (ReadException is not null)
        {
            throw ReadException;
        }
    }
}

/// <summary>
/// In-memory resource registry used by widget and integration tests. It applies the same naming and
/// media-type shape as the host and makes every registered handle inspectable.
/// </summary>
internal sealed class StubUiResourceRegistry : IUiResourceRegistry
{
    private readonly Dictionary<string, UiResource> _resources = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, UiResource> Resources => _resources;

    public Task<UiResource> RegisterAsync(
        string name,
        ReadOnlyMemory<byte> content,
        string mediaType,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var resource = new UiResource
        {
            ResourceId = $"test:{name}",
            ContentHash = Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(content.Span)).ToLowerInvariant(),
            MediaType = mediaType,
            ByteLength = content.Length,
        };
        _resources[name] = resource;
        return Task.FromResult(resource);
    }

    public Task RemoveAsync(string name, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _resources.Remove(name);
        return Task.CompletedTask;
    }
}
