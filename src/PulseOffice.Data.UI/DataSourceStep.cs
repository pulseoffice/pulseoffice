using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Panels;

namespace PulseOffice.Data.UI;

public sealed class DataSourceStep : UserControl
{
    private readonly IDataImportFlow _flow;

    public DataSourceStep(IDataImportFlow flow, ITextCatalog texts, string? current = null)
    {
        _flow = flow ?? throw new ArgumentNullException(nameof(flow));
        ArgumentNullException.ThrowIfNull(texts);
        View = flow.SourceStep();
        Manage = new Button { Content = texts["data.connections.title"], HorizontalAlignment = HorizontalAlignment.Left };
        Manage.Classes.Add("dialogQuiet");
        AutomationProperties.SetName(Manage, texts["data.connections.title"]);
        Manage.Click += async (_, _) =>
        {
            await _flow.ManageConnectionsAsync().ConfigureAwait(true);
            View.Reload();
        };
        var stack = new StackPanel { Spacing = 8 };
        if (current is { Length: > 0 })
        {
            Keep = new CheckBox { Content = texts.Format("flow.source.keep", current), IsChecked = true };
            Keep.IsCheckedChanged += (_, _) => View.IsEnabled = Keep.IsChecked != true;
            View.IsEnabled = false;
            stack.Children.Add(Keep);
        }
        stack.Children.Add(Manage);
        stack.Children.Add(View);
        Content = stack;
        AutomationProperties.SetName(this, texts["flow.step.source"]);
    }

    public DataImportView View { get; }

    public Button Manage { get; }

    public CheckBox? Keep { get; }

    public bool KeepsCurrent => Keep?.IsChecked == true;

    public DataImportChoice? Choice { get; private set; }

    public async Task<bool> LeaveAsync()
    {
        if (KeepsCurrent) return true;
        Choice = await View.ChoiceAsync().ConfigureAwait(true);
        return Choice is not null;
    }

    public FlowStep Step(string title) => new(title, this) { LeaveAsync = LeaveAsync };
}
