using Avalonia;
using Avalonia.Input;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI.GridParts;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class ObjectActivationPointTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    [Fact]
    public Task A_double_click_on_an_object_reports_where_it_landed() => Session.Dispatch(() =>
    {
        var workbook = Workbook.CreateDefault();
        var provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
        var engine = provider.GetRequiredService<ICalculationEngineFactory>().Create(workbook);
        var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(
            System.Globalization.CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial)));
        var grid = new SheetGridView(engine, presenter, new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>()), new SheetSelection());
        var placed = new PlacedObject
        {
            Id = "First",
            Anchor = new CellAddress(1, 1),
            Size = new DocumentSize(Twip.FromCentimeters(5), Twip.FromCentimeters(3)),
            Content = new ShapeObject { Id = "First", Shape = ShapeKind.Rectangle },
        };
        var other = new PlacedObject { Id = "Other", Anchor = new CellAddress(5, 5), Size = placed.Size, Content = new ShapeObject { Id = "Other", Shape = ShapeKind.Ellipse } };
        workbook.Sheets[0].Objects.Add(placed);
        workbook.Sheets[0].Objects.Add(other);
        var window = new Avalonia.Controls.Window { Width = 800, Height = 600, Content = grid };
        window.Show();
        grid.SelectObjects([other, placed]);
        ObjectActivation? activation = null;
        grid.ObjectActivated += (_, activated) => activation = activated;

        var args = new TappedEventArgs(InputElement.DoubleTappedEvent, new PointerEventArgs(InputElement.PointerMovedEvent, grid, null!, window, grid.TranslatePoint(new Point(120, 60), window)!.Value, 0, PointerPointProperties.None, KeyModifiers.None));
        grid.RaiseEvent(args);

        Assert.NotNull(activation);
        Assert.Equal(new Point(120, 60), activation.At);
        window.Close();
    }, CancellationToken.None);
}
