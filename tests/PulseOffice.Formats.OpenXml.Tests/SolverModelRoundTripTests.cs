using System.IO.Compression;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class SolverModelRoundTripTests
{
    private static SolverArea Area(string a1, string? sheet = null) => new(CellRange.TryParseA1(a1, out var range) ? range : default, sheet);

    private static readonly SolverModel Model = new()
    {
        Objective = Area("B1"),
        Goal = SolverGoal.Value,
        TargetValue = 12.5,
        Variables = [Area("A1:A3"), Area("C1")],
        Constraints =
        [
            new(Area("D1:D2"), ConstraintOperator.LessOrEqual, SolverOperand.Of(Area("A1:A2", "Lim'its; b"))),
            new(Area("D1"), ConstraintOperator.GreaterOrEqual, SolverOperand.Of(-0.5)),
            new(Area("D2"), ConstraintOperator.Equal, new SolverOperand { Expression = "SUM($A$1;2)" }),
            new(Area("A1"), ConstraintOperator.Integer), new(Area("A2"), ConstraintOperator.Binary), new(Area("A1:A3"), ConstraintOperator.AllDifferent),
        ],
        Method = SolverMethod.Evolutionary,
        Options = new SolverOptions
        {
            MaximumSeconds = 7, MaximumIterations = 300, Precision = 1e-5, Convergence = 0.002, IntegerTolerance = 0.05, NonNegative = false,
            AutomaticScaling = false, CentralDerivatives = true, MultiStart = true, PopulationSize = 40, MutationRate = 0.2, RandomSeed = 9, StallSeconds = 12,
        },
        OtherSettings = new Dictionary<string, string> { ["nod"] = "500", ["lo_eng"] = "\"com.sun.star.comp.Calc.NLPSolver.SCOSolverImpl\"" },
    };

    private static Workbook Book()
    {
        var workbook = Workbook.CreateDefault();
        workbook.AddSheet("Lim'its; b");
        workbook.Sheets[0].SetValue(CellAddress.First, CellValue.Number(1));
        workbook.Sheets[0].Solver = Model;
        return workbook;
    }

    private static string Part(MemoryStream stream, string path)
    {
        stream.Position = 0;
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        using var reader = new StreamReader(archive.GetEntry(path)!.Open());
        return reader.ReadToEnd();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_model_crosses_the_format_through_its_native_names(bool ods)
    {
        using var stream = new MemoryStream();
        if (ods) new OdsWriter().Write(Book(), stream);
        else new XlsxWriter().Write(Book(), stream);

        var written = Part(stream, ods ? "content.xml" : "xl/workbook.xml");
        if (ods)
        {
            Assert.Contains("table:name=\"solver_adj\"", written, StringComparison.Ordinal);
            Assert.Contains("loext:hidden=\"true\"", written, StringComparison.Ordinal);
        }
        else
        {
            Assert.Matches("name=\"solver_adj\" localSheetId=\"0\" hidden=\"1\">[^<]*\\$A\\$1:\\$A\\$3,[^<]*!\\$C\\$1<", written);
            Assert.Matches("name=\"solver_eng\"[^>]*>3<", written);
        }

        stream.Position = 0;
        var read = (ods ? new OdsReader().Read(stream) : new XlsxReader().Read(stream)).Value!;

        Assert.True(read.Sheets[0].Solver?.SameAs(Model), written);
        Assert.Null(read.Sheets[1].Solver);
        Assert.DoesNotContain(read.DefinedNames, name => name.Name.StartsWith("solver_", StringComparison.Ordinal));
    }
}
