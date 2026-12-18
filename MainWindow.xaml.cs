using System.Diagnostics;
using System.IO.Compression;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using System.Windows.Media.Imaging;
using System.Net.Http;
using System.Text.Json;

namespace MineVisualsLauncher;

public partial class MainWindow : Window
{
    private string? _gameDirectory;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(3) };
    private const string ModrinthApi = "https://api.modrinth.com/v2";

    public MainWindow()
    {
        InitializeComponent();
        var defaultPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");
        if (Directory.Exists(defaultPath))
            SetGameDirectory(defaultPath);
    }

    private string SelectedGameVersion => (GameVersionComboBox.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString() ?? "1.21.11";

    private void SetGameDirectory(string path)
    {
        _gameDirectory = path;
        GamePathText.Text = path;
        InstallButton.IsEnabled = true;
        BoostFpsButton.IsEnabled = true;
        LaunchGameButton.IsEnabled = true;
        OpenModsButton.IsEnabled = true;
        InstallModButton.IsEnabled = true;
        InstallResourcePackButton.IsEnabled = true;
        OpenResourcePacksButton.IsEnabled = true;
        InstallCrosshairButton.IsEnabled = true;
        BackupPackButton.IsEnabled = true;
        OpenLogsButton.IsEnabled = true;
        InstallStatus.Text = "Папка выбрана. Можно устанавливать моды и ресурспаки.";
    }


    // Навигация бокового меню: каждая кнопка выполняет реальное действие.
    private void Home_Click(object sender, RoutedEventArgs e)
    {
        InstallStatus.Text = string.IsNullOrWhiteSpace(_gameDirectory)
            ? "Выбери папку Minecraft, чтобы начать."
            : "Главная открыта. Лаунчер готов к работе.";
        if (HomeNavButton != null)
        {
            HomeNavButton.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(23, 40, 32));
            HomeNavButton.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(66, 230, 149));
        }
    }

    private void ModCatalog_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_gameDirectory))
        {
            MessageBox.Show("Сначала выбери папку Minecraft.", "Каталог модов", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var window = new ModCatalogWindow(_gameDirectory, SelectedGameVersion) { Owner = this };
        window.ShowDialog();
    }

    private void MyVisuals_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_gameDirectory))
        {
            MessageBox.Show("Сначала выбери папку Minecraft.", "Мои визуалы",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        OpenMods_Click(sender, e);
        InstallStatus.Text = "Открыта папка модов — здесь находятся установленные визуалы.";
    }

    private void Updates_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://github.com/xuipenic/mine-visuals-launcher/actions",
                UseShellExecute = true
            });
            InstallStatus.Text = "Открыта страница сборок и обновлений лаунчера на GitHub.";
        }
        catch (Exception ex) { ShowInstallError(ex); }
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        ChooseFolder_Click(sender, e);
    }


    private void ChooseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Выбери папку .minecraft",
            Multiselect = false
        };
        if (dialog.ShowDialog(this) == true)
            SetGameDirectory(dialog.FolderName);
    }

    // Скачивает последние совместимые Fabric-моды оптимизации из Modrinth.
    private async void BoostFps_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_gameDirectory)) return;

        var answer = MessageBox.Show(
            "Будут установлены совместимые версии Sodium, Lithium, FerriteCore, ImmediatelyFast и EntityCulling для Minecraft " + SelectedGameVersion + " / Fabric.\n\nСуществующие файлы с такими именами будут сохранены как резервные копии. Продолжить?",
            "БУСТ FPS • MINE VISUALS", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        BoostFpsButton.IsEnabled = false;
        InstallStatus.Text = "Подключаюсь к Modrinth и проверяю совместимость...";
        try
        {
            var modsDirectory = Path.Combine(_gameDirectory, "mods");
            Directory.CreateDirectory(modsDirectory);

            // Fabric API включён в набор, так как он требуется многим Fabric-модам.
            var projects = new[] { "sodium", "lithium", "ferrite-core", "immediatelyfast", "entityculling", "fabric-api" };
            var downloaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var installedCount = 0;

            foreach (var slug in projects)
            {
                InstallStatus.Text = $"Поиск совместимой версии: {slug}...";
                var gameVersions = Uri.EscapeDataString(JsonSerializer.Serialize(new[] { SelectedGameVersion }));
                var url = $"{ModrinthApi}/project/{Uri.EscapeDataString(slug)}/version?game_versions={gameVersions}&loaders=%5B%22fabric%22%5D";
                using var response = await Http.GetAsync(url);
                response.EnsureSuccessStatusCode();
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                var versions = json.RootElement;
                if (versions.ValueKind != JsonValueKind.Array || versions.GetArrayLength() == 0)
                    throw new InvalidOperationException($"Modrinth не нашёл версию {slug}, совместимую с Minecraft {SelectedGameVersion} / Fabric.");

                var latest = versions[0];
                var files = latest.GetProperty("files");
                JsonElement selected = default;
                foreach (var file in files.EnumerateArray())
                {
                    if (file.TryGetProperty("primary", out var primary) && primary.GetBoolean())
                    {
                        selected = file;
                        break;
                    }
                }
                if (selected.ValueKind == JsonValueKind.Undefined)
                    selected = files[0];

                var fileName = selected.GetProperty("filename").GetString();
                var downloadUrl = selected.GetProperty("url").GetString();
                if (string.IsNullOrWhiteSpace(fileName) || string.IsNullOrWhiteSpace(downloadUrl))
                    throw new InvalidOperationException($"Modrinth вернул неполные данные для {slug}.");

                if (!downloaded.Add(fileName)) continue;
                var destination = Path.Combine(modsDirectory, Path.GetFileName(fileName));
                InstallStatus.Text = $"Скачиваю {fileName}...";
                using var download = await Http.GetAsync(downloadUrl);
                download.EnsureSuccessStatusCode();
                var bytes = await download.Content.ReadAsByteArrayAsync();
                if (bytes.Length == 0) throw new InvalidOperationException($"Файл {fileName} оказался пустым.");

                BackupIfExists(destination);
                await File.WriteAllBytesAsync(destination, bytes);
                installedCount++;
            }

            InstallStatus.Text = $"Готово! Установлено модов оптимизации: {installedCount}.";
            MessageBox.Show(
                $"Готово! Установлено файлов: {installedCount}.\n\nSodium • Lithium • FerriteCore • ImmediatelyFast • EntityCulling • Fabric API\n\nЗапусти профиль Fabric " + SelectedGameVersion + ". Для отката удали эти файлы из папки mods — резервные копии останутся рядом.",
                "БУСТ FPS • УСТАНОВКА ЗАВЕРШЕНА", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            InstallStatus.Text = "Не удалось завершить установку буста FPS.";
            MessageBox.Show($"Ошибка загрузки или установки:\n{ex.Message}\n\nПроверь подключение к интернету и попробуй ещё раз.", "БУСТ FPS", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            BoostFpsButton.IsEnabled = true;
        }
    }

    // Установка MINE VISUALS с сохранением совместимости с прежней кнопкой.
    private void InstallJar_Click(object sender, RoutedEventArgs e) => InstallMineVisuals();

    private void InstallMineVisuals()
    {
        if (string.IsNullOrWhiteSpace(_gameDirectory)) return;
        var dialog = new OpenFileDialog
        {
            Title = "Выбери MINE VISUALS 100",
            Filter = "Minecraft mod (*.jar)|*.jar",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var modsDirectory = Path.Combine(_gameDirectory, "mods");
            Directory.CreateDirectory(modsDirectory);
            var destination = Path.Combine(modsDirectory, "mine-visuals-100.jar");
            BackupIfExists(destination);
            File.Copy(dialog.FileName, destination, true);
            InstallStatus.Text = "MINE VISUALS 100 установлен в папку mods.";
            MessageBox.Show("Мод установлен. Запусти Minecraft через официальный лаунчер с подходящим профилем Fabric.", "MINE VISUALS LAUNCHER", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowInstallError(ex); }
    }

    private void InstallMod_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_gameDirectory)) return;
        var dialog = new OpenFileDialog
        {
            Title = "Выбери мод Minecraft",
            Filter = "Файлы модов (*.jar)|*.jar",
            Multiselect = true,
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var target = Path.Combine(_gameDirectory, "mods");
            Directory.CreateDirectory(target);
            var installed = 0;
            foreach (var file in dialog.FileNames)
            {
                var destination = Path.Combine(target, Path.GetFileName(file));
                if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
                    continue;
                BackupIfExists(destination);
                File.Copy(file, destination, true);
                installed++;
            }
            InstallStatus.Text = $"Установлено модов: {installed}. Папка: mods.";
            MessageBox.Show($"Установлено файлов модов: {installed}.\nПроверь совместимость с версией Minecraft, загрузчиком (Fabric/Forge/NeoForge) и зависимостями.", "Установка модов", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowInstallError(ex); }
    }

    private void InstallSkin_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выбери PNG-файл своего скина",
            Filter = "Minecraft skin (*.png)|*.png",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            using (var stream = File.OpenRead(dialog.FileName))
            {
                var image = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                if ((image.PixelWidth != 64 || image.PixelHeight != 64) &&
                    (image.PixelWidth != 64 || image.PixelHeight != 32))
                {
                    MessageBox.Show("Нужен PNG-скин размером 64×64 или 64×32 пикселя.", "Неверный размер скина", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            var skinDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "MINE VISUALS", "Skins");
            Directory.CreateDirectory(skinDirectory);
            var savedSkin = Path.Combine(skinDirectory, "my-skin.png");
            File.Copy(dialog.FileName, savedSkin, true);
            InstallStatus.Text = "Скин сохранён. Открываю официальный сайт для применения.";
            MessageBox.Show("Файл скина сохранён на компьютере. Сейчас откроется официальный сайт Minecraft — войди там и загрузи выбранный PNG. Лаунчер не запрашивает пароль Microsoft.", "Свой скин", MessageBoxButton.OK, MessageBoxImage.Information);
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://www.minecraft.net/msaprofile/mygames/editskin",
                UseShellExecute = true
            });
        }
        catch (Exception ex) { ShowInstallError(ex); }
    }

    private void InstallCrosshair_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_gameDirectory)) return;
        var dialog = new OpenFileDialog
        {
            Title = "Выбери ресурспак с новым прицелом",
            Filter = "Ресурспак Minecraft (*.zip)|*.zip",
            Multiselect = true,
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var target = Path.Combine(_gameDirectory, "resourcepacks");
            Directory.CreateDirectory(target);
            var installed = 0;
            foreach (var file in dialog.FileNames)
            {
                var destination = Path.Combine(target, Path.GetFileName(file));
                if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
                    continue;
                BackupIfExists(destination);
                File.Copy(file, destination, true);
                installed++;
            }
            InstallStatus.Text = $"Установлено паков прицела: {installed}. Включи их в настройках ресурсов.";
            MessageBox.Show($"Установлено ресурспаков: {installed}.\nОткрой Minecraft → Настройки → Наборы ресурсов и включи нужный пак. Выбирай пак, который изменяет текстуру прицела (crosshair).", "Новый прицел", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowInstallError(ex); }
    }

    private void InstallResourcePack_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_gameDirectory)) return;
        var dialog = new OpenFileDialog
        {
            Title = "Выбери ресурспак Minecraft",
            Filter = "Ресурспаки (*.zip)|*.zip",
            Multiselect = true,
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var target = Path.Combine(_gameDirectory, "resourcepacks");
            Directory.CreateDirectory(target);
            var installed = 0;
            foreach (var file in dialog.FileNames)
            {
                var destination = Path.Combine(target, Path.GetFileName(file));
                if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
                    continue;
                BackupIfExists(destination);
                File.Copy(file, destination, true);
                installed++;
            }
            InstallStatus.Text = $"Установлено ресурспаков: {installed}. Папка: resourcepacks.";
            MessageBox.Show($"Установлено ресурспаков: {installed}.\nОткрой Minecraft → Настройки → Наборы ресурсов, чтобы включить их.", "Установка ресурспаков", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowInstallError(ex); }
    }

    private void BackupPack_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_gameDirectory) || !Directory.Exists(_gameDirectory)) return;
        try
        {
            var folders = new[] { "mods", "config", "resourcepacks" };
            var existing = folders.Select(name => (Name: name, Path: Path.Combine(_gameDirectory, name)))
                .Where(item => Directory.Exists(item.Path)).ToArray();
            if (existing.Length == 0)
            {
                MessageBox.Show("Пока нечего сохранять. Сначала установи моды или ресурспаки.", "Резервная копия", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var backupDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MINE VISUALS Backups");
            Directory.CreateDirectory(backupDirectory);
            var archivePath = Path.Combine(backupDirectory, $"minecraft-pack-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
            using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
            {
                foreach (var folder in existing)
                {
                    foreach (var file in Directory.EnumerateFiles(folder.Path, "*", SearchOption.AllDirectories))
                    {
                        var relative = Path.GetRelativePath(_gameDirectory, file).Replace('\\', '/');
                        archive.CreateEntryFromFile(file, relative, CompressionLevel.Optimal);
                    }
                }
            }
            InstallStatus.Text = $"Резервная копия создана: {Path.GetFileName(archivePath)}";
            MessageBox.Show($"Готово! Сохранены папки mods, config и resourcepacks (если они есть).\n\nФайл: {archivePath}", "Резервная копия создана", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { ShowInstallError(ex); }
    }

    private async void CheckJava_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            InstallStatus.Text = "Проверяю Java...";
            var startInfo = new ProcessStartInfo
            {
                FileName = "java",
                Arguments = "-version",
                UseShellExecute = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            };
            using var process = Process.Start(startInfo);
            if (process == null) throw new InvalidOperationException("Не удалось запустить Java.");
            var errorTask = process.StandardError.ReadToEndAsync();
            var outputTask = process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            var output = (await errorTask) + (await outputTask);
            if (process.ExitCode != 0)
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(output) ? "Команда java завершилась с ошибкой." : output.Trim());
            var firstLine = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Java найдена";
            InstallStatus.Text = firstLine;
            MessageBox.Show($"Java обнаружена!\n{firstLine}\n\nДля Minecraft 1.21.x и 26.1 обычно требуется Java 21 или новее. Если игра не запускается, проверь версию Java в профиле официального лаунчера.", "Проверка Java", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            InstallStatus.Text = "Java не найдена в PATH.";
            MessageBox.Show("Не удалось обнаружить Java через команду java. Установи или выбери подходящую Java в настройках официального Minecraft Launcher.\n\n" + ex.Message, "Java не найдена", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenLogs_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_gameDirectory)) return;
        var logsDirectory = Path.Combine(_gameDirectory, "logs");
        Directory.CreateDirectory(logsDirectory);
        var latestLog = Path.Combine(logsDirectory, "latest.log");
        OpenFolder(File.Exists(latestLog) ? latestLog : logsDirectory);
        InstallStatus.Text = File.Exists(latestLog) ? "Открыт latest.log — последний журнал Minecraft." : "Открыта папка logs. Запусти игру, чтобы появился latest.log.";
    }

    private static void BackupIfExists(string destination)
    {
        if (!File.Exists(destination)) return;
        var directory = Path.GetDirectoryName(destination)!;
        var name = Path.GetFileNameWithoutExtension(destination);
        var extension = Path.GetExtension(destination);
        var backup = Path.Combine(directory, $"{name}.backup-{DateTime.Now:yyyyMMdd-HHmmss}{extension}");
        File.Copy(destination, backup, false);
    }

    private void OpenMods_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_gameDirectory)) return;
        var path = Path.Combine(_gameDirectory, "mods");
        Directory.CreateDirectory(path);
        OpenFolder(path);
    }

    private void OpenResourcePacks_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_gameDirectory)) return;
        var path = Path.Combine(_gameDirectory, "resourcepacks");
        Directory.CreateDirectory(path);
        OpenFolder(path);
    }


    private void LaunchGame_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_gameDirectory) || !Directory.Exists(_gameDirectory))
        {
            MessageBox.Show("Сначала выбери существующую папку Minecraft.", "Запуск игры",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            var candidates = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                    "Minecraft Launcher", "MinecraftLauncher.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    "Minecraft Launcher", "MinecraftLauncher.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", "Minecraft Launcher", "MinecraftLauncher.exe")
            };
            var launcherPath = candidates.FirstOrDefault(File.Exists);

            if (!string.IsNullOrWhiteSpace(launcherPath))
            {
                Process.Start(new ProcessStartInfo { FileName = launcherPath, UseShellExecute = true });
            }
            else
            {
                // Try the Microsoft Store app package installation.
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "shell:AppsFolder\\Microsoft.4297127D64EC6_8wekyb3d8bbwe!Minecraft",
                    UseShellExecute = true
                });
            }

            InstallStatus.Text = $"Открываю Minecraft Launcher. Выбери профиль Fabric {SelectedGameVersion} и нажми «Играть».";
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось открыть Minecraft Launcher. Убедись, что он установлен.\n\n" + ex.Message,
                "Запуск игры", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenGame_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_gameDirectory) && Directory.Exists(_gameDirectory))
            OpenFolder(_gameDirectory);
        else
            MessageBox.Show("Сначала выбери папку Minecraft.", "MINE VISUALS LAUNCHER", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void ShowInstallError(Exception ex)
    {
        InstallStatus.Text = "Не удалось установить файлы.";
        MessageBox.Show(ex.Message, "Ошибка установки", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private static void OpenFolder(string path)
    {
        Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
    }
}
