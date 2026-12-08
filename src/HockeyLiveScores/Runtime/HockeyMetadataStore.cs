using System.Text;
using System.Text.Json;

namespace HockeyLiveScores.Runtime;

/// <summary>
/// Reads and writes the small metadata document under the host-provided data directory
/// (<c>MACRO_DECK_PLUGIN_DATA_DIRECTORY</c>). Missing, unreadable and corrupt documents are treated as
/// empty. Writes go to a temporary file in the same directory and are moved into place atomically.
/// </summary>
public sealed class HockeyMetadataStore : IDisposable
{
    private const string FileName = "hockey-metadata.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    private readonly string? _directory;
    private readonly string? _path;
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    public HockeyMetadataStore(string? dataDirectory)
    {
        _directory = string.IsNullOrWhiteSpace(dataDirectory)
            ? null
            : Path.GetFullPath(dataDirectory);

        _path = _directory is null ? null : Path.Combine(_directory, FileName);
    }

    public string? FilePath => _path;

    public HockeyMetadata Load()
    {
        if (_path is null)
        {
            return HockeyMetadata.Empty;
        }

        try
        {
            if (!File.Exists(_path))
            {
                return HockeyMetadata.Empty;
            }

            var json = File.ReadAllText(_path, Encoding.UTF8);
            return JsonSerializer.Deserialize<HockeyMetadata>(json, JsonOptions) ?? HockeyMetadata.Empty;
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException
            or JsonException
            or NotSupportedException)
        {
            return HockeyMetadata.Empty;
        }
    }

    public async Task SaveAsync(HockeyMetadata metadata, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(metadata);

        if (_directory is null || _path is null)
        {
            return;
        }

        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        string? temporaryPath = null;

        try
        {
            Directory.CreateDirectory(_directory);
            temporaryPath = Path.Combine(
                _directory,
                string.Create(
                    System.Globalization.CultureInfo.InvariantCulture,
                    $"{FileName}.{Guid.NewGuid():N}.tmp"));

            var json = JsonSerializer.Serialize(metadata, JsonOptions);
            await File.WriteAllTextAsync(
                    temporaryPath,
                    json,
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                    cancellationToken)
                .ConfigureAwait(false);

            File.Move(temporaryPath, _path, overwrite: true);
            temporaryPath = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Persistence is best effort; the in-memory snapshot remains authoritative for this run.
        }
        finally
        {
            if (temporaryPath is not null)
            {
                try
                {
                    File.Delete(temporaryPath);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Nothing useful can be done about a leftover temporary file.
                }
            }

            _writeGate.Release();
        }
    }

    public void Dispose()
    {
        _writeGate.Dispose();
    }
}
