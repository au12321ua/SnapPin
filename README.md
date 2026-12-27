# <img src="docs/images/snappin.png" width="40" alt=""> SnapPin

Windows 10 / 11 x64 截图、标注、贴图和翻译工具。单文件免安装，截图和贴图可离线使用。

[下载 Windows x64](https://github.com/au12321ua/SnapPin/releases/latest/download/SnapPin.exe) · [使用指南](docs/guide.md) · [反馈问题](https://github.com/au12321ua/SnapPin/issues) · [MIT](LICENSE)

## 快速开始

运行 `SnapPin.exe`，点击 **保存并最小化到托盘**。按 `F1` 拖动框选，松开鼠标即可标注、复制或贴到桌面。

![截图选区与标注工具栏](docs/images/editor.png)

| 默认快捷键 | 操作 |
| --- | --- |
| `Ctrl+C` / `Ctrl+S` | 复制 / 保存图片 |
| `F3` | 有选区时贴出选区，否则贴出剪贴板图片 |
| `Shift+F3` | 隐藏或显示当前贴图组 |
| `Ctrl+T` | 翻译选区或贴图 |
| `Esc` | 取消截图、退出画笔或关闭贴图 |

右击托盘图标，打开 **[快捷键设置](docs/images/shortcuts.png)**，可修改包括 `Ctrl+T` 在内的 14 项快捷键。

拖动贴图可移动，滚轮缩放，`Ctrl+滚轮` 调整透明度。**退出程序会清空贴图，请提前保存。**

## 翻译（可选）

双击托盘图标，填入 [Google Cloud Translation API Key](https://cloud.google.com/translate/docs/setup)，选择识别语言并保存。Windows OCR 在本机识别图片，仅将文字发给 Google 翻译，可能产生费用。

## 从源码构建

在仓库根目录用 PowerShell 运行 `.\build.ps1`，生成 `bin\SnapPin.exe`。运行 `.\test.ps1` 可执行离线测试。
