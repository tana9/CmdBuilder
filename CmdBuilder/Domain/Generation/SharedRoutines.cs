namespace CmdBuilder.Domain.Generation;

/// <summary>どのステップからも呼ばれる共通の処理。cmdの末尾にまとめて書く。</summary>
/// <param name="onScreen">画面から動かすなら true。ログのファイルを作らず、進み具合の目印を出す。</param>
internal sealed class SharedRoutines(CmdWriter w, bool onScreen)
{
    // %date% は地域設定で書式が変わるため、PowerShellで固定書式の日付を得る
    private const string ReadNow = """
        for /f "delims=" %%i in ('powershell -NoProfile -Command "(Get-Date).ToString('yyyyMMdd_HHmmss', [Globalization.CultureInfo]::InvariantCulture)"') do set "CB_NOW=%%i"
        if not defined CB_NOW (
          echo 日付を取得できないため、何も実行せずに終わります
          exit /b 1
        )
        """;

    // %~n0 はこのcmd自身の名前。cmdの名前を変えても、ログの名前がそろう
    private const string OpenLog = """
        if not exist "%CB_LOG_FOLDER%\" mkdir "%CB_LOG_FOLDER%" 2>nul
        set "CB_LOG=%CB_LOG_FOLDER%\%~n0_%CB_NOW%.log"
        type nul >>"%CB_LOG%" || (
          echo ログに書けないため、何も実行せずに終わります: "%CB_LOG%"
          exit /b 1
        )
        """;

    // 起動した時刻から計算する。実行中に0時をまたいでも、日付が食い違わない
    private const string Date = """

        :日付
        rem 日付を変数に入れる。引数は、変数の名前、書式、ずらす日数
        set "CB_NAME=日付の計算"
        set "CB_RC=1"
        set "%~1="
        for /f "delims=" %%i in ('powershell -NoProfile -Command "[datetime]::ParseExact('%CB_NOW%', 'yyyyMMdd_HHmmss', $null).AddDays(%~3).ToString('%~2', [Globalization.CultureInfo]::InvariantCulture)"') do set "%~1=%%i"
        if not defined %~1 exit /b 1
        exit /b 0
        """;

    private const string Begin = """
        set "CB_MOVED="
        set "CB_MSG=開始 %CB_NAME%"
        call :ログ
        if defined CB_EXE if not exist "%CB_EXE%" (
          set "CB_MSG=ファイルがありません: %CB_EXE%"
          call :ログ
          exit /b 9009
        )
        pushd "%CB_FOLDER%" 2>nul || (
          set "CB_MSG=作業フォルダーに移動できません: %CB_FOLDER%"
          call :ログ
          exit /b 9009
        )
        set "CB_MOVED=1"
        exit /b 0
        """;

    // 記号入りの名前でも壊れないよう、変数に入れて遅延展開で出力する
    private const string ContinueAndLog = """

        :失敗しても続行
        rem 最初の失敗の終了コードを覚えておき、最後に返す
        if not defined CB_FAILED set "CB_FAILED=%CB_RC%"
        set "CB_MSG=失敗しましたが継続します %CB_NAME%"
        call :ログ
        exit /b 0

        :ログ
        rem 時刻を付けて、画面とログの両方に1行出す
        setlocal EnableDelayedExpansion
        set "CB_LINE=[%date% %time%] !CB_MSG!"
        echo(!CB_LINE!
        if defined CB_LOG >>"!CB_LOG!" echo(!CB_LINE!
        endlocal
        exit /b 0
        """;

    /// <param name="usesDates">引数に日付を使うか。</param>
    public void Write(bool usesDates)
    {
        w.Line();
        w.Line();
        w.Heading(bold: true,
            " ここから下は、上の「call :○○」で呼ばれる共通の処理です。",
            " 何を実行しているかを知るだけなら、読む必要はありません。");
        WritePrepare(usesDates);
        if (usesDates) w.Lines(Date);
        WriteBegin();
        WriteEnd();
        w.Lines(ContinueAndLog);
    }

    private void WritePrepare(bool usesDates)
    {
        w.Line();
        w.Line(":準備");
        if (!onScreen) w.Line("rem ログのファイルを用意する。書けなければ、何も実行せずに終わる");
        w.Line("set \"CB_FAILED=\"");
        w.Line("set \"CB_LOG=\"");
        w.Line("set \"CB_NOW=\"");
        if (!onScreen || usesDates) w.Lines(ReadNow);
        if (!onScreen) w.Lines(OpenLog);
        w.Line("set \"CB_MSG=開始\"");
        w.Line("call :ログ");
        w.Line("exit /b 0");
    }

    private void WriteBegin()
    {
        w.Line();
        w.Line(":開始");
        w.Line("rem 実行ファイルとフォルダーがあるか確かめ、そのフォルダーに移る");
        Mark("START %CB_INDEX%");
        w.Lines(Begin);
    }

    private void WriteEnd()
    {
        w.Line();
        w.Line(":終了");
        w.Line("rem 実行ファイルが成功したかを調べる。終了コードが0なら成功");
        w.Line("set \"CB_RC=%ERRORLEVEL%\"");
        w.Line("if defined CB_MOVED popd");
        w.Line("set \"CB_MSG=終了 %CB_NAME% 終了コード=%CB_RC%\"");
        w.Line("call :ログ");
        w.Line("if \"%CB_RC%\"==\"0\" (");
        Mark("OK %CB_INDEX% %CB_RC%", "  ");
        w.Line("  exit /b 0");
        w.Line(")");
        Mark("NG %CB_INDEX% %CB_RC%");
        w.Line("exit /b 1");
    }

    private void Mark(string progress, string indent = "")
    {
        if (onScreen) w.Line($"{indent}echo {CmdGenerator.Marker} {progress}");
    }
}
