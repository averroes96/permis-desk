using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace AutoEcole.Application.Tests;

public class ProgramConfigurationTests
{
    [Fact]
    public void The_program_keeps_the_behaviour_of_NET_4_8_where_it_is_installed()
    {
        // A line break or a space inside the list, or a name with a typo, would switch the older behaviour back on in silence.
        var file = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "AutoEcole.Desktop", "App.config");
        var value = XDocument.Load(file).Root!.Element("runtime")!.Element("AppContextSwitchOverrides")!.Attribute("value")!.Value;
        var switches = value.Split(';');

        Assert.DoesNotContain(value, char.IsWhiteSpace);
        Assert.All(switches, one => Assert.Matches(@"^Switch\.[A-Za-z0-9.]+=false$", one));
        Assert.Equal(switches.Length, switches.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains("Switch.System.Windows.Controls.Grid.StarDefinitionsCanExceedAvailableSpace=false", switches);
        // WPF stops the program when one of these is off and an earlier one is not.
        Assert.Contains("Switch.UseLegacyAccessibilityFeatures=false", switches);
        Assert.Contains("Switch.UseLegacyAccessibilityFeatures.2=false", switches);
        Assert.Contains("Switch.UseLegacyAccessibilityFeatures.3=false", switches);
    }
}
