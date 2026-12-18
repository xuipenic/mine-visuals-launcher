using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace MineVisualsLauncher;

public partial class MainWindow : Window
{
    private string? _gameDirectory;

    public MainWindow()
    {
        InitializeComponent();
        var defaultPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");
        if (Directory.Exists(defaultPath))
            SetGameDirectory(defaultPath);
    }

    private void SetGameDirectory(string path)
    {
        _gameDirectory = path;
        GamePathText.Text = path;
        InstallButton.IsEnabled = true;
        OpenModsButton.IsEnabled = true;
        InstallModButton.IsEnabled = true;
        InstallResourcePackButton.IsEnabled = true;
        OpenResourcePacksButton.IsEnabled = true;
        InstallStatus.Text = "Папка выбрана. Можно устанавливать моды и ресурспаки.";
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
