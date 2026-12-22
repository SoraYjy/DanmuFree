using System;
using System.IO;

namespace DanmuFree.App.Services;

/// <summary>
/// %AppData% 下的数据目录与实例变体（v2.0.0 开发隔离，两实例制）。
/// <list type="bullet">
/// <item>正式实例（仅 pack.sh 传 <c>-p:ProdBuild=true</c>）：exe=DanmuFree.exe，
/// 数据目录 <c>%AppData%/DanmuFree</c>——用户直播在用的那份。</item>
/// <item>验收实例（默认构建：dotnet run / pack-debug.sh）：exe=DanmuFreeDebug.exe，
/// 数据目录 <c>%AppData%/DanmuFree-debug</c>——settings/log 与正式版完全隔离，
/// 开发调试不碰正式应用；窗口标题带 [DEBUG]。</item>
/// </list>
/// 默认=验收是刻意的安全方向：忘传 ProdBuild 标志的最坏结果是新构建跑在隔离目录；
/// 反过来（默认正式）一次忘传就会让开发调试污染正式版 settings.json。
/// </summary>
public static class AppPaths
{
#if DEBUG_VARIANT
    public const bool IsDebugVariant = true;
    public const string DirName = "DanmuFree-debug";
    private const string ProdDirName = "DanmuFree";
#else
    public const bool IsDebugVariant = false;
    public const string DirName = "DanmuFree";
    private const string ProdDirName = "DanmuFree";
#endif

    /// <summary>本实例的配置/日志目录（%AppData% 下）。</summary>
    public static string Root => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), DirName);

#if DEBUG_VARIANT
    /// <summary>
    /// 验收实例首次启动：正式版已有 settings.json 而验收目录还没有 → 复制一份起步
    /// （免重新扫码；cookie 不离开本机）。之后两边各自演化、互不回写。
    /// </summary>
    public static void EnsureDebugSeeded(FileLogger log)
    {
        var settingsPath = Path.Combine(Root, "settings.json");
        if (File.Exists(settingsPath)) return;
        var prodSettings = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            ProdDirName, "settings.json");
        if (!File.Exists(prodSettings)) return;
        Directory.CreateDirectory(Root);
        File.Copy(prodSettings, settingsPath);
        log.Info("验收实例数据目录首次初始化：已从正式版复制 settings.json（之后两边独立演化、互不回写）");
    }
#else
    /// <summary>正式实例无播种语义，空操作（App.OnStartup 统一调用）。</summary>
    public static void EnsureDebugSeeded(FileLogger log) { }
#endif
}
