using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.UI.LedgerViewParts;
using PulseOffice.Sheets.Values;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class RightToLeftSheetTests
{
    private const int Width = 600;
    private const int Height = 160;
    private const string Hebrew = "שלום";

    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private sealed class Scene
    {
        public Scene(bool rightToLeft = true)
        {
            Sheet.RightToLeft = rightToLeft;
            var provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
            var engine = provider.GetRequiredService<ICalculationEngineFactory>().Create(Workbook);
            var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(
                System.Globalization.CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial)));
            Grid = new SheetGridView(engine, presenter, new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>()), Selection);
            Window = new Window { Width = Width, Height = Height, Content = Grid };
            Window.Show();
        }

        public Workbook Workbook { get; } = Workbook.CreateDefault();

        public Worksheet Sheet => Workbook.Sheets[0];

        public SheetSelection Selection { get; } = new();

        public SheetGridView Grid { get; }

        public Window Window { get; }

        public void Put(int column, CellValue value, Func<CellStyle, CellStyle>? change = null, string? link = null)
        {
            var style = CellStyle.Default with { Font = CellFont.Default with { ColorHex = "#FF0000" } };
            Sheet[new CellAddress(1, column)] = new Cell { Value = value, StyleId = Workbook.Styles.Intern(change?.Invoke(style) ?? style), Hyperlink = link };
        }

        public Rect Cell(int column) => Grid.CellBounds(new CellAddress(1, column));

        public (double Left, double Right) Ink()
        {
            using var bitmap = new RenderTargetBitmap(new PixelSize(Width, Height), new Vector(96, 96));
            bitmap.Render(Grid);
            var pixels = new byte[Width * Height * 4];
            var pinned = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
            try
            {
                bitmap.CopyPixels(new PixelRect(0, 0, Width, Height), pinned.AddrOfPinnedObject(), pixels.Length, Width * 4);
            }
            finally
            {
                pinned.Free();
            }

            var row = Cell(0);
            var columns = Enumerable.Range((int)row.Y * Width, (int)row.Height * Width)
                .Where(index => pixels[index * 4 + 2] - pixels[index * 4] > 90)
                .Select(index => index % Width).Where(x => Sheet.RightToLeft ? x < row.Right : x >= row.X).ToList();
            return (columns.Min(), columns.Max());
        }
    }

    private static Task On(Action<Scene> check, bool rightToLeft = true) => Session.Dispatch(() =>
    {
        var scene = new Scene(rightToLeft);
        scene.Selection.MoveTo(new CellAddress(4, 4));
        check(scene);
        scene.Window.Close();
    }, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData("12", CellHorizontalAlignment.General, true)]
    [InlineData(Hebrew, CellHorizontalAlignment.General, true)]
    [InlineData("abc", CellHorizontalAlignment.General, false)]
    [InlineData("abc", CellHorizontalAlignment.Right, true)]
    [InlineData("12", CellHorizontalAlignment.Left, false)]
    public Task Alignment_means_the_side_that_is_seen(string text, CellHorizontalAlignment horizontal, bool atRight) => On(scene =>
    {
        scene.Put(1, double.TryParse(text, out var number) ? CellValue.Number(number) : CellValue.Text(text), style => style with { Horizontal = horizontal });

        var (ink, cell) = (scene.Ink(), scene.Cell(1));

        Assert.Equal(atRight, cell.Right - ink.Right < ink.Left - cell.X);
        Assert.InRange(atRight ? cell.Right - ink.Right : ink.Left - cell.X, 0, 6);
    });

    [Theory]
    [InlineData("Latin text wider than its cell", true)]
    [InlineData("שלום עולם שלום עולם שלום", false)]
    public Task Overflow_goes_where_the_text_runs(string text, bool towardsRight) => On(scene =>
    {
        scene.Put(3, CellValue.Text(text));

        var (ink, cell) = (scene.Ink(), scene.Cell(3));

        Assert.Equal(towardsRight, ink.Right > cell.Right + 10);
        Assert.Equal(!towardsRight, ink.Left < cell.X - 10);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Wrapped_text_and_hashes_keep_to_the_side_of_their_alignment(bool rightToLeft) => On(scene =>
    {
        scene.Put(1, CellValue.Text("שלום עולם שלום עולם אב"), style => style with { WrapText = true });
        var wrapped = scene.Ink();
        Assert.InRange(scene.Cell(1).Right - wrapped.Right, 0, 8);

        scene.Put(1, CellValue.Number(1e15), style => style with { NumberFormatId = 4 });
        var hashes = scene.Ink();
        Assert.InRange(scene.Cell(1).Right - hashes.Right, 0, 8);
    }, rightToLeft);

    [Fact]
    public Task A_link_answers_where_its_text_is_seen() => On(scene =>
    {
        scene.Put(3, CellValue.Text("Latin text wider than its cell"), link: "https://example.org");
        var cell = scene.Cell(3);

        Assert.Equal("https://example.org", LinkAt(scene, new Point(cell.Right + 15, cell.Center.Y)));
        Assert.Null(LinkAt(scene, new Point(cell.X - 15, cell.Center.Y)));

        scene.Put(3, CellValue.Text("ab"), link: "https://example.org");
        Assert.NotNull(LinkAt(scene, new Point(cell.X + 6, cell.Center.Y)));
        Assert.Null(LinkAt(scene, new Point(cell.Right - 6, cell.Center.Y)));
    });

    private static string? LinkAt(Scene scene, Point point)
    {
        string? followed = null;
        void Follow(object? sender, string link) => followed = link;
        scene.Grid.ObjectLinkFollowed += Follow;
        scene.Window.MouseDown(point, MouseButton.Left, RawInputModifiers.Control);
        scene.Window.MouseUp(point, MouseButton.Left, RawInputModifiers.Control);
        scene.Grid.ObjectLinkFollowed -= Follow;
        return followed;
    }

    [Fact]
    public Task Arrow_keys_follow_what_is_seen() => On(scene =>
    {
        scene.Selection.MoveTo(new CellAddress(1, 2));
        scene.Grid.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Left });
        Assert.Equal(new CellAddress(1, 3), scene.Selection.Active);
        scene.Grid.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Right });
        Assert.Equal(new CellAddress(1, 2), scene.Selection.Active);
    });

    [Theory]
    [InlineData("12", FlowDirection.LeftToRight, TextAlignment.End)]
    [InlineData(Hebrew, FlowDirection.RightToLeft, TextAlignment.Start)]
    [InlineData("abc", FlowDirection.LeftToRight, TextAlignment.Start)]
    [InlineData("=SUM(A1)", FlowDirection.LeftToRight, TextAlignment.Start)]
    public void The_cell_editor_faces_as_its_text(string text, FlowDirection direction, TextAlignment alignment) =>
        Assert.Equal(new CellEditorDirection(direction, alignment), new CellEditorFacing().Of(text, CellStyle.Default));

    [Fact]
    public void Explicit_sides_of_the_editor_hold_for_every_text()
    {
        var facing = new CellEditorFacing();
        var left = CellStyle.Default with { Horizontal = CellHorizontalAlignment.Left };
        var right = CellStyle.Default with { Horizontal = CellHorizontalAlignment.Right };

        Assert.Equal(TextAlignment.End, facing.Of(Hebrew, left).Alignment);
        Assert.Equal(TextAlignment.Start, facing.Of("12", left).Alignment);
        Assert.Equal(TextAlignment.End, facing.Of("abc", right).Alignment);
    }

    [Theory]
    [InlineData("he", true)]
    [InlineData("ar", true)]
    [InlineData("en", false)]
    public void New_sheets_follow_the_direction_of_the_interface(string language, bool rightToLeft)
    {
        var texts = new TextCatalog(UiLanguage.Of(language));

        Assert.Equal(rightToLeft, Assert.Single(new LedgerBlankWorkbook(texts).Create().Sheets).RightToLeft);
        Assert.Equal(rightToLeft, new LedgerPivotLabels(texts).Create().NewSheetsRightToLeft);
    }
}
