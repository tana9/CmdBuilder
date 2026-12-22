using System.IO;
using System.Text;

using CmdBuilder.Application;
using CmdBuilder.Domain;

namespace CmdBuilder.Infrastructure;

/// <summary>ジョブ定義をTOMLファイルで保存する。</summary>
public sealed class TomlJobStore : IJobStore
{
    public string ToText(Job job) => JobTomlWriter.Write(job);
    public Job Parse(string text) => JobTomlReader.Read(text);

    public string Read(string file) => File.ReadAllText(file, Encoding.UTF8);

    public void Save(Job job, string file)
    {
        // 書き込み中に落ちても元の定義が壊れないよう、別名で書いてから置き換える
        var temp = file + ".tmp";
        File.WriteAllText(temp, ToText(job), new UTF8Encoding(false));
        File.Move(temp, file, overwrite: true);
    }
}
