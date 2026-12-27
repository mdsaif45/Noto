using System.Reflection;
using System.Reflection.Emit;
using Noto.Core.Diagnostics;
using Xunit;

namespace Noto.Core.Tests.Diagnostics;

/// <summary>The About row's version (#315): one non-empty string, never a path, and one line for the clipboard.</summary>
public sealed class AppVersionTests
{
    [Fact]
    public void An_assemblys_version_is_a_non_empty_string_with_no_directory_separator()
    {
        string version = AppVersion.Of(typeof(AppVersion).Assembly);

        Assert.False(string.IsNullOrWhiteSpace(version));
        Assert.DoesNotContain('/', version);
        Assert.DoesNotContain('\\', version);
    }

    [Fact]
    public void An_assembly_with_no_version_is_unknown()
    {
        var bare = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("NoVersion"), AssemblyBuilderAccess.Run);

        Assert.Equal("unknown", AppVersion.Of(bare));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(@"C:\Users\someone\Noto")]
    [InlineData("1.2.3+/home/someone/Noto")]
    public void An_empty_value_or_one_holding_a_path_is_unknown(string? raw) => Assert.Equal("unknown", AppVersion.Clean(raw));

    [Fact]
    public void A_version_is_trimmed_and_kept_with_its_build_metadata()
    {
        Assert.Equal("0.3.0+abc1234", AppVersion.Clean(" 0.3.0+abc1234 "));
    }

    [Theory]
    [InlineData("0.4.0+7241824c0ffee7241824c0ffee7241824c0ffee0", false, "0.4.0")]
    [InlineData("0.4.0", false, "0.4.0")]
    [InlineData("1.0.0+b641e7bc0ffee7241824c0ffee7241824c0ffee0", true, "1.0.0 (b641e7b)")]
    [InlineData("1.0.0+abc", true, "1.0.0 (abc)")]
    [InlineData("1.0.0", true, "1.0.0")]
    [InlineData("1.0.0+", true, "1.0.0")]
    [InlineData(@"C:\x", true, "unknown")]
    public void A_person_reads_the_version_alone_and_a_test_builds_commit_after_it(string version, bool testBuild, string shown) =>
        Assert.Equal(shown, AppVersion.Brief(version, testBuild));

    [Fact]
    public void The_clipboard_line_is_the_version_then_windows_and_nothing_else()
    {
        Assert.Equal("Noto 0.3.0, Windows 10.0.26300", AppVersion.Line("0.3.0", "10.0.26300"));
        Assert.Equal("Noto unknown, Windows 10.0.26300", AppVersion.Line(@"C:\x", "10.0.26300"));
    }
}
