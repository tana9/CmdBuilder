namespace CmdBuilder.Application;

public interface IErrorLog
{
    /// <summary>想定外のエラーを記録する。</summary>
    /// <returns>記録したファイル。記録できなければ null。</returns>
    string? Write(Exception error);
}
