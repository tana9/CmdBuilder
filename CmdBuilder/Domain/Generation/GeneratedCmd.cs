namespace CmdBuilder.Domain.Generation;

/// <summary>生成したcmdと、どこがどのステップの部分か。</summary>
/// <param name="StepLines">ステップごとの行の範囲。ジョブの中の並びと同じ順。</param>
public sealed record GeneratedCmd(string Text, IReadOnlyList<LineRange> StepLines);

/// <summary>行の範囲。</summary>
/// <param name="First">最初の行。1から数える。</param>
public readonly record struct LineRange(int First, int Count);
