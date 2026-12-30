using System.Runtime.InteropServices;
using Microsoft.Windows.AppLifecycle;

namespace AppRoulette.Services;

/// <summary>
/// アプリを 1 つだけ起動するための処理。
/// 2 つ起動すると、それぞれが起動したときに読んだリストを持ち続け、
/// 古いほうの保存が新しい内容を上書きするためです。
/// </summary>
internal static class SingleInstance
{
    /// <summary>起動しているアプリを探すための名前。</summary>
    private const string INSTANCE_KEY = "main";

    /// <summary>
    /// 起動しているアプリに、手前に出すよう頼んで待つ最長の時間。
    /// </summary>
    private static readonly TimeSpan REDIRECT_TIMEOUT =
        TimeSpan.FromSeconds(10);

    /// <summary>
    /// すでに起動していれば、そのウィンドウを手前に出すよう頼みます。
    /// </summary>
    /// <returns>
    /// すでに起動していて、今起動したほうを終わらせるときは <c>true</c>。
    /// </returns>
    public static bool TryShowRunningApp()
    {
        AppInstance owner;
        try
        {
            owner = AppInstance.FindOrRegisterForKey(INSTANCE_KEY);
        }
        catch (Exception ex)
        {
            // 調べられないときは、使えなくなるよりよいので、そのまま起動する
            ApplicationLogger.LogError("起動しているアプリの確認", ex);
            return false;
        }

        if (owner.IsCurrent)
        {
            return false;
        }

        try
        {
            // 利用者が今起動したこのアプリだけが、
            // ほかのアプリがウィンドウを手前に出すことを許せる
            _ = AllowSetForegroundWindow(owner.ProcessId);

            var arguments = AppInstance.GetCurrent().GetActivatedEventArgs();
            Task.Run(() => owner.RedirectActivationToAsync(arguments)
                    .AsTask()
                    .WaitAsync(REDIRECT_TIMEOUT))
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception ex)
        {
            // 手前に出せなくても、リストを上書きしないよう、2 つ目は起動しない
            ApplicationLogger.LogError("起動しているアプリの表示", ex);
        }

        return true;
    }

    /// <summary>
    /// ほかの起動から頼まれたときに、ウィンドウを手前に出すようにします。
    /// </summary>
    /// <param name="window">手前に出すウィンドウ。</param>
    public static void ShowOnRequest(MainWindow window)
    {
        // 頼まれたことは、UI スレッドとは別のスレッドで届く
        var dispatcherQueue = window.DispatcherQueue;
        AppInstance.GetCurrent().Activated += (_, _) =>
            dispatcherQueue.TryEnqueue(window.BringToFront);
    }

    /// <summary>
    /// 終わりかけのこのアプリに、手前に出すよう頼まれないようにします。
    /// このあとに起動したほうは、2 つ目ではなく、ふつうに起動します。
    /// 起動したほうが古い内容を読まないよう、すべて保存してから呼びます。
    /// </summary>
    public static void Release()
    {
        try
        {
            AppInstance.GetCurrent().UnregisterKey();
        }
        catch (Exception ex)
        {
            ApplicationLogger.LogError("起動しているアプリの登録の取り消し", ex);
        }
    }

    /// <summary>
    /// 指定したプロセスが、ウィンドウを手前に出すことを許します。
    /// </summary>
    /// <param name="processId">許すプロセスの番号。</param>
    /// <returns>許せたら <c>true</c>。</returns>
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(uint processId);
}
