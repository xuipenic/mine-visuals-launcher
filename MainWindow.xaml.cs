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
        InstallStatus.Text = "Папка выбрана. Можно установить файл мода.";
    }

    private void ChooseFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Выбери папку .minecraft",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            SetGameDirectory(dialog.SelectedPath);
    }

    private void InstallJar_Click(object sender, RoutedEventArgs e)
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
            if (File.Exists(destination))
            {
                var backup = Path.Combine(modsDirectory, $"mine-visuals-100.backup-{DateTime.Now:yyyyMMdd-HHmmss}.jar");
                File.Copy(destination, backup);
            }
            File.Copy(dialog.FileName, destination, true);
            InstallStatus.Text = "Готово! MINE VISUALS 100 установлен в папку mods.";
            MessageBox.Show("Мод установлен. Запусти Minecraft через официальный лаунчер с профилем Fabric 1.21.1.", "MINE VISUALS LAUNCHER", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            InstallStatus.Text = "Не удалось установить файл.";
            MessageBox.Show(ex.Message, "Ошибка установки", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenMods_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_gameDirectory)) return;
        var path = Path.Combine(_gameDirectory, "mods");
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

    private static void OpenFolder(string path)
    {
        Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
    }
}
