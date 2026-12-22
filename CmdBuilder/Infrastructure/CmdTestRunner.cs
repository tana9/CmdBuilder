using System.Diagnostics;
using System.IO;

using CmdBuilder.Application;
using CmdBuilder.Domain;

namespace CmdBuilder.Infrastructure;

/// <summary>テスト用のcmdを一時ファイルに書き、本番と同じくcmd.exe経由で動かす。</summary>
public sealed class CmdTestRunner(ICmdFileStore files) : ITestRunner
{
    private Process? _process;

    public async Task<int> RunAsync(string content, Action<string> onLine)
    {
        var file = Path.Combine(Path.GetTempPath(), $"CmdBuilder_{Guid.NewGuid():N}.cmd");
        files.Write(file, content);
        try { return await RunFileAsync(file, onLine); }
        finally { TryDelete(file); }
    }

    public void Cancel()
    {
        try { _process?.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { } // 直前に終了していた
    }

    private async Task<int> RunFileAsync(string file, Action<string> onLine)
    {
        using var process = new Process { StartInfo = StartInfo(file) };
        process.OutputDataReceived += (_, e) => { if (e.Data != null) onLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data != null) onLine(e.Data); };
        try
        {
            process.Start();
            _process = process;
            // キー入力を待つexeで止まらないよう、標準入力は閉じておく
            process.StandardInput.Close();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await process.WaitForExitAsync();
            return process.ExitCode;
        }
        finally { _process = null; }
    }

    private static ProcessStartInfo StartInfo(string file) => new("cmd.exe", $"/d /s /c \"\"{file}\"\"")
    {
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        StandardOutputEncoding = CmdEncoding.Encoding,
        StandardErrorEncoding = CmdEncoding.Encoding,
    };

    private static void TryDelete(string file)
    {
        try { File.Delete(file); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
