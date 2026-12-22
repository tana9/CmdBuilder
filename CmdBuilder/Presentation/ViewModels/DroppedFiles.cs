namespace CmdBuilder.Presentation.ViewModels;

/// <summary>ファイルを落とした場所。</summary>
public enum DropArea { Other, StepList, ExeFile }

/// <summary>エクスプローラーから落としたファイル。</summary>
public sealed record DroppedFiles(IReadOnlyList<string> Files, DropArea Area);
