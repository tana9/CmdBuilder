using CmdBuilder.Domain;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>入力欄の下に出す問題。</summary>
public sealed record FieldIssue(string Text, bool IsError);

/// <summary>1つのステップの問題を、行と入力欄に出す形に分けたもの。</summary>
public sealed class StepIssues(IEnumerable<Issue> issues)
{
    public static readonly StepIssues None = new([]);

    private readonly List<Issue> _issues = [.. issues.OrderBy(i => i.Severity)];

    public bool HasError => _issues.Any(i => i.Severity == Severity.Error);
    public bool HasWarning => !HasError && _issues.Count > 0;
    public string Summary => string.Join("\n", _issues.Select(i => i.Message));

    public FieldIssue? Other => At(StepField.Other);
    public FieldIssue? Path => At(StepField.Path);
    public FieldIssue? Args => At(StepField.Args);
    public FieldIssue? TestArgs => At(StepField.TestArgs);
    public FieldIssue? WorkDir => At(StepField.WorkDir);

    private FieldIssue? At(StepField field)
    {
        var found = _issues.Where(i => i.Field == field).ToList();
        return found.Count == 0 ? null
            : new(string.Join("\n", found.Select(i => i.Message)), found.Any(i => i.Severity == Severity.Error));
    }
}
