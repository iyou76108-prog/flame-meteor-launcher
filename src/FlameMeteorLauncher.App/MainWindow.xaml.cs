using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using FlameMeteorLauncher.App.Models;
using FlameMeteorLauncher.App.Services;

namespace FlameMeteorLauncher.App;

public partial class MainWindow : Window
{
    private readonly AuthenticationService _authentication = new();
    private readonly JavaRuntimeService _javaRuntime = new();
    private readonly MinecraftInstallerService _minecraftInstaller = new();
    private readonly MinecraftLaunchService _minecraftLauncher = new();
    private readonly UpdateService _updateService = new();

    private LauncherSettings _settings = SettingsService.Load();
    private MinecraftSession? _session;
    private Process? _minecraftProcess;
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        LoadSettingsIntoControls();
        Navigate("Home");
        UpdateAccountUi();
    }

    private void LoadSettingsIntoControls()
    {
        GameDirectoryTextBox.Text = _settings.GameDirectory;
        JavaPathTextBox.Text = _settings.JavaPath;
        ClientIdTextBox.Text = _settings.MicrosoftClientId;
        OfflinePlayerNameTextBox.Text = _settings.OfflinePlayerName;

        var selected = MemoryComboBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item =>
                string.Equals(item.Content?.ToString(), _settings.MemoryMb.ToString(), StringComparison.Ordinal));
        MemoryComboBox.SelectedItem = selected ?? MemoryComboBox.Items.OfType<ComboBoxItem>().FirstOrDefault();
    }

    private bool SaveSettingsFromControls()
    {
        try
        {
            var directory = GameDirectoryTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(directory))
                throw new InvalidOperationException("Укажи папку для игрового профиля.");

            _settings.GameDirectory = Path.GetFullPath(directory);
            _settings.JavaPath = JavaPathTextBox.Text.Trim();
            if (!string.IsNullOrWhiteSpace(_settings.JavaPath))
                _settings.JavaPath = Path.GetFullPath(_settings.JavaPath);
            _settings.MicrosoftClientId = ClientIdTextBox.Text.Trim();
            _settings.OfflinePlayerName = OfflinePlayerNameTextBox.Text.Trim();

            var memoryText = (MemoryComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString();
            if (!int.TryParse(memoryText, out var memoryMb))
                memoryMb = 4096;
            _settings.MemoryMb = Math.Clamp(memoryMb, 2048, 32768);

            SettingsService.Save(_settings);
            InstallStatusText.Text = "Настройки сохранены.";
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Настройки Flame Meteor",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    private void Navigation_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string page })
            Navigate(page);
    }

    private void AccountShortcut_Click(object sender, RoutedEventArgs e) => Navigate("Account");
    private void VersionButton_Click(object sender, RoutedEventArgs e) => Navigate("Versions");

    private async void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        if (_session is null)
        {
            Navigate("Account");
            MessageBox.Show(this,
                "Сначала выбери локальный ник или войди через Microsoft в разделе «Аккаунт».",
                "Flame Meteor",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        await PrepareAndLaunchAsync(launchWhenReady: true);
    }

    private async void InstallGameButton_Click(object sender, RoutedEventArgs e)
    {
        await PrepareAndLaunchAsync(launchWhenReady: false);
    }

    private async Task PrepareAndLaunchAsync(bool launchWhenReady)
    {
        if (_busy) return;
        if (!SaveSettingsFromControls()) return;
        if (launchWhenReady && _session is null)
        {
            Navigate("Account");
            return;
        }

        _busy = true;
        SetBusyState(true);
        InstallProgressBar.Value = 0;
        var progress = new Progress<InstallProgress>(item =>
        {
            InstallStatusText.Text = item.Detail;
            InstallProgressBar.Value = item.Percentage;
        });

        try
        {
            Directory.CreateDirectory(_settings.GameDirectory);
            InstallStatusText.Text = "Проверяем Java 21…";
            var javaPath = string.IsNullOrWhiteSpace(_settings.JavaPath)
                ? await _javaRuntime.EnsureJava21Async(_settings.GameDirectory, progress)
                : await _javaRuntime.ValidateJavaPathAsync(_settings.JavaPath);

            var profile = await _minecraftInstaller.InstallAsync(
                _settings.GameDirectory, javaPath, progress);

            InstallStatusText.Text = "Проверяем обязательные моды…";
            var mods = await ModpackInstaller.InstallOrRepairRequiredModsAsync(
                _settings.GameDirectory);

            if (!launchWhenReady)
            {
                InstallStatusText.Text = "Minecraft, Fabric и обязательные моды установлены.";
                var report = string.Join(
                    Environment.NewLine,
                    mods.Select(mod => "• " + mod.DisplayName + " " + mod.Version + ": " + mod.Status));
                MessageBox.Show(this,
                    "Профиль Flame Meteor готов.\n\n" + report,
                    "Flame Meteor — установка завершена",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            if (_session is null)
                throw new InvalidOperationException("Microsoft-сессия отсутствует. Войди в аккаунт снова.");

            InstallStatusText.Text = "Запускаем Minecraft…";
            var process = _minecraftLauncher.StartGame(
                profile, javaPath, _session, _settings.MemoryMb);
            _minecraftProcess = process;
            process.Exited += (_, _) =>
            {
                Dispatcher.Invoke(() =>
                {
                    InstallStatusText.Text =
                        "Minecraft завершил работу. Лог: " +
                        Path.Combine(SettingsService.SettingsDirectory, "logs", "minecraft-latest.log");
                });
            };

            InstallStatusText.Text = "Minecraft запущен. Приятной игры, " + _session.PlayerName + "!";
        }
        catch (Exception ex)
        {
            InstallStatusText.Text = "Не удалось подготовить профиль. Подробности в сообщении.";
            MessageBox.Show(this, ex.Message,
                "Flame Meteor — ошибка установки или запуска",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            _busy = false;
            SetBusyState(false);
        }
    }

    private void SetBusyState(bool busy)
    {
        AccountLoginButton.IsEnabled = !busy;
        OfflineLoginButton.IsEnabled = !busy;
        AccountLogoutButton.IsEnabled = !busy && _session is not null;
        InstallStatusText.Opacity = busy ? 1.0 : 0.85;
    }

    private async void SignInButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (!SaveSettingsFromControls()) return;

        if (string.IsNullOrWhiteSpace(_settings.MicrosoftClientId))
        {
            MessageBox.Show(this,
                "Сначала добавь Microsoft Client ID в разделе «Настройки».\n\n" +
                "Это публичный идентификатор приложения, а не пароль и не Client Secret.",
                "Нужен Microsoft Client ID",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Navigate("Settings");
            return;
        }

        _busy = true;
        SetBusyState(true);
        AccountLoginButton.Content = "ОЖИДАНИЕ MICROSOFT…";

        try
        {
            var session = await _authentication.SignInAsync(
                _settings.MicrosoftClientId,
                async message =>
                {
                    await Dispatcher.InvokeAsync(() =>
                        MessageBox.Show(this, message,
                            "Вход через Microsoft",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information)).Task;
                });

            _session = session;
            UpdateAccountUi();
            InstallStatusText.Text = "Вошёл в Minecraft как " + session.PlayerName + ".";
            MessageBox.Show(this,
                "Успешный вход!\n\nИгрок: " + session.PlayerName +
                "\nUUID: " + session.Uuid +
                "\n\nТеперь можно устанавливать профиль и запускать Minecraft.",
                "Flame Meteor — аккаунт подключён",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message,
                "Не удалось войти через Microsoft",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            AccountLoginButton.Content = "ВОЙТИ ЧЕРЕЗ MICROSOFT";
            _busy = false;
            SetBusyState(false);
        }
    }

    private void SignInOfflineButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;

        try
        {
            if (!SaveSettingsFromControls()) return;
            _session = MinecraftSession.CreateOffline(_settings.OfflinePlayerName);
            UpdateAccountUi();
            InstallStatusText.Text = "Выбран локальный профиль " + _session.PlayerName + ".";
            MessageBox.Show(this,
                "Локальный профиль готов.\n\nИгрок: " + _session.PlayerName +
                "\nUUID: " + _session.Uuid +
                "\n\nОн подходит для одиночной игры и серверов с offline-mode. " +
                "Серверы с online-mode=true требуют Microsoft-аккаунт с лицензией.",
                "Flame Meteor — локальный профиль",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message,
                "Не удалось создать локальный профиль",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void SignOutButton_Click(object sender, RoutedEventArgs e)
    {
        _session = null;
        _authentication.ClearCachedSignIn();
        UpdateAccountUi();
        InstallStatusText.Text = "Профиль закрыт. Кэш Microsoft очищен.";
    }

    private void UpdateAccountUi()
    {
        if (_session is null)
        {
            AccountNameText.Text = "Вы не вошли в аккаунт";
            AccountStatusText.Text = "♙  Не авторизован  ▾";
            AccountLoginButton.Visibility = Visibility.Visible;
            AccountLogoutButton.Visibility = Visibility.Collapsed;
        }
        else if (_session.IsOffline)
        {
            AccountNameText.Text = "Локальный профиль: " + _session.PlayerName;
            AccountStatusText.Text = "☄  " + _session.PlayerName + " · офлайн  ▾";
            AccountLoginButton.Visibility = Visibility.Visible;
            AccountLogoutButton.Visibility = Visibility.Visible;
        }
        else
        {
            AccountNameText.Text = "Microsoft: " + _session.PlayerName;
            AccountStatusText.Text = "♙  " + _session.PlayerName + "  ▾";
            AccountLoginButton.Visibility = Visibility.Collapsed;
            AccountLogoutButton.Visibility = Visibility.Visible;
        }
    }

    private async void ImportModsButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выбери архив Flame Meteor с тремя модами",
            Filter = "ZIP архивы (*.zip)|*.zip",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            InstallStatusText.Text = "Импортируем и проверяем три обязательных мода…";
            var imported = await ModpackArchiveService.ImportAsync(dialog.FileName);
            var report = string.Join(
                Environment.NewLine,
                imported.Select(item => "• " + item.DisplayName + " " +
                    item.Version + " — SHA-256 проверен"));

            InstallStatusText.Text = "Архив модов импортирован и проверен.";
            MessageBox.Show(this,
                "Моды сохранены в пользовательскую папку лаунчера.\n\n" + report +
                "\n\nТеперь нажми «ПРОВЕРИТЬ / ВОССТАНОВИТЬ МОДЫ».",
                "Flame Meteor — импорт завершён",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message,
                "Не удалось импортировать архив модов",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void VerifyModsButton_Click(object sender, RoutedEventArgs e)
    {
        if (!SaveSettingsFromControls()) return;
        try
        {
            var results = await ModpackInstaller.InstallOrRepairRequiredModsAsync(_settings.GameDirectory);
            var report = string.Join(
                Environment.NewLine,
                results.Select(result => "• " + result.DisplayName + " " +
                    result.Version + ": " + result.Status));

            MessageBox.Show(this,
                "Обязательные моды проверены.\n\n" + report +
                "\n\nПапка профиля:\n" + _settings.GameDirectory,
                "Flame Meteor — проверка модов",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message,
                "Не удалось проверить моды",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void BrowseJavaButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выбери Java 21 или новее",
            Filter = "Java executable (java.exe)|java.exe|Все файлы (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) == true)
            JavaPathTextBox.Text = dialog.FileName;
    }

    private void SaveSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (!SaveSettingsFromControls()) return;
        MessageBox.Show(this,
            "Настройки сохранены. Client ID и параметры запуска будут использоваться при следующем действии.",
            "Flame Meteor",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private async void CheckUpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            InstallStatusText.Text = "Проверяем GitHub Releases…";
            var release = await _updateService.GetLatestReleaseAsync();
            if (release is null)
            {
                MessageBox.Show(this,
                    "Пока нет опубликованных GitHub Releases. Проверка обновлений подключена; релизы появятся после публикации версии.",
                    "Flame Meteor — обновления",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var currentText = GetType().Assembly.GetName().Version?.ToString() ?? "0.1.0";
            var latestText = release.TagName.TrimStart('v', 'V');
            if (Version.TryParse(currentText, out var current) &&
                Version.TryParse(latestText, out var latest) &&
                latest > current)
            {
                if (string.IsNullOrWhiteSpace(release.AssetUrl))
                {
                    var open = MessageBox.Show(this,
                        "Найдена версия " + release.TagName + ", но Windows ZIP ещё не прикреплён. Открыть страницу релиза?",
                        "Flame Meteor — доступно обновление",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Information);
                    if (open == MessageBoxResult.Yes)
                        UpdateService.OpenReleasePage(release.PageUrl);
                    return;
                }

                var answer = MessageBox.Show(this,
                    "Найдена новая версия: " + release.TagName +
                    "\\nТекущая версия: " + currentText +
                    "\\n\\nСкачать обновление и заменить файлы после закрытия лаунчера?",
                    "Flame Meteor — доступно обновление",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);
                if (answer == MessageBoxResult.Yes)
                {
                    await _updateService.StartUpdateAsync(release);
                    Application.Current.Shutdown();
                }
            }
            else
            {
                MessageBox.Show(this,
                    "Установлена версия " + currentText +
                    ". Последний релиз: " + release.TagName + ".",
                    "Flame Meteor — обновления",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message,
                "Не удалось проверить обновления",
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

    protected override void OnClosed(EventArgs e)
    {
        _authentication.Dispose();
        _minecraftProcess?.Dispose();
        base.OnClosed(e);
    }
}
