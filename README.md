# Gol Desktop

[gol-search](https://github.com/JDK8u341/gol-search) 的中文 Windows x64 桌面客户端。搜索、图案演化和硬件检测都在运行程序的电脑上完成。

## 快速开始

从 [Releases](https://github.com/JDK8u341/gol-desktop/releases/latest) 下载 GolDesktop-win-x64.zip，完整解压并打开 GolDesktop.exe。便携包内含 .NET 运行时和 CPU 版 golx，未签名。请保持包内文件在同一目录，尤其是带有进度支持的 golx.exe。

- **随机统计** 首次打开显示标明来源的示例数据。点击开始运行，查看样本速度、对象数量与分布。列表支持类型筛选、名称和 apgcode 搜索。条形长度相对筛选结果中的最大值，百分比相对全部对象。
- **飞船搜索与反应搜索** 可点选结果查看图案、周期和验证状态。反应搜索可选择 CFG、RLE 等输入，选填催化剂库后进入催化搜索。
- **图案验证** 载入随附的滑翔机示例，默认规则下自动检测到周期 4、位移 (1, 1)。规则框会覆盖 RLE 文件头中的规则。
- **规则分析** 展示邻居数量、诞生和存活条件、对称性及规则内核。支持 B/S、INT、MAP。
- **性能测试** 展示批处理和稀疏网格的吞吐量、初始化耗时。
- **工具信息** 每次打开都调用该设备上的 golx rule-info。修改规则后按回车或点击重新检测。CPU 型号来自 Windows，规则内核和 7 项可用指令扩展来自 golx 的运行时检测。界面依据随包引擎的分派条件分别推算通用计算、随机统计阶段 A 和 Tile24 的路径。它显示默认条件下的选择，未对每一次指令执行做跟踪。

切换页面会在内存中保留最近一次成功结果。退出前请导出所需数据。原始数据窗口提供日志和引擎生成的 JSON（如有）。

## 进度与预览

- 随机统计以已处理完的样本块计数。预计剩余时间按平均速度估算，慢样本处理期间数字可能暂时不动。
- 飞船、反应搜索无法预知完整搜索树大小。分别显示限时用量、目标结果数与实际探索节点。搜索可以提前结束。
- 验证使用已检测代数，自动识别周期时可提前结束。性能测试分别计量批次和稀疏网格代数。短任务可能直接完成。
- 统计对象按 apgcode 解码，搜索结果优先读取 RLE。播放和单步采用 golx 提供的 512 项规则表，复制 RLE 始终取初始图案。B0 和大图案仅静态预览。预览超过 5,000 个活细胞或达到 10,000 代时自动暂停。缺少可解码数据的记录仍可查看原始内容。

## 构建与测试

在 Windows x64 安装 .NET 9 SDK、Git、CMake、LLVM Clang 和 Visual Studio C++ 构建工具（含 Windows SDK、Ninja），从项目目录运行 PowerShell 7。

~~~powershell
./build.ps1
dotnet run --project tests -c Release
~~~

构建脚本检出 [gol-search 5a036dd](https://github.com/JDK8u341/gol-search/tree/5a036dde3bb1bae8dd73f77b81a2aef115d157d4)，在构建目录应用 progress.patch，再通过上游脚本编译。输出目录为 bin/v0.2.0，便携包为 bin/GolDesktop-win-x64.zip。已有匹配的本地 golx.exe 时可用 -ReuseEngine。修改补丁后请在全新构建目录重新编译。

补丁仅在设置 GOL_DESKTOP_PROGRESS 时通过标准错误流输出 @golx 计数和 @lut 规则表。正常命令行输出和结果文件格式保持不变。引擎采用 Apache-2.0 许可，见 golx-LICENSE.txt。
