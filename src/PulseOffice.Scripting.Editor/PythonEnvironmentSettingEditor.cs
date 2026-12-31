using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Platform;
using PulseOffice.Scripting.CPython;
using PulseOffice.Settings;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Settings;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Scripting.Editor;

public sealed record PythonEnvironmentServices(
    IPythonEnvironments Environments,
    IPythonPackages Packages,
    IPythonPackageRequirement Requirements,
    IPythonDownloadConsent Download,
    IDialogService Dialogs,
    IFileDialogService Files,
    Func<bool> IsEngineChosen);

public sealed class PythonEnvironmentField : SettingField
{
    private const string EnvironmentFile = "pyvenv.cfg";
    private readonly PythonEnvironmentServices _services;
    private readonly ComboBox _choice = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly Button _create;
    private readonly Button _browse;
    private readonly Button _delete;
    private readonly StackPanel _packages = new();
    private readonly StackPanel _details;
    private readonly TextBox _name = new() { PlaceholderText = "pandas==2.3", MaxLength = 200 };
    private readonly Button _install;
    private readonly Button _cancel;
    private readonly ProgressBar _progress = new() { IsIndeterminate = true, IsVisible = false };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, IsVisible = false };
    private readonly StackPanel _view;

    private IReadOnlyList<PythonEnvironment> _offered = [];
    private PythonEnvironment? _current;
    private CancellationTokenSource? _running;
    private int _loading;

    public PythonEnvironmentField(SettingEditorContext context, PythonEnvironmentServices services) : base(context)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _create = Action("macroEvents.new", CreateAsync);
        _browse = Action("settings.browse", BrowseAsync);
        _delete = Action("list.remove", DeleteAsync);
        _install = Action("dictionaries.install", InstallAsync);
        _cancel = Command("prompt.cancel", () => _running?.Cancel());
        _cancel.IsVisible = false;
        AutomationProperties.SetName(_choice, Definition.TitleKey is { } title ? context.Text(title) : string.Empty);
        AutomationProperties.SetName(_name, context.Text("python.packages"));
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        _choice.SelectionChanged += (_, _) => Choose();
        _name.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            _ = InstallAsync();
        };

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Children = { _create, _browse, _delete } }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingSmall)
            .Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0));
        Grid.SetColumn(buttons, 1);
        row.Children.Add(_choice);
        row.Children.Add(buttons);

        var add = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        _install.Sized(Button.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0));
        Grid.SetColumn(_install, 1);
        add.Children.Add(_name);
        add.Children.Add(_install);

        var caption = new TextBlock { Text = context.Text("python.packages"), FontWeight = FontWeight.Medium }
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);
        _packages.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall / 2);
        var list = new ScrollViewer { Content = _packages }.Sized(ScrollViewer.MaxHeightProperty, m => m.Scaled(180));
        _details = new StackPanel { Children = { caption, list, add } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        var state = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") };
        _status.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        _progress.VerticalAlignment = VerticalAlignment.Center;
        _cancel.Sized(Button.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0));
        Grid.SetColumn(_cancel, 1);
        Grid.SetRow(_status, 1);
        Grid.SetColumnSpan(_status, 2);
        state.Children.Add(_progress);
        state.Children.Add(_cancel);
        state.Children.Add(_status);

        _view = new StackPanel { Children = { row, _details, state } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        _view.AttachedToVisualTree += (_, _) => context.Settings.Changed += EngineChanged;
        _view.DetachedFromVisualTree += (_, _) =>
        {
            context.Settings.Changed -= EngineChanged;
            _running?.Cancel();
        };
    }

    public override Control View => _view;

    public override bool IsWide => true;

    protected override void Show()
    {
        Settle();
        _ = LoadAsync();
    }

    private string Folder => Context.Settings.Get<string>(Definition.Key) ?? string.Empty;

    private async Task LoadAsync()
    {
        var turn = ++_loading;
        var folder = Folder;
        var (offered, current) = await Task.Run(() =>
        {
            var managed = _services.Environments.Managed();
            var chosen = folder.Length == 0 ? null
                : managed.FirstOrDefault(environment => environment.Folder == folder) ?? _services.Environments.Inspect(folder).Environment;
            IReadOnlyList<PythonEnvironment> all = chosen is null || managed.Contains(chosen) ? managed : [.. managed, chosen];
            return (all, chosen);
        }).ConfigureAwait(true);
        if (turn != _loading) return;

        _offered = offered;
        _current = current;
        Quietly(() =>
        {
            _choice.ItemsSource = new[] { Context.Text("settings.option.none") }.Concat(offered.Select(Label)).ToList();
            _choice.SelectedIndex = current is null ? 0 : offered.ToList().IndexOf(current) + 1;
        });
        if (folder.Length > 0 && current is null) Tell(Context.Text("python.environment.unusable"), Palette.Keys.Warning);
        Settle();
        await ListAsync().ConfigureAwait(true);
    }

    private string Label(PythonEnvironment environment) =>
        environment.IsManaged ? $"{environment.Name} (Python {environment.Runtime.Version})" : $"{environment.Folder} (Python {environment.Runtime.Version})";

    private void Choose()
    {
        if (_choice.SelectedIndex < 0) return;
        var chosen = _choice.SelectedIndex == 0 ? null : _offered[_choice.SelectedIndex - 1];
        if (chosen == _current) return;
        Tell(null);
        Commit(chosen?.Folder ?? string.Empty);
        _current = chosen;
        Settle();
        _ = ListAsync();
    }

    private async Task ListAsync()
    {
        var environment = _current;
        var packages = environment is null ? [] : await _services.Packages.ListAsync(environment).ConfigureAwait(true);
        if (environment != _current) return;
        _packages.Children.Clear();
        foreach (var package in packages) _packages.Children.Add(Row(package));
    }

    private Grid Row(PythonPackage package)
    {
        var text = new TextBlock { Text = $"{package.Name} {package.Version}", VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);
        var remove = Action("list.remove", () => RunAsync(ct => ChangeAsync(environment => _services.Packages.RemoveAsync(environment, package.Name, ct), package.Name)));
        AutomationProperties.SetName(remove, $"{Context.Text("list.remove")} {package.Name}");
        remove.IsVisible = package.Name != "pip";
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { text, remove } };
        Grid.SetColumn(remove, 1);
        return row;
    }

    private async Task CreateAsync()
    {
        var name = await _services.Dialogs.ShowAsync<string>(
            new TextPromptView(string.Empty, string.Empty, Context.Texts, label: Context.Text("properties.custom.name")),
            new DialogOptions { TitleKey = Definition.TitleKey, PreferredWidth = 420 }).ConfigureAwait(true);
        if (string.IsNullOrWhiteSpace(name)) return;
        await RunAsync(async ct =>
        {
            var made = await _services.Environments.CreateAsync(name, _services.Download, ct).ConfigureAwait(true);
            if (made.Environment is { } environment) Use(environment);
            else Tell(Explain(made, name.Trim()), Palette.Keys.Danger);
        }).ConfigureAwait(true);
    }

    private async Task BrowseAsync()
    {
        await using var file = await _services.Files.OpenFileAsync(Context.Text(Definition.TitleKey), [new FileFilter(EnvironmentFile, ["cfg"])]).ConfigureAwait(true);
        if (file is null) return;
        await RunAsync(async _ =>
        {
            var folder = Path.GetDirectoryName(file.Path) ?? string.Empty;
            var found = await Task.Run(() => _services.Environments.Inspect(folder)).ConfigureAwait(true);
            if (found.Environment is { } environment) Use(environment);
            else Tell(Explain(found, folder), Palette.Keys.Danger);
        }).ConfigureAwait(true);
    }

    private async Task DeleteAsync()
    {
        if (_current is not { } environment) return;
        if (!environment.IsManaged)
        {
            Use(null);
            return;
        }
        if (!await AskAsync($"{Context.Text("list.remove")}: {environment.Name}", environment.Folder, "list.remove").ConfigureAwait(true)) return;
        await RunAsync(async _ =>
        {
            if (await Task.Run(() => _services.Environments.Remove(environment)).ConfigureAwait(true)) Use(null);
            else Tell(Context.Texts.Format("data.connections.error", environment.Folder), Palette.Keys.Danger);
        }).ConfigureAwait(true);
    }

    private async Task InstallAsync()
    {
        if (_current is not { } environment || _running is not null) return;
        var requirement = (_name.Text ?? string.Empty).Trim();
        if (requirement.Length == 0) return;
        if (!_services.Requirements.IsValid(requirement))
        {
            Tell(Context.Texts.Format("names.invalid", requirement), Palette.Keys.Danger);
            return;
        }
        if (!await AskAsync(Context.Texts.Format("python.install.question", requirement, "pypi.org"), Context.Text("python.install.risk"), "dictionaries.install").ConfigureAwait(true)) return;
        await RunAsync(ct => ChangeAsync(target => _services.Packages.InstallAsync(target, requirement, line => Dispatcher.UIThread.Post(() => Follow(line)), ct), requirement)).ConfigureAwait(true);
    }

    private async Task ChangeAsync(Func<PythonEnvironment, Task<PythonPackageResult>> change, string package)
    {
        if (_current is not { } environment) return;
        var result = await change(environment).ConfigureAwait(true);
        if (result.Succeeded) _name.Text = string.Empty;
        await ListAsync().ConfigureAwait(true);
        if (result.Succeeded) Tell(null);
        else Tell(Explain(result, package), Palette.Keys.Danger);
    }

    private async Task<bool> AskAsync(string question, string explanation, string acceptKey) =>
        await _services.Dialogs.ShowAsync<object>(
            new ChoicePromptView(question, explanation,
                [
                    new PromptChoice(Context.Text(acceptKey), true),
                    new PromptChoice(Context.Text("prompt.cancel"), false, IsDefault: true, IsCancel: true),
                ], Context.Texts),
            new DialogOptions { TitleKey = Definition.TitleKey, PreferredWidth = 520 }).ConfigureAwait(true) is true;

    private void Use(PythonEnvironment? environment)
    {
        Context.Apply(environment?.Folder ?? string.Empty);
        _ = LoadAsync();
    }

    private async Task RunAsync(Func<CancellationToken, Task> operation)
    {
        if (_running is not null) return;
        using var running = new CancellationTokenSource();
        _running = running;
        Tell(null);
        Settle();
        try
        {
            await operation(running.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            Tell(null);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or System.Text.Json.JsonException)
        {
            Tell(Context.Texts.Format("data.connections.error", ex.Message), Palette.Keys.Danger);
        }
        finally
        {
            _running = null;
            Settle();
        }
    }

    private void Follow(string line)
    {
        if (_running is not null && line.Length > 0) Tell(line);
    }

    private string Explain(PythonEnvironmentResult result, string name) => result.Problem switch
    {
        PythonEnvironmentProblem.NoPython => Context.Text("macro.error.pythonUnavailable"),
        PythonEnvironmentProblem.InvalidName => Context.Texts.Format("names.invalid", name),
        PythonEnvironmentProblem.NameTaken => Context.Texts.Format("folio.autotext.taken", name),
        PythonEnvironmentProblem.NotAnEnvironment => Context.Text("python.environment.unusable"),
        _ => Context.Texts.Format("data.connections.error", result.Detail ?? name),
    };

    private string Explain(PythonPackageResult result, string package) => result.Problem switch
    {
        PythonPackageProblem.InvalidName => Context.Texts.Format("names.invalid", package),
        PythonPackageProblem.NotFound => Context.Texts.Format("python.package.missing", package),
        PythonPackageProblem.Offline => Context.Texts.Format("diagnostic.rem002", "pypi.org"),
        _ => Context.Texts.Format("data.connections.error", result.Detail ?? package),
    };

    private void EngineChanged(object? sender, SettingChangedEventArgs change) => Settle();

    private void Settle()
    {
        var busy = _running is not null;
        var usable = _services.IsEngineChosen() && !busy;
        _choice.IsEnabled = _create.IsEnabled = _browse.IsEnabled = usable;
        _delete.IsEnabled = usable && _current is not null;
        _details.IsVisible = _current is not null;
        _details.IsEnabled = usable;
        _progress.IsVisible = _cancel.IsVisible = busy;
    }

    private void Tell(string? text, string colour = Palette.Keys.TextSecondary)
    {
        _status.Text = text;
        _status.IsVisible = text is { Length: > 0 };
        _status.Themed(TextBlock.ForegroundProperty, colour);
    }

    private Button Action(string key, Func<Task> run) => Command(key, () => _ = run());

    private Button Command(string key, Action run)
    {
        var button = new Button { Content = Context.Text(key), VerticalAlignment = VerticalAlignment.Center };
        button.Click += (_, _) => run();
        return button;
    }
}
