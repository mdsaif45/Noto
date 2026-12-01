using System.Text.RegularExpressions;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// S2-1 (#313) in the source: a storage failure says what could not be done once, in the product's words, and keeps
/// the cause in the trace. A <c>StorageException</c>'s message is log text ("Could not move note '0198f2c4-...'."), so
/// it is never shown; and the product term "Recycle Bin" is never spelled in lower case in a string. A notice is only
/// ever shown by a storage fault, so no harness script reaches one: the wording is checked here, not at runtime.
/// </summary>
public sealed class NoticeWordingGuardTests
{
    private static readonly string[] NoticeCalls = ["ShowNotice", "ShowNoteNotice", "ShowNoteStatus", "Refuse", "ShowRecorderStatus"];
    private static readonly string Pattern = @"(?<!void )\b(?:" + string.Join("|", NoticeCalls) + @")\(";

    [Fact]
    public void No_notice_interpolates_an_exception_its_message_or_an_id()
    {
        var offenders = new List<string>();

        foreach (string file in NoticeFiles())
        {
            string text = Code(file);

            foreach (Match call in Regex.Matches(text, Pattern))
            {
                string argument = Enclosed(text, call.Index + call.Length - 1, '(', ')');

                foreach (Match hole in Regex.Matches(argument, @"\{([^{}]*)\}"))
                {
                    if (Regex.IsMatch(hole.Groups[1].Value, @"(?i)\b(?:ex|exception|failure|message|id)\b"))
                    {
                        offenders.Add($"{Path.GetFileName(file)}: {call.Value}{argument}) holds {hole.Value}");
                    }
                }
            }
        }

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public void Every_storage_catch_that_shows_a_notice_takes_its_sentence_from_FailureNotice_which_traces_the_cause()
    {
        int shown = 0;

        foreach (string file in NoticeFiles())
        {
            string text = Code(file);

            foreach (Match catchClause in Regex.Matches(text, @"catch \(StorageException ex\)"))
            {
                int open = text.IndexOf('{', catchClause.Index);
                string block = Enclosed(text, open, '{', '}');

                if (!Regex.IsMatch(block, Pattern) && !block.Contains("FailureNotice.Could(", StringComparison.Ordinal))
                {
                    continue;
                }

                shown++;
                Assert.True(
                    Regex.IsMatch(block, @"FailureNotice\.Could\(""[^""]+"", ex\)"),
                    $"{Path.GetFileName(file)}: a catch (StorageException ex) shows a notice without FailureNotice.Could(what, ex): {block.Trim()}");
                Assert.DoesNotContain("ex.Message", block, StringComparison.Ordinal);
            }
        }

        // The 31 sites of the issue: a site dropped or added is a decision, not an accident.
        Assert.Equal(31, shown);
    }

    [Fact]
    public void FailureNotice_returns_one_sentence_and_traces_the_reason_and_message()
    {
        string notice = Code(SourcePath("src", "Noto.Windows", "FailureNotice.cs"));
        string method = notice[notice.IndexOf("internal static string Could(", StringComparison.Ordinal)..];

        Assert.StartsWith("internal static string Could(string what, StorageException failure)", method, StringComparison.Ordinal);
        Assert.Matches(@"Trace\.WriteLine\(.*Noto\.Storage failed .*\{failure\.Reason\}.*\{failure\.Message\}", method);
        Assert.Contains("return $\"Could not {what}.\";", method, StringComparison.Ordinal);
    }

    [Fact]
    public void Each_failure_names_a_verb_and_a_thing()
    {
        var sentences = new List<string>();

        foreach (string file in NoticeFiles())
        {
            foreach (Match match in Regex.Matches(Code(file), @"FailureNotice\.Could\(""([^""]+)"", ex\)"))
            {
                sentences.Add(match.Groups[1].Value);
            }
        }

        Assert.Equal(31, sentences.Count);
        Assert.All(sentences, what => Assert.Matches(@"^[a-z]+ the [A-Za-z' ]+$", what));
    }

    [Fact]
    public void The_Recycle_Bin_is_never_spelled_in_lower_case_in_a_string()
    {
        string directory = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "FailureNotice.cs"))!;
        var offenders = new List<string>();

        foreach (string file in Directory.EnumerateFiles(directory, "*.cs"))
        {
            foreach (Match literal in Regex.Matches(Code(file), @"""[^""\r\n]*recycle bin[^""\r\n]*"""))
            {
                offenders.Add($"{Path.GetFileName(file)}: {literal.Value}");
            }
        }

        foreach (string file in Directory.EnumerateFiles(directory, "*.xaml"))
        {
            if (File.ReadAllText(file).Contains("recycle bin", StringComparison.Ordinal))
            {
                offenders.Add(Path.GetFileName(file));
            }
        }

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    private static IEnumerable<string> NoticeFiles()
    {
        string directory = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "FailureNotice.cs"))!;

        return Directory.EnumerateFiles(directory, "MainWindow*.cs")
            .Append(Path.Join(directory, "RecycleBinPage.xaml.cs"))
            .Append(Path.Join(directory, "SearchPage.xaml.cs"));
    }

    /// <summary>The source without its line comments, which may say anything.</summary>
    private static string Code(string file) =>
        Regex.Replace(File.ReadAllText(file), @"(?m)^\s*//.*$|(?<=[;{}])\s*//[^""\r\n]*$", string.Empty);

    /// <summary>The text between the bracket at <paramref name="open"/> and its partner, strings skipped.</summary>
    private static string Enclosed(string text, int open, char opener, char closer)
    {
        int depth = 0;
        bool inString = false;

        for (int i = open; i < text.Length; i++)
        {
            char c = text[i];

            if (inString)
            {
                if (c == '\\')
                {
                    i++;
                }
                else if (c == '"')
                {
                    inString = false;
                }

                continue;
            }

            if (c == '"')
            {
                inString = true;
            }
            else if (c == opener)
            {
                depth++;
            }
            else if (c == closer && --depth == 0)
            {
                return text[(open + 1)..i];
            }
        }

        throw new InvalidOperationException($"No closing {closer} for the {opener} at {open}.");
    }

    /// <summary>Walks up to the repository root; a guard that silently skips is worse than none.</summary>
    private static string SourcePath(params string[] parts)
    {
        string relative = Path.Join(parts);

        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            string candidate = Path.Join(directory.FullName, relative);

            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"Could not locate {relative} by walking up from {AppContext.BaseDirectory}");
    }
}
