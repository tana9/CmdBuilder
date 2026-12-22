using System.Runtime.ExceptionServices;
using System.Windows.Threading;

namespace CmdBuilder.Tests.Presentation;

/// <summary>画面と同じく、Dispatcherが動くスレッドでテストする。</summary>
internal static class Ui
{
    public static void Run(Func<Task> test)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            var frame = new DispatcherFrame();
            Go();
            Dispatcher.PushFrame(frame);
            dispatcher.InvokeShutdown();

            async void Go()
            {
                try { await test(); }
                catch (Exception ex) { error = ex; }
                finally { frame.Continue = false; }
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) ExceptionDispatchInfo.Throw(error);
    }
}
