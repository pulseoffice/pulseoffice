using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Data.UI;
using PulseOffice.Documents.Fields;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Documents.UI.Shell;

public sealed record FolioMailMergeFlowRequest(TextDocument Document, MergeData? Data, int StartRecord, int StartStep)
{
    public required Func<DataImportChoice?, CancellationToken, Task<MergeData?>> Load { get; init; }

    public required Action<string> Insert { get; init; }

    public Func<CancellationToken, Task<MergeData?>>? LoadFile { get; init; }
}

public sealed record FolioMailMergeOutcome(MergeData Data, FolioMergePlan Plan);

public sealed class FolioMailMergeFlow(
    IFlowModals modals, IDataImportFlow sources, IFolioMergeLetters letters, IMergeRecipients recipients, ITextCatalog texts, IIconCatalog icons)
{
    public const string TitleKey = "panel.mailMerge.title";
    public const int SourceStep = 0;
    public const int FieldsStep = 1;
    public const int PreviewStep = 2;

    public async Task<FolioMailMergeOutcome?> RunAsync(FolioMailMergeFlowRequest request, CancellationToken ct)
    {
        var view = Build(request, ct, out var state);
        if (await modals.ShowAsync<FolioMergePlan>(view, TitleKey, ct).ConfigureAwait(true) is not { } plan || state.Data is not { } data) return null;
        return new FolioMailMergeOutcome(data, plan);
    }

    public StepFlowView Build(FolioMailMergeFlowRequest request, CancellationToken ct, out FolioMailMergeFlowState state)
    {
        ArgumentNullException.ThrowIfNull(request);
        var current = request.Data is not null || request.Document.MergeSource is not null ? request.Document.MergeSource?.Database ?? string.Empty : null;
        var source = new DataSourceStep(sources, texts, current is { Length: > 0 } ? current : null);
        var flowState = new FolioMailMergeFlowState(request.Data);
        state = flowState;
        var fields = new ContentControl();
        var previews = new[] { new ContentControl(), new ContentControl(), new ContentControl() };
        StepFlowView? flow = null;

        void Use(MergeData data)
        {
            flowState.Data = data;
            fields.Content = Fields(data, request.Insert);
            var wizard = new FolioMergeSteps(request.Document, data, letters, recipients, texts, icons) { StartRecord = request.StartRecord };
            flowState.Wizard = wizard;
            var steps = wizard.FlowSteps();
            for (var index = 0; index < previews.Length; index++) previews[index].Content = steps[index].Body;
            wizard.Recipients.Changed += (_, _) => flow?.Refresh();
        }

        if (request.Data is { } known) Use(known);
        else fields.Content = Fields(null, request.Insert);

        var start = request.Data is null && request.StartStep >= PreviewStep ? SourceStep : request.StartStep;
        var fromFile = false;
        Control sourceBody = source;
        if (request.LoadFile is { } loadFile)
        {
            var file = new Button { Content = texts["folio.mailMerge.fromFile"], HorizontalAlignment = HorizontalAlignment.Left };
            file.Classes.Add("dialogQuiet");
            AutomationProperties.SetName(file, texts["folio.mailMerge.fromFile"]);
            file.Click += async (_, _) =>
            {
                if (await loadFile(ct).ConfigureAwait(true) is not { } data) return;
                fromFile = true;
                Use(data);
                flow?.Go(FieldsStep);
            };
            sourceBody = new StackPanel { Spacing = 8, Children = { file, source } };
        }
        flow = new StepFlowView(
        [
            new FlowStep(texts["flow.step.source"], sourceBody)
            {
                LeaveAsync = async () =>
                {
                    if (fromFile && flowState.Data is not null) return true;
                    if (!await source.LeaveAsync().ConfigureAwait(true)) return false;
                    if (await request.Load(source.KeepsCurrent ? null : source.Choice, ct).ConfigureAwait(true) is not { } data) return false;
                    Use(data);
                    return true;
                },
            },
            new FlowStep(texts["flow.step.fields"], fields) { Ready = () => flowState.Data is { Rows.Count: > 0 } },
            new FlowStep(texts["flow.step.preview"], previews[0]) { Ready = () => flowState.Wizard is not null },
            new FlowStep(texts["folio.mailMerge.step.records"], previews[1]) { Ready = () => flowState.Wizard is { Chosen.Count: > 0 } },
            new FlowStep(texts["flow.step.result"], previews[2]) { Ready = () => flowState.Wizard is { Chosen.Count: > 0 } },
        ], texts["folio.mailMerge.merge"], () => Task.FromResult<object?>(flowState.Wizard?.Plan()), texts, start: start);
        AutomationProperties.SetName(flow, texts[TitleKey]);
        return flow;
    }

    private Control Fields(MergeData? data, Action<string> insert)
    {
        var stack = new StackPanel { Spacing = 8 };
        stack.Children.Add(new TextBlock { Text = texts[data is { Columns.Count: > 0 } ? "folio.mailMerge.field.explanation" : "folio.mailMerge.field.noSource"], TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        var add = new Button { Content = texts["flow.fields.insert"], HorizontalAlignment = HorizontalAlignment.Left };
        add.Classes.Add("dialogQuiet");
        AutomationProperties.SetName(add, texts["flow.fields.insert"]);
        if (data is { Columns.Count: > 0 })
        {
            var list = new ListBox { ItemsSource = data.Columns.ToList(), SelectedIndex = 0 }.Sized(ListBox.HeightProperty, m => m.Scaled(220));
            list.Classes.Add("compact");
            AutomationProperties.SetName(list, texts["folio.mailMerge.column"]);
            void Insert()
            {
                if (list.SelectedItem is string column) insert(column);
            }
            list.DoubleTapped += (_, _) => Insert();
            list.KeyDown += (_, args) =>
            {
                if (args.Key != Avalonia.Input.Key.Enter) return;
                args.Handled = true;
                Insert();
            };
            add.Click += (_, _) => Insert();
            stack.Children.Add(list);
        }
        else
        {
            var typed = new TextBox();
            AutomationProperties.SetName(typed, texts["folio.mailMerge.column"]);
            add.Click += (_, _) =>
            {
                if (typed.Text?.Trim() is { Length: > 0 } column) insert(column);
            };
            stack.Children.Add(typed);
        }
        stack.Children.Add(add);
        return stack;
    }
}

public sealed class FolioMailMergeFlowState(MergeData? data)
{
    public MergeData? Data { get; set; } = data;

    public FolioMergeSteps? Wizard { get; set; }
}
