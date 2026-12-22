namespace CmdBuilder.Presentation.ViewModels;

/// <summary>生成されるcmdのうち、目立たせる行。</summary>
/// <param name="First">最初の行。1から数える。</param>
public sealed record CodeLines(int First, int Count);
