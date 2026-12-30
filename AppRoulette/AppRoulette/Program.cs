using System.Threading;
using AppRoulette.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace AppRoulette
{
    /// <summary>
    /// 起動の入口。すでに起動していれば、そのウィンドウを手前に出して終わります。
    /// それ以外は、XAML が自動で作る Main と同じことをします
    /// （自動で作る Main は、csproj の DISABLE_XAML_GENERATED_MAIN で止めています）。
    /// </summary>
    internal static class Program
    {
        /// <summary>
        /// アプリを起動します。
        /// </summary>
        [STAThread]
        private static void Main()
        {
            WinRT.ComWrappersSupport.InitializeComWrappers();

            // リリース版でも原因を調べられるよう、エラーをファイルにも記録する
            ApplicationLogger.Configure(App.GetLogFilePath());

            if (SingleInstance.TryShowRunningApp())
            {
                return;
            }

            Application.Start(_ =>
            {
                SynchronizationContext.SetSynchronizationContext(
                    new DispatcherQueueSynchronizationContext(
                        DispatcherQueue.GetForCurrentThread()));
                new App();
            });
        }
    }
}
