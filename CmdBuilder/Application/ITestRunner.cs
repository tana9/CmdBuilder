namespace CmdBuilder.Application;

/// <summary>テスト用のcmdを実際に動かす。</summary>
public interface ITestRunner
{
    /// <param name="onLine">出力1行ごとに呼ぶ。別スレッドから呼ばれることがある。</param>
    /// <returns>終了コード。</returns>
    Task<int> RunAsync(string content, Action<string> onLine);
    void Cancel();
}
