using PulseOffice.Platform;
using Xunit;

namespace PulseOffice.Data.Tests;

public sealed class OdbcIniReaderTests
{
    [Fact]
    public void Data_sources_come_from_the_listing_and_from_their_own_sections()
    {
        const string text = "[ODBC Data Sources]\nSales = PostgreSQL Unicode\n\n# comment\n[Sales]\nDriver = /usr/lib/psqlodbcw.so\n[Stock]\nDriver=SQLite3\n[ODBC]\nTrace=No\n";

        var read = new OdbcIniReader().Read(text);

        Assert.Equal([("Sales", "PostgreSQL Unicode"), ("Stock", "SQLite3")], read);
    }
}
