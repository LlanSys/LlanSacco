namespace LS.Tests.Architecture;

/// <summary>Other products reuse Accounting, so features depend on it and never the other way round.</summary>
public sealed class AccountingIndependenceTests
{
    private static readonly string[] FeaturesAccountingUses = ["Accounting", "Shared"];

    [Fact]
    public void Accounting_does_not_depend_on_the_features_that_use_it()
    {
        var separator = Path.DirectorySeparatorChar;
        var references = Directory
            .EnumerateFiles(Path.Combine(AssemblyReferences.RepoRoot, "src"), "*.*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".razor", StringComparison.Ordinal))
            .Where(path => path.Contains($"{separator}Features{separator}Accounting{separator}", StringComparison.Ordinal)
                || path.Contains($"{separator}Consumers{separator}Accounting{separator}", StringComparison.Ordinal))
            .SelectMany(path => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(path), @"LS\.[\w.]+?\.Features\.(\w+)")
                .Select(match => (Feature: match.Groups[1].Value, File: Path.GetFileName(path))))
            .ToList();

        Assert.NotEmpty(references);
        Assert.Empty(references.Where(reference => !FeaturesAccountingUses.Contains(reference.Feature, StringComparer.Ordinal)));
    }
}
