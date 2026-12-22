using CmdBuilder.Domain;

namespace CmdBuilder.Presentation.ViewModels;

/// <param name="StepIndex">対象のステップ。ジョブ全体の問題なら -1。</param>
public sealed record IssueViewModel(string Text, Severity Severity, int StepIndex)
{
    public bool IsError => Severity == Severity.Error;
    public bool IsWarning => Severity == Severity.Warning;
}
