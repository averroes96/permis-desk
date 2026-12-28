using System.Text;
using Xunit;

namespace AutoEcole.Data.Sqlite.Tests;

public class NativeLibraryTests
{
    [Theory]
    [InlineData("win-x86")]
    [InlineData("win-x64")]
    public void SQLite_needs_no_Visual_C_package_since_the_setups_carry_none(string platform)
    {
        // Without it, the program could not open its database. GitHub's machine has that package, so only a school would see
        // the difference (docs/adr/007). A library holds the names of the ones it needs in plain text.
        var library = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "runtimes", platform, "native", "e_sqlite3.dll"));

        Assert.DoesNotMatch("(?i)vcruntime|msvc[pr][0-9]|api-ms-win-crt", Encoding.Latin1.GetString(library));
    }
}
