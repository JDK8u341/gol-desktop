# Gol Desktop

[gol-search](https://github.com/JDK8u341/gol-search) 的中文 Windows x64 桌面客户端。所有搜索在本机运行，界面通过独立进程调用 golx。

## 使用

从 [Releases](https://github.com/JDK8u341/gol-desktop/releases/latest) 下载 GolDesktop-win-x64.zip，完整解压后打开 GolDesktop.exe。请将 golx.exe 和其他文件保留在同一目录。便携包包含 .NET 运行时，未签名。

- 随机统计默认显示 B3/S23 的示例数据。点击开始运行即可生成本机结果，查看前十名和完整 JSON。
- 飞船搜索可设置速度、对称性、宽度范围与限时。反应搜索需要输入文件，选择催化剂库后自动启用 catalyst 模式。
- 图案验证可选择随附的 glider.rle，保持默认参数会识别出周期 4、位移 (1, 1)。规则框会覆盖 RLE 文件头的规则。
- 规则分析与性能测试直接显示引擎报告。支持 B/S、INT 和 MAP 规则。

前三项导出 JSON，其余导出文本。切换页面或重新运行会清空当前结果，请先导出。停止运行会终止引擎进程。仅提供常用参数，完整选项可用命令行 golx.exe 查看。

## 构建

Windows x64，安装 .NET 9 SDK、Git、CMake、LLVM Clang 和 Visual Studio C++ 构建工具（含 Windows SDK、Ninja）。在 PowerShell 7 下运行以下命令。

~~~powershell
./build.ps1
~~~

脚本将 gol-search 固定到 [5a036dd](https://github.com/JDK8u341/gol-search/tree/5a036dde3bb1bae8dd73f77b81a2aef115d157d4)，使用上游脚本编译 CPU 版本，再生成 bin/app 与 bin/GolDesktop-win-x64.zip。已有本地 golx.exe 时可传 -ReuseEngine。引擎采用 Apache-2.0 许可，见 golx-LICENSE.txt。
