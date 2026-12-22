using System.IO;

namespace CmdBuilder.Application;

/// <summary>例外の見分け方。</summary>
public static class FileErrors
{
    extension(Exception error)
    {
        /// <summary>ファイルが無い、使用中、権限がないなど、ファイルを読み書きできなかったことによるもの。</summary>
        public bool IsFileError => error is IOException or UnauthorizedAccessException;
    }
}
