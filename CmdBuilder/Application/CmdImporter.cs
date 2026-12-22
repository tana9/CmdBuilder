using System.IO;

using CmdBuilder.Domain.Generation;
using CmdBuilder.Domain.Importing;

namespace CmdBuilder.Application;

/// <summary>手書きのcmdファイルを読み取る。元のファイルには触れない。</summary>
public sealed class CmdImporter(ICmdFileStore files)
{
    /// <exception cref="FormatException">取り込める内容ではない。</exception>
    /// <exception cref="IOException">ファイルを読めない。</exception>
    public CmdImport Import(string file)
    {
        var content = files.Read(file) ?? throw new FileNotFoundException($"ファイルがありません。\n{file}");
        if (CmdGenerator.IsGenerated(content))
            throw new FormatException("このツールで生成したcmdですが、同じ場所に同じ名前の設定ファイル (toml) がありません。元になった設定ファイルを開いてください。");
        var import = CmdParser.Parse(content, file);
        return import.Job.Steps.Any(s => s.IsExe) ? import : throw new FormatException("実行ファイルを動かす行を読み取れませんでした。");
    }
}
