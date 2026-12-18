using System.IO;
using System.Windows;
using System.Windows.Controls;
using FlameMeteorLauncher.App.Services;

namespace FlameMeteorLauncher.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Navigate("Home");
    }

    private void Navigation_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string page })
        {
            Navigate(page);
        }
    }

    private void AccountShortcut_Click(object sender, RoutedEventArgs e)
    {
        Navigate("Account");
    }

    private void VersionButton_Click(object sender, RoutedEventArgs e)
    {
        Navigate("Versions");
    }

    private void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "Первый экран Flame Meteor Launcher готов.\n\n" +
            "Дальше подключим установку Minecraft 1.21.11, Fabric Loader, " +
            "проверку трёх обязательных модов и реальный запуск игры.\n\n" +
            "Сейчас кнопка запуска демонстрационная.",
            "Flame Meteor Launcher",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private async void VerifyModsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var gameDirectory = Path.Combine(roaming, ".minecraft", "flame-meteor");

            var results = await ModpackInstaller.InstallOrRepairRequiredModsAsync(gameDirectory);
            var report = string.Join(
                Environment.NewLine,
                results.Select(result => $"• {result.DisplayName} {result.Version}: {result.Status}"));

            MessageBox.Show(
                $"Обязательные моды проверены.\n\n{report}\n\nПапка профиля:\n{gameDirectory}",
                "Flame Meteor — проверка модов",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                "Не удалось проверить моды",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void Navigate(string page)
    {
        HomePage.Visibility = Visibility.Collapsed;
        VersionsPage.Visibility = Visibility.Collapsed;
        ModsPage.Visibility = Visibility.Collapsed;
        AccountPage.Visibility = Visibility.Collapsed;
        SettingsPage.Visibility = Visibility.Collapsed;

        switch (page)
        {
            case "Versions":
                VersionsPage.Visibility = Visibility.Visible;
                PageTitle.Text = "Версии";
                break;
            case "Mods":
                ModsPage.Visibility = Visibility.Visible;
                PageTitle.Text = "Моды";
                break;
            case "Account":
                AccountPage.Visibility = Visibility.Visible;
                PageTitle.Text = "Аккаунт";
                break;
            case "Settings":
                SettingsPage.Visibility = Visibility.Visible;
                PageTitle.Text = "Настройки";
                break;
            default:
                HomePage.Visibility = Visibility.Visible;
                PageTitle.Text = "Главная";
                break;
        }
    }
}
