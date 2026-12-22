using System.Text;

namespace CmdBuilder.Domain;

/// <summary>cmdの文字コード。Shift_JIS(CP932)で書き、表せない文字があれば例外になる。</summary>
public static class CmdEncoding
{
    public static Encoding Encoding { get; } = Create();

    public static bool CanEncode(string s)
    {
        try { Encoding.GetByteCount(s); return true; }
        catch (EncoderFallbackException) { return false; }
    }

    /// <summary>手書きのcmdも読めるよう、UTF-8として正しければUTF-8、違えばShift_JISとみなす。</summary>
    public static string Decode(byte[] bytes)
    {
        try { return new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF'); }
        catch (DecoderFallbackException) { return Encoding.GetString(bytes); }
    }

    private static Encoding Create()
    {
        System.Text.Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return System.Text.Encoding.GetEncoding(932, EncoderFallback.ExceptionFallback, DecoderFallback.ReplacementFallback);
    }
}
