namespace CmdBuilder.Domain.Importing;

/// <param name="Unread">読み取れなかった行。ジョブの中にもコメントとして残してある。</param>
/// <param name="Notes">元のcmdと動きが変わりうる点。</param>
public sealed record CmdImport(Job Job, IReadOnlyList<string> Unread, IReadOnlyList<string> Notes);
