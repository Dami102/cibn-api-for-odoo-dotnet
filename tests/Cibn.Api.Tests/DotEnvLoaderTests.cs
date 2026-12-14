using Cibn.Api.Configuration;

namespace Cibn.Api.Tests;

public sealed class DotEnvLoaderTests
{
    // Expected values below are the output of Node's dotenv v16 `parse()` for this exact text.
    private const string Sample = """
        # a comment line
        PLAIN=value
        SPACED = spaced value
        QUOTED_DOUBLE="double \n quoted # not a comment"
        QUOTED_SINGLE='single \n kept'
        BACKTICK=`back tick`
        COMMENT=before # after
        export EXPORTED=yes
        EMPTY=
        JSON={"a":1}
        PASS=pa$$word$HOME#tail
        URL=postgres://u:p@h:5/d?x=1
        MULTI="line1
        line2"
        KEY.WITH-DOTS=ok
        COLON: colonvalue
        DUP=first
        DUP=second
        """;

    [Fact]
    public void Parses_exactly_like_node_dotenv()
    {
        var parsed = DotEnvLoader.Parse(Sample);

        var expected = new Dictionary<string, string>
        {
            ["PLAIN"] = "value",
            ["SPACED"] = "spaced value",
            ["QUOTED_DOUBLE"] = "double \n quoted # not a comment", // \n expanded only inside double quotes
            ["QUOTED_SINGLE"] = "single \\n kept",
            ["BACKTICK"] = "back tick",
            ["COMMENT"] = "before",
            ["EXPORTED"] = "yes",
            ["EMPTY"] = "",
            ["JSON"] = "{\"a\":1}",
            ["PASS"] = "pa$$word$HOME", // no $VAR interpolation, and '#' starts a comment even without a space
            ["URL"] = "postgres://u:p@h:5/d?x=1",
            ["MULTI"] = "line1\nline2",
            ["KEY.WITH-DOTS"] = "ok",
            ["COLON"] = "colonvalue",
            ["DUP"] = "second", // last one wins
        };

        Assert.Equal(expected.OrderBy(p => p.Key), parsed.OrderBy(p => p.Key));
    }

    [Fact]
    public void Handles_windows_line_endings()
    {
        var parsed = DotEnvLoader.Parse("CRLF=windows\r\nNEXT=line\r\n");

        Assert.Equal("windows", parsed["CRLF"]);
        Assert.Equal("line", parsed["NEXT"]);
    }

    [Fact]
    public void Load_sets_missing_variables_but_never_overrides_existing_ones()
    {
        var file = Path.Combine(Path.GetTempPath(), $"cibn-{Guid.NewGuid():N}.env");
        var existing = $"CIBN_TEST_EXISTING_{Guid.NewGuid():N}";
        var added = $"CIBN_TEST_ADDED_{Guid.NewGuid():N}";
        File.WriteAllText(file, $"{existing}=from-file\n{added}=from-file\n");
        Environment.SetEnvironmentVariable(existing, "from-environment");

        try
        {
            DotEnvLoader.Load(file);

            Assert.Equal("from-environment", Environment.GetEnvironmentVariable(existing));
            Assert.Equal("from-file", Environment.GetEnvironmentVariable(added));
        }
        finally
        {
            File.Delete(file);
            Environment.SetEnvironmentVariable(existing, null);
            Environment.SetEnvironmentVariable(added, null);
        }
    }
}
