using System.Runtime.ExceptionServices;
using System.Windows.Threading;

using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Commands;

namespace CmdBuilder.Tests;

/// <summary>
/// 画面と同じく、Dispatcherが動くSTAのスレッドでテストする。
/// 標準の Apartment は TestCase どうしでスレッドを使い回し、Dispatcher に付けたものが次に残るので、1件ごとに作る。
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class WpfAttribute : NUnitAttribute, IWrapTestMethod
{
    public TestCommand Wrap(TestCommand command) => new DispatcherCommand(command);

    private sealed class DispatcherCommand(TestCommand inner) : DelegatingTestCommand(inner)
    {
        public override TestResult Execute(TestExecutionContext context)
        {
            ExceptionDispatchInfo? error = null;
            var thread = new Thread(() =>
            {
                // await の続きも、このスレッドで動かす
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                try { context.CurrentResult = innerCommand.Execute(context); }
                catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); }
                finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            error?.Throw();
            return context.CurrentResult;
        }
    }
}
