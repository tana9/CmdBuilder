using CmdBuilder.Domain;

namespace CmdBuilder.Application;

/// <summary>ジョブ定義の保存と読み込み。</summary>
public interface IJobStore
{
    /// <summary>ファイルの中身を、手で書いたコメントなども含めてそのまま読む。</summary>
    string Read(string file);
    void Save(Job job, string file);

    string ToText(Job job);
    /// <exception cref="FormatException">定義の書式が正しくない。</exception>
    Job Parse(string text);
}
