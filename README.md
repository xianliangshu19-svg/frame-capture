# 框取 · Frame Capture

Windows 10 / 11 的快捷键截图与区域录屏工具。此仓库提供 v0.1 的 C# 源码，不附带预编译程序。

## 从源码构建

在 Windows 的 PowerShell 中进入本目录，运行 `.\build.ps1`。编译使用 Windows 本机的 .NET Framework C# 编译器，生成 `Frame.exe`。

## 使用说明

1  下载 ZIP 并「全部解压缩」，双击 Frame.exe。
   不用安装，不用管理员权限，不联网，不会自动开机启动。
   程序启动后只在任务栏右下角托盘显示图标，可能收在「^」里。
   这是未签名的试用版。如果系统或单位安全策略拦截，请不要关闭系统保护。

2  Ctrl + Alt + S：鼠标所在的屏幕进入截图选区。
   矩形 / 手绘：拖动，松手复制；按住 Shift 松手同时保存 PNG。
   R = 矩形，F = 手绘，P = 多边形，Tab = 切换模式。
   多边形：点选顶点，Enter 完成；Backspace 撤回一个点。
   多边形 Shift + Enter 完成并保存 PNG。Esc 取消。
   不规则 PNG 选区外是透明的；部分只读取普通剪贴板位图的软件
   可能不保留透明，遇到这种情况请使用保存的 PNG。

3  Ctrl + Alt + R：拖出矩形选区，按 Enter 或点「开始」。
   再按 Ctrl + Alt + R 停止。停止后等托盘提示「录屏已保存」。
   当前版录制画面和鼠标光标，不录系统声音或麦克风；MP4 目标 24fps，
   最大 1920×1080。录屏只支持矩形，不支持跨屏或任意形状录屏。
   使用 Windows 的媒体编码器；Windows N 可能需要 Media Feature Pack。

4  右键托盘图标：「设置」可以更改快捷键字母、开启截图自动保存；
   「打开保存位置」可以找到文件；「退出」关闭软件。
   文件只保存在本机 %LOCALAPPDATA%\FrameCapture\Captures。
   全局快捷键冲突时可用托盘菜单启动功能并更换按键。

5  建议第一次用普通桌面做两个测试：
   - 框选记事本，松手后在画图里 Ctrl + V，确认截图正常。
   - 框录桌面 5 秒，停止后打开 MP4 看画面和鼠标。
   腾讯视频等应用的受保护画面可能只显示黑色；本工具不绕过内容保护。
   录屏前请检查画面有没有需要排除的隐私信息。

交互参考
- PixPin：选区和截图模式 https://pixpin.cn/docs/screenshot/modes
- ShareX：区域选择、自由手绘 https://getsharex.com/docs/region-capture
- Microsoft：Windows Media Foundation 编码
  https://learn.microsoft.com/en-us/windows/win32/medfound/tutorial--using-the-sink-writer-to-encode-video

验证范围
- 在云端以 .NET Framework 4.8 引用、警告视为错误，编译 Windows 程序。
- 选区、跨坐标定位、视频尺寸等 11 项逻辑检查通过。
- 云端没有 Windows 桌面，未实测 Windows 快捷键、GDI 采集或 MP4 编码。
- tests/Test-Encoder.ps1 是可选编码自测，只生成测试图案，不录桌面。
- src/ 附上完整源代码，便于检查或后续继续改。
