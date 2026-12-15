# 参考项目与实现说明

青舟清理 2 基于本项目的 1.0 版 C# 工程继续开发。开发中查阅了以下公开代码，各功能按本项目的数据模型、Windows 接口和交互独立实现。发行包未嵌入这些项目的二进制文件、源码片段、图标或清理规则文件。下列项目与本项目没有隶属或背书关系。

| 参考项目 | 查阅的版本和源码 | 在青舟中的实现 |
| --- | --- | --- |
| WinDirStat · GPL-3.0-or-later | [2.9.3 选择与清理操作](https://github.com/windirstat/windirstat/blob/release/v2.9.3/windirstat/WinDirStatModel.Actions.cpp) | Results.cs、Batch.cs 和 Shell.cs 将结果选择集交给复核、移动及 Windows 回收站。 |
| BleachBit · GPL-3.0-or-later | [6.0.6 预览与执行](https://github.com/bleachbit/bleachbit/blob/v6.0.6/bleachbit/Worker.py) · [Firefox 目录](https://github.com/bleachbit/bleachbit/blob/v6.0.6/cleaners/firefox.xml) | Engine.cs 识别常见缓存目录，依文件年龄与类型筛选，分开处理预览和执行。 |
| Czkawka Core · MIT | [12.0.2 分阶段比对](https://github.com/qarmin/czkawka/blob/12.0.2/czkawka_core/src/tools/duplicate/core.rs) | Copies.cs 对相同大小的文件分阶段计算摘要，以只读锁保护保留文件。未使用 Krokiet 界面代码。 |
| Bulk Crap Uninstaller · Apache-2.0 | [6.3 卸载条目模型](https://github.com/BCUninstaller/Bulk-Crap-Uninstaller/blob/v6.3/source/UninstallTools/ApplicationUninstallerEntry.cs) | Shell.cs 读取 Windows 注册的安装信息，Batch.cs 用交互队列推进卸载。 |

本项目只实现表中的功能范围。大型文件系统的加速扫描、相似视频识别、强制卸载和注册表清理未集成。
