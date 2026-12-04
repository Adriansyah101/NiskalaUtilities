using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Niskala.Cleaner.Rules;
using Niskala.UI.ViewModels;

namespace Niskala.UI.Services;

public sealed class CleanBrandIconResolver
{
    public const int DecodeSize = 24;

    private readonly ConcurrentDictionary<string, Lazy<Task<string?>>> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ImageSource?> _images = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<BrowserDefinition, string?> _find;
    private readonly Func<string, Task<string?>> _extract;
    private readonly ILogger _logger;

    public CleanBrandIconResolver(Func<BrowserDefinition, string?> find, Func<string, Task<string?>> extract, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(find);
        ArgumentNullException.ThrowIfNull(extract);
        ArgumentNullException.ThrowIfNull(logger);
        _find = find;
        _extract = extract;
        _logger = logger;
    }

    public Task<string?> FileAsync(BrowserDefinition browser)
    {
        ArgumentNullException.ThrowIfNull(browser);
        return _files.GetOrAdd(browser.Id, _ => new Lazy<Task<string?>>(() => LoadAsync(browser))).Value;
    }

    public async Task ApplyAsync(CleanGroupRow group)
    {
        ArgumentNullException.ThrowIfNull(group);
        if (group.Browser is not { } browser)
        {
            return;
        }

        if (_images.TryGetValue(browser.Id, out ImageSource? cached))
        {
            group.Icon = cached;
            return;
        }

        string? file = await FileAsync(browser);
        if (!_images.TryGetValue(browser.Id, out ImageSource? image))
        {
            image = file is null ? null : new BitmapImage(new Uri(file)) { DecodePixelWidth = DecodeSize, DecodePixelType = DecodePixelType.Logical };
            _images[browser.Id] = image;
        }

        group.Icon = image;
    }

    private async Task<string?> LoadAsync(BrowserDefinition browser)
    {
        try
        {
            string? program = await Task.Run(() => _find(browser)).ConfigureAwait(false);
            return program is null ? null : await _extract(program).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            UiLog.IconLoadFailed(_logger, browser.Id, ex);
            return null;
        }
    }
}
