using System.ComponentModel;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using DanmuFree.App.ViewModels;
using Microsoft.Win32;
namespace DanmuFree.App.Views;

public partial class ControlWindow : Window
{
    public ControlWindow(DanmuViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        // 还原几何（位置 + 大小），夹到屏内；可调大小 + 持久化（窗口被拖动/缩放后下次还原）。
        ApplySavedGeometry(vm);
        Closing += OnControlClosing;
        // 风格（System/Light/Dark）：VM 属性变更 → 应用；启动时按保存值先校正一次（窗口未显示，无闪烁）。
        vm.PropertyChanged += OnVmThemeChanged;
        ApplyUiTheme(vm.UiTheme);
    }

    // ── 风格切换（v2.0.0 UI 重构）──
    // 两层都是「整体替换 App 级合并字典里的那一条」，替换后所有 DynamicResource 引用自动刷新：
    //   ① wpfui 控件主题 = 主题字典（…/Resources/Theme/Light|Dark.xaml）
    //   ② 控制窗 chrome 的语义色刷 = 调色板字典（UIPalette/Light|Dark.xaml）
    // 弹幕窗/通知窗全部硬编码色、不引用调色板键，不受风格切换影响。
    //
    // 刻意不调 Wpf.Ui 的 ApplicationThemeManager.Apply（2026-12 隔离探针实测，WPF-UI 4.3.0）：
    //   · 它除了换字典，还会对 Application.MainWindow——在本项目里是透明置顶的弹幕窗——执行
    //     RestoreContentBackground，把 window.Background 直接改成库的实心底色（Dark=#FF202020 /
    //     Light=#FFFAFAFA）并改合成背景色；主题没变也照做（内部 UpdateDictionary 没有「未变化」判断），
    //     等于每次启动都把弹幕窗变成实心。
    //   · Apply(ApplicationTheme.Unknown) 是空操作，不能用来表达「跟随系统」。
    private void OnVmThemeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DanmuViewModel.UiTheme) && DataContext is DanmuViewModel vm)
            ApplyUiTheme(vm.UiTheme);
    }

    private const string ThemeDictionaryPath = "pack://application:,,,/Wpf.Ui;component/Resources/Theme/";
    // pack URI 不带 component 段 = 当前执行程序集（正式 DanmuFree / 验收 DanmuFreeDebug 通吃）。
    private const string PalettePath = "pack://application:,,,/UIPalette/";

    private static void ApplyUiTheme(string themeName)
    {
        var app = Application.Current;
        if (app is null) return;
        var light = themeName switch
        {
            "Light" => true,
            "Dark" => false,
            _ => IsSystemLightTheme(), // 跟随系统：在启动 / 选中这一刻解析（本版不监听系统明暗变化）
        };
        var variant = light ? "Light" : "Dark";
        // 强调色资源（SystemAccentColorPrimary / AccentFillColorDefaultBrush…）不在主题字典里：库在运行时按
        // 「系统强调色 + 当前明暗」生成后写进 App 级 Resources。库的 Apply 会顺带做这一步，我们绕开了它，
        // 就得自己调——否则开关等强调色部位是透明的（实测症状：拨动开关「开」时只剩一个圆点）。
        // 明暗变了变体也要跟着重算，所以每次切风格都调。此方法只写资源、不碰窗口。
        Wpf.Ui.Appearance.ApplicationAccentColorManager.Apply(
            Wpf.Ui.Appearance.ApplicationAccentColorManager.GetColorizationColor(),
            light ? Wpf.Ui.Appearance.ApplicationTheme.Light : Wpf.Ui.Appearance.ApplicationTheme.Dark);
        ReplaceMergedDictionary(app, "/Resources/Theme/", ThemeDictionaryPath + variant + ".xaml");
        ReplaceMergedDictionary(app, "/UIPalette/", PalettePath + variant + ".xaml");
    }

    // GetSystemTheme 只读缓存，必须先 UpdateSystemThemeCache。归类与库的 ApplySystemTheme 一致：
    // Dark / CapturedMotion / Glow 算深色，其余算浅色（高对比主题按浅色处理）。
    private static bool IsSystemLightTheme()
    {
        Wpf.Ui.Appearance.SystemThemeManager.UpdateSystemThemeCache();
        return Wpf.Ui.Appearance.ApplicationThemeManager.GetSystemTheme() is not
            (Wpf.Ui.Appearance.SystemTheme.Dark
             or Wpf.Ui.Appearance.SystemTheme.CapturedMotion
             or Wpf.Ui.Appearance.SystemTheme.Glow);
    }

    /// <summary>在 App 级合并字典里按 Source 片段找到那一条并整体替换；找不到（App.xaml 未合并）则追加。</summary>
    private static void ReplaceMergedDictionary(Application app, string sourceFragment, string uri)
    {
        var newUri = new Uri(uri, UriKind.Absolute);
        var merged = app.Resources.MergedDictionaries;
        for (var i = 0; i < merged.Count; i++)
        {
            var src = merged[i].Source?.ToString();
            if (src is not null && src.Contains(sourceFragment, StringComparison.OrdinalIgnoreCase))
            {
                if (merged[i].Source != newUri) merged[i] = new ResourceDictionary { Source = newUri };
                return;
            }
        }
        merged.Add(new ResourceDictionary { Source = newUri });
    }

    private void ApplySavedGeometry(DanmuViewModel vm)
    {
        if (vm.ControlWidth is double w && w >= MinWidth) Width = w;
        if (vm.ControlHeight is double h && h >= MinHeight) Height = h;
        if (vm.ControlLeft is double l && vm.ControlTop is double t && IsOnScreen(l, t, Width, Height))
        { Left = l; Top = t; }
    }

    private void OnControlClosing(object? sender, CancelEventArgs e)
    {
        // 写回几何再存盘（DanmuWindow.Closing 也会 SaveSettings，幂等）。
        if (DataContext is DanmuViewModel vm)
        {
            vm.ControlLeft = Left; vm.ControlTop = Top;
            vm.ControlWidth = ActualWidth; vm.ControlHeight = ActualHeight;
            vm.SaveSettings();
        }
    }

    private static bool IsOnScreen(double left, double top, double w, double h)
    {
        var vl = SystemParameters.VirtualScreenLeft;
        var vt = SystemParameters.VirtualScreenTop;
        var vw = SystemParameters.VirtualScreenWidth;
        var vh = SystemParameters.VirtualScreenHeight;
        return left + 80 > vl && left < vl + vw - 80
            && top + 40 > vt && top < vt + vh - 40;
    }
    // 标题栏拖动；点关闭按钮（ButtonBase）不触发拖动。
    private void OnTitleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (e.OriginalSource is DependencyObject d && AncestorOf<ButtonBase>(d)) return;
        try { DragMove(); }
        catch (InvalidOperationException) { }
    }
    private static bool AncestorOf<T>(DependencyObject d) where T : class
    {
        while (d is not null)
        {
            if (d is T) return true;
            d = VisualTreeHelper.GetParent(d);
        }
        return false;
    }
    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    // wpfui 样式化的 ScrollViewer 有「滚轮只在滚动条上生效、内容区滚不动」的已知问题
    // （lepoco/wpfui#1041 同族：MouseWheel 冒泡事件被内层吞掉）。隧道事件 PreviewMouseWheel
    // 先于一切内层处理到达这里——直接驱动外层滚动并标记已处理，滚轮恢复；拖动不受影响。
    // 0.4/单位 ≈ 原生手感（一档 ±120 → ~48px）。
    private void OnScrollPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is System.Windows.Controls.ScrollViewer sv)
        {
            sv.ScrollToVerticalOffset(sv.VerticalOffset - e.Delta * 0.4);
            e.Handled = true;
        }
    }
    private void OnExit(object sender, RoutedEventArgs e)
    {
        App.IsExiting = true;   // 先置退出标志再 Shutdown：通知窗的 Closing 不再把可见开关改成 false
        Application.Current.Shutdown();
    }
    private void OnQrLoginClick(object sender, RoutedEventArgs e)
    {
        var dlg = new LoginDialog { Owner = this };
        dlg.ShowDialog();
        if (dlg.Cookie is not null && DataContext is DanmuViewModel vm)
        {
            vm.Cookie = dlg.Cookie;
            vm.SaveSettings();
        }
    }
    private void OnPickTtsRefAudio(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "音频文件 (*.wav;*.mp3)|*.wav;*.mp3|所有文件|*.*" };
        if (dlg.ShowDialog() == true && DataContext is ViewModels.DanmuViewModel vm)
            vm.TtsRefAudioPath = dlg.FileName;
    }

    // 定向回复规则行「…」：选音频文件，写回该行规则（sender 的 DataContext 即行模型）。
    private void OnPickReplySound(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ViewModels.ReplyRuleViewModel rule) return;
        var dlg = new OpenFileDialog { Filter = "音频文件 (*.wav;*.mp3)|*.wav;*.mp3|所有文件|*.*" };
        if (dlg.ShowDialog() == true) rule.SoundPath = dlg.FileName;
    }

    // ── 描边色：色块按钮点开 Win32 颜色盘（System.Windows.Forms.ColorDialog，FullOpen=自带光谱）──

    private void OnPickDanmuOutlineColor(object sender, RoutedEventArgs e)
    {
        if (DataContext is ViewModels.DanmuViewModel vm)
            vm.DanmuOutlineColor = PickColor(vm.DanmuOutlineColor);
    }

    private void OnPickNotifyOutlineColor(object sender, RoutedEventArgs e)
    {
        if (DataContext is ViewModels.DanmuViewModel vm)
            vm.NotifyOutlineColor = PickColor(vm.NotifyOutlineColor);
    }

    /// <summary>打开颜色盘选色；取消/失败返回原值。</summary>
    private string PickColor(string currentText)
    {
        var current = Colors.Black;
        try { current = (Color)ColorConverter.ConvertFromString(currentText); }
        catch (FormatException) { }
        using var dlg = new System.Windows.Forms.ColorDialog
        {
            FullOpen = true,
            Color = System.Drawing.Color.FromArgb(current.A, current.R, current.G, current.B),
        };
        return dlg.ShowDialog(new WpfWindowHandle(this)) == System.Windows.Forms.DialogResult.OK
            ? $"#{dlg.Color.A:X2}{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}"
            : currentText;
    }

    // 把 WPF 窗口句柄包给 WinForms 对话框作 owner（保持在主窗前）。
    private sealed class WpfWindowHandle(Window window) : System.Windows.Forms.IWin32Window
    {
        public IntPtr Handle => new WindowInteropHelper(window).Handle;
    }
}
