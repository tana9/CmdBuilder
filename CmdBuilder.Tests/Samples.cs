using CmdBuilder.Domain;

namespace CmdBuilder.Tests;

internal static class Samples
{
    /// <summary>失敗したら中断する行。</summary>
    public static Step Exe(string name, string test = "/t") => new() { Name = name, Path = $@"D:\batch\{name}.exe", Args = "/p", TestArgs = test, OnError = OnError.Stop };

    public static Job JobOf(params Step[] steps)
    {
        var job = new Job();
        job.Steps.AddRange(steps);
        return job;
    }
}
