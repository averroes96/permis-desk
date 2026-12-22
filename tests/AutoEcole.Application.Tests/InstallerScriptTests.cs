using System.IO;
using Xunit;

namespace AutoEcole.Application.Tests;

public class InstallerScriptTests
{
    [Fact]
    public void Installer_keeps_program_data_skips_an_installed_runtime_and_backs_up_before_upgrade()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var script = File.ReadAllText(Path.Combine(root, "installer", "AutoEcoleManager.iss"));

        Assert.Contains("MinVersion=6.1sp1", script);
        Assert.Contains("AutoEcoleManager-Setup-x86", script);
        Assert.Contains("AutoEcoleManager-Setup-x64", script);
        Assert.Contains("ArchitecturesAllowed=x86 x64compatible", script);
        Assert.Contains("ArchitecturesAllowed=x64compatible", script);
        Assert.Contains("SetupLogging=yes", script);
        Assert.Contains("ExtraDiskSpaceRequired=314572800", script);
        Assert.Contains("Release >= 528040", script);
        // Windows 8 and Windows 10 before 1607 cannot install .NET 4.8: said plainly before trying, and code 5100 explained.
        Assert.Contains("WindowsTooOldForNet48", script);
        Assert.Contains("Version.Build < 14393", script);
        Assert.Contains("ResultCode = 5100", script);
        Assert.Contains("skipifsilent", script);
        Assert.Contains("uninsneveruninstall", script);
        Assert.DoesNotContain("[UninstallDelete]", script);
        Assert.Contains("{commonappdata}\\AutoEcoleManager", script);
        Assert.Contains("AppMutex=AutoEcoleManager", script);
        Assert.Contains("pre-upgrade-", script);
        Assert.Contains("PrepareToInstall", script);
        Assert.Contains("العربية", script);
        Assert.Contains("Français", script);

        var runtimeCheck = script.IndexOf("if Net48Installed then", System.StringComparison.Ordinal);
        var runtimeExec = script.IndexOf("'/q /norestart'", System.StringComparison.Ordinal);
        Assert.True(runtimeCheck >= 0 && runtimeCheck < runtimeExec);

        var silentKeep = script.IndexOf("if UninstallSilent then", System.StringComparison.Ordinal);
        var secondConfirm = script.IndexOf("confirmation définitive", System.StringComparison.Ordinal);
        var deleteData = script.IndexOf("DelTree(Dir, True, True, True);", System.StringComparison.Ordinal);
        Assert.True(silentKeep >= 0 && silentKeep < secondConfirm && secondConfirm < deleteData);
    }
}
