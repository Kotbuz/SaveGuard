using FluentAssertions;
using SaveGuard.Infrastructure.Steam;
using Xunit;

namespace SaveGuard.Tests.Steam;

public sealed class ValveKeyValuesParserTests
{
    [Fact]
    public void Parse_SimpleKeyValue_ParsesValue()
    {
        var text = """
        "SteamPath"    "C:\\Program Files (x86)\\Steam"
        """;

        var root = ValveKeyValuesParser.Parse(text);

        root.GetValue("SteamPath").Should().Be(@"C:\Program Files (x86)\Steam");
    }

    [Fact]
    public void Parse_NestedObjects_ParsesChildren()
    {
        var text = """
        "libraryfolders"
        {
            "0"
            {
                "path"      "C:\\Steam"
                "label"     ""
                "apps"
                {
                    "730"   "12345"
                }
            }
            "1"
            {
                "path"      "D:\\Games\\SteamLibrary"
            }
        }
        """;

        var root = ValveKeyValuesParser.Parse(text);
        var libraryFolders = root.GetChild("libraryfolders");

        libraryFolders.Should().NotBeNull();
        libraryFolders!.Children.Should().HaveCount(2);
        libraryFolders.GetChild("0")!.GetValue("path").Should().Be(@"C:\Steam");
        libraryFolders.GetChild("1")!.GetValue("path").Should().Be(@"D:\Games\SteamLibrary");
        libraryFolders.GetChild("0")!.GetChild("apps")!.GetValue("730").Should().Be("12345");
    }

    [Fact]
    public void Parse_SkipsComments()
    {
        var text = """
        // комментарий
        "AppState"
        {
            "appid"   "123"   // inline
        }
        """;

        var root = ValveKeyValuesParser.Parse(text);

        root.GetChild("AppState")!.GetValue("appid").Should().Be("123");
    }

    [Fact]
    public void Parse_UnterminatedBrace_Throws()
    {
        var text = """
        "AppState"
        {
            "appid" "123"
        """;

        var act = () => ValveKeyValuesParser.Parse(text);

        act.Should().Throw<FormatException>();
    }
}
