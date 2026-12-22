using CmdBuilder.Domain;

namespace CmdBuilder.Application;

/// <summary>ジョブの問題を、このPCのファイルも見ながら調べる。</summary>
public sealed class JobInspector(IFileSystem files, JobSession session)
{
    /// <summary>ファイルの有無を見ずに、すぐ分かる問題だけを調べる。</summary>
    public List<Issue> CheckWithoutFiles(Job job) => JobChecker.Check(job, null, session.FileFolder, _ => true, _ => true);

    /// <summary>応答しない共有フォルダーで画面が固まらないよう、裏で調べる。</summary>
    /// <param name="targets">調べるステップ。null なら有効なステップすべて。</param>
    public Task<List<Issue>> CheckAsync(Job job, IReadOnlyCollection<Step>? targets = null)
    {
        var folder = session.FileFolder;
        return Task.Run(() => JobChecker.Check(job, targets, folder, files.FileExists, files.DirectoryExists));
    }
}
