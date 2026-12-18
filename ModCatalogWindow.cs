using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MineVisualsLauncher;

public sealed class ModCatalogWindow : Window
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(2) };
    private const string Api = "https://api.modrinth.com/v2";
    private readonly string _modsPath;
    private readonly TextBox _query = new();
    private readonly ListBox _results = new();
    private readonly ListBox _installed = new();
    private readonly TextBlock _status = new();
    private readonly Button _install = new();

    private readonly string _gameVersion;

    public ModCatalogWindow(string gameDirectory, string gameVersion)
    {
        _modsPath = Path.Combine(gameDirectory, "mods");
        _gameVersion = gameVersion;
        Title = "Каталог модов • MINE VISUALS";
        Width = 900;
        Height = 650;
        MinWidth = 760;
        MinHeight = 540;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Brush("#070B0D");
        Foreground = Brush("#EAF7EF");

        var root = new Grid { Margin = new Thickness(24) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Content = root;

        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
        heading.Children.Add(new TextBlock { Text = "КАТАЛОГ МОДОВ", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brush("#42E695") });
        heading.Children.Add(new TextBlock { Text = "Находи и устанавливай моды прямо отсюда", FontSize = 25, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 5, 0, 0) });
        heading.Children.Add(new TextBlock { Text = $"Modrinth • Minecraft {_gameVersion} • Fabric", FontSize = 12, Foreground = Brush("#81978D"), Margin = new Thickness(0, 5, 0, 0) });
        root.Children.Add(heading);

        var search = new DockPanel { Margin = new Thickness(0, 0, 0, 16), LastChildFill = true };
        Grid.SetRow(search, 1);
        _query.Height = 42;
        _query.FontSize = 14;
        _query.Padding = new Thickness(12, 9, 12, 9);
        _query.Background = Brush("#10191B");
        _query.Foreground = Brush("#EAF7EF");
        _query.BorderBrush = Brush("#244A32");
        _query.BorderThickness = new Thickness(1);
        _query.VerticalContentAlignment = VerticalAlignment.Center;
        _query.ToolTip = "Например: minimap, shaders, performance";
        _query.KeyDown += async (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) await SearchAsync(); };
        search.Children.Add(_query);
        var searchButton = MakeButton("НАЙТИ МОДЫ", true);
        searchButton.Margin = new Thickness(10, 0, 0, 0);
        searchButton.Width = 140;
        searchButton.Click += async (_, _) => await SearchAsync();
        DockPanel.SetDock(searchButton, Dock.Right);
        search.Children.Add(searchButton);
        root.Children.Add(search);

        var columns = new Grid();
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.85, GridUnitType.Star) });
        Grid.SetRow(columns, 2);
        root.Children.Add(columns);

        var left = new StackPanel();
        left.Children.Add(new TextBlock { Text = "РЕЗУЛЬТАТЫ ПОИСКА", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brush("#AFC4B7"), Margin = new Thickness(2, 0, 0, 9) });
        _results.Background = Brush("#10191B");
        _results.Foreground = Brush("#EAF7EF");
        _results.BorderBrush = Brush("#1B2B25");
        _results.SelectionChanged += (_, _) => _install.IsEnabled = _results.SelectedItem is ModEntry;
        left.Children.Add(_results);
        Grid.SetColumn(left, 0);
        columns.Children.Add(left);

        var right = new StackPanel();
        right.Children.Add(new TextBlock { Text = "УСТАНОВЛЕННЫЕ МОДЫ", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brush("#AFC4B7"), Margin = new Thickness(2, 0, 0, 9) });
        _installed.Background = Brush("#10191B");
        _installed.Foreground = Brush("#EAF7EF");
        _installed.BorderBrush = Brush("#1B2B25");
        right.Children.Add(_installed);
        var remove = MakeButton("УДАЛИТЬ ВЫБРАННЫЙ", false);
        remove.Margin = new Thickness(0, 10, 0, 0);
        remove.Click += (_, _) => RemoveSelected();
        right.Children.Add(remove);
        Grid.SetColumn(right, 2);
        columns.Children.Add(right);

        var footer = new DockPanel { Margin = new Thickness(0, 16, 0, 0) };
        Grid.SetRow(footer, 3);
        _status.Text = "Выбери мод или введи название в поиск.";
        _status.Foreground = Brush("#A5BBAA");
        _status.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(_status);
        _install.Content = "УСТАНОВИТЬ ВЫБРАННЫЙ";
        _install.IsEnabled = false;
        _install.Width = 190;
        _install.Click += async (_, _) => await InstallSelectedAsync();
        DockPanel.SetDock(_install, Dock.Right);
        footer.Children.Add(_install);
        root.Children.Add(footer);

        RefreshInstalled();
    }

    private static SolidColorBrush Brush(string color) => new((Color)ColorConverter.ConvertFromString(color));
    private static Button MakeButton(string text, bool primary) => new()
    {
        Content = text,
        Height = 42,
        Padding = new Thickness(15, 8, 15, 8),
        FontWeight = FontWeights.Bold,
        FontSize = 11,
        Foreground = Brush(primary ? "#06120B" : "#D9EAE0"),
        Background = Brush(primary ? "#42E695" : "#1B2925"),
        BorderThickness = new Thickness(0),
        Cursor = System.Windows.Input.Cursors.Hand
    };

    private async Task SearchAsync()
    {
        var query = _query.Text.Trim();
        if (query.Length == 0) { _status.Text = "Введи название мода."; return; }
        try
        {
            _status.Text = "Ищу на Modrinth...";
            _results.Items.Clear();
            var facets = Uri.EscapeDataString("[[\"project_type:mod\"]]");
            var url = $"{Api}/search?query={Uri.EscapeDataString(query)}&facets={facets}&limit=30";
            using var response = await Http.GetAsync(url);
            response.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            foreach (var hit in doc.RootElement.GetProperty("hits").EnumerateArray())
            {
                var id = hit.GetProperty("project_id").GetString() ?? "";
                var slug = hit.TryGetProperty("slug", out var s) ? s.GetString() ?? "" : "";
                var title = hit.TryGetProperty("title", out var t) ? t.GetString() ?? slug : slug;
                var description = hit.TryGetProperty("description", out var d) ? d.GetString() ?? "" : "";
                var downloads = hit.TryGetProperty("downloads", out var dl) ? dl.GetInt64() : 0;
                _results.Items.Add(new ModEntry(id, title, slug, description, downloads));
            }
            _status.Text = _results.Items.Count == 0 ? "Ничего не найдено. Попробуй другой запрос." : $"Найдено модов: {_results.Items.Count}. Совместимость проверяется перед установкой.";
        }
        catch (Exception ex) { _status.Text = "Ошибка поиска: " + ex.Message; }
    }

    private async Task InstallSelectedAsync()
    {
        if (_results.SelectedItem is not ModEntry mod) return;
        _install.IsEnabled = false;
        try
        {
            Directory.CreateDirectory(_modsPath);
            _status.Text = $"Проверяю совместимость {mod.Title}...";
            var installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await InstallProjectAsync(mod.Id, installed, 0);
            RefreshInstalled();
            _status.Text = $"Готово! Установлено файлов: {installed.Count}.";
            MessageBox.Show($"Мод «{mod.Title}» установлен вместе с обязательными зависимостями (если они указаны автором).\n\nВерсия игры: Minecraft {_gameVersion} / Fabric.", "Установка завершена", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            _status.Text = "Не удалось установить мод.";
            MessageBox.Show("Установка остановлена:\n" + ex.Message, "Каталог модов", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally { _install.IsEnabled = _results.SelectedItem is ModEntry; }
    }

    private async Task InstallProjectAsync(string projectId, HashSet<string> installed, int depth)
    {
        if (depth > 8) throw new InvalidOperationException("Слишком много уровней зависимостей. Установка отменена.");
        var gameVersions = Uri.EscapeDataString(JsonSerializer.Serialize(new[] { _gameVersion }));
        var url = $"{Api}/project/{Uri.EscapeDataString(projectId)}/version?game_versions={gameVersions}&loaders=%5B%22fabric%22%5D";
        using var response = await Http.GetAsync(url);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var versions = doc.RootElement;
        if (versions.ValueKind != JsonValueKind.Array || versions.GetArrayLength() == 0)
            throw new InvalidOperationException($"Нет версии для Minecraft {_gameVersion} / Fabric (ID: {projectId}).");

        var version = versions[0];
        if (version.TryGetProperty("dependencies", out var dependencies))
        {
            foreach (var dep in dependencies.EnumerateArray())
            {
                var required = dep.TryGetProperty("dependency_type", out var type) && type.GetString() == "required";
                if (required && dep.TryGetProperty("project_id", out var depId) && depId.ValueKind == JsonValueKind.String)
                {
                    var id = depId.GetString()!;
                    if (!installed.Contains(id)) await InstallProjectAsync(id, installed, depth + 1);
                }
            }
        }

        if (installed.Contains(projectId)) return;
        var files = version.GetProperty("files");
        JsonElement selected = default;
        foreach (var file in files.EnumerateArray())
            if (file.TryGetProperty("primary", out var primary) && primary.GetBoolean()) { selected = file; break; }
        if (selected.ValueKind == JsonValueKind.Undefined) selected = files[0];

        var fileName = selected.GetProperty("filename").GetString();
        var downloadUrl = selected.GetProperty("url").GetString();
        if (string.IsNullOrWhiteSpace(fileName) || string.IsNullOrWhiteSpace(downloadUrl))
            throw new InvalidOperationException("Modrinth вернул неполные данные о файле.");
        var safeName = Path.GetFileName(fileName);
        var destination = Path.Combine(_modsPath, safeName);
        _status.Text = "Скачиваю " + safeName + "...";
        using var download = await Http.GetAsync(downloadUrl);
        download.EnsureSuccessStatusCode();
        var bytes = await download.Content.ReadAsByteArrayAsync();
        if (bytes.Length == 0) throw new InvalidOperationException("Скачанный файл пустой: " + safeName);
        if (File.Exists(destination))
        {
            var backup = Path.Combine(_modsPath, Path.GetFileNameWithoutExtension(safeName) + ".backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".jar");
            File.Copy(destination, backup, false);
        }
        var temp = destination + ".download";
        await File.WriteAllBytesAsync(temp, bytes);
        File.Move(temp, destination, true);
        installed.Add(projectId);
    }

    private void RefreshInstalled()
    {
        _installed.Items.Clear();
        if (!Directory.Exists(_modsPath)) return;
        foreach (var file in Directory.EnumerateFiles(_modsPath, "*.jar").OrderBy(Path.GetFileName))
            _installed.Items.Add(new InstalledMod(Path.GetFileName(file), file));
    }

    private void RemoveSelected()
    {
        if (_installed.SelectedItem is not InstalledMod mod) return;
        var answer = MessageBox.Show($"Удалить {mod.Name} из папки mods?", "Удаление мода", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        try
        {
            File.Delete(mod.Path);
            RefreshInstalled();
            _status.Text = "Файл удалён. Резервные копии не затронуты.";
        }
        catch (Exception ex) { _status.Text = "Ошибка удаления: " + ex.Message; }
    }

    private sealed record ModEntry(string Id, string Title, string Slug, string Description, long Downloads)
    {
        public override string ToString() => $"{Title}\n{Description}\n⬇ {Downloads:N0} загрузок • {Slug}";
    }
    private sealed record InstalledMod(string Name, string Path)
    {
        public override string ToString() => Name;
    }
}
