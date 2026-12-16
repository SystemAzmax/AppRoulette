using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace AppRoulette.Sync;

/// <summary>
/// この PC（Windows のインストール）を見分けるための値を取得します。
/// 端末の ID を覚えたファイルが、バックアップなどで別の PC に移ったことに気づくために使います。
/// Windows の <c>MachineGuid</c> をそのままは覚えず、SHA-256 のハッシュにします。
/// </summary>
public static class MachineKey
{
    /// <summary><c>MachineGuid</c> があるレジストリのキー。</summary>
    private const string CRYPTOGRAPHY_KEY = @"SOFTWARE\Microsoft\Cryptography";

    /// <summary><c>MachineGuid</c> の値の名前。</summary>
    private const string MACHINE_GUID_NAME = "MachineGuid";

    /// <summary>
    /// この PC を見分けるための値を取得します。
    /// </summary>
    /// <returns>値（16 進数の文字列）。取得できなければ <c>null</c>。</returns>
    public static string? GetCurrent()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            // 32 ビットのアプリでも 64 ビットの場所を読む（WOW6432Node には無いため）
            using var baseKey = RegistryKey.OpenBaseKey(
                RegistryHive.LocalMachine,
                RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(CRYPTOGRAPHY_KEY);
            if (key?.GetValue(MACHINE_GUID_NAME) is not string machineGuid
                || string.IsNullOrWhiteSpace(machineGuid))
            {
                return null;
            }

            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(
                machineGuid.Trim().ToLowerInvariant()));
            return Convert.ToHexStringLower(hash);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException
            or UnauthorizedAccessException
            or IOException)
        {
            return null;
        }
    }
}
