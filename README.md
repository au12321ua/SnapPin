# SnapTrans

**在 Windows 上按下 `Ctrl + Alt + T`，框选外文，松开鼠标就能在选区旁读到简体中文。**

[下载 SnapTrans.exe](https://github.com/au12321ua/snapTrans/releases/latest/download/SnapTrans.exe) · [版本说明与校验值](https://github.com/au12321ua/snapTrans/releases/latest) · [反馈问题](https://github.com/au12321ua/snapTrans/issues) · [MIT 许可证](LICENSE)

适用于 Windows 10 / 11 x64。单文件运行，无需安装。截图在本机由 Windows OCR 识别，只有文字会发送到 Google Cloud Translation Basic v2。**翻译需要你自己的 Google Cloud API Key，可能产生费用。**

## 从框选到译文

![框选英文 Hello world，选区外的内容变暗](docs/images/selection.png)

![短句会显示在紧凑的译文浮窗中](docs/images/translation.png)

长段落会自动展开。可以拖动、调整大小、选中文字，或一键复制整段译文。

![段落译文浮窗](docs/images/paragraph.png)

以上界面由应用使用示例文字渲染。SnapTrans 不会把你的截图写进项目目录。

## 第一次使用

1. 下载上方的 **SnapTrans.exe**，放在方便保留的位置并运行。GitHub 自动提供的 Source code 压缩包用于从源码构建。
2. 在 [Google Cloud 项目](https://cloud.google.com/translate/docs/setup)中启用 Cloud Translation API，配置结算并创建 [Basic v2 可用的 API Key](https://cloud.google.com/translate/docs/authentication)。建议将密钥限制到该 API，并查看[计费规则](https://cloud.google.com/translate/pricing)和项目配额。
3. 在设置中粘贴密钥，点击 **测试连接**。程序会发送一次 `Hello world` 翻译请求。留空也能检查框选和 OCR 是否成功，但不会显示原文或译文。
4. 选择与原文对应的 **识别语言**，点击 **保存并最小化到托盘**，回到要阅读的页面，按 `Ctrl + Alt + T`，按住鼠标左键拖动选区，松开后等待译文。
5. 双击系统托盘里的绿色 **T** 图标可重新打开设置。右击可框选、打开设置或退出。更新时先从托盘退出，再替换 EXE 即可保留原配置。

<details>
<summary>查看设置界面</summary>

![快捷键、密钥、字体预览和段落选项](docs/images/settings.png)

</details>

## 操作速查

| 操作 | 效果 |
| --- | --- |
| `Ctrl + Alt + T` | 开始框选，再次使用时关闭旧译文 |
| `Esc` / 框选时右击 | 关闭浮窗或取消框选 |
| 拖动浮窗顶部 / 边角 | 移动窗口 / 调整尺寸 |
| 双击浮窗顶部 | 恢复自动布局 |
| 在译文上 `Ctrl + 滚轮` 或按 `Ctrl + 加号 / 减号` | 调整字号，在本次运行中保留 |
| `Ctrl + C` | 复制选中的文字，未选择时复制全文 |
| 右上角复制图标 | 复制整段译文 |

在设置的快捷键框中直接按新组合键，例如 `Shift + F9` 或 `Ctrl + Shift + T`。建议避免仅用 Shift 加字母，以免影响大写输入。译文字体可从已安装的系统字体里选择，预览后保存，下次框选生效。

## 识别语言

SnapTrans 会列出 Windows 已安装的非中文 OCR 语言。首次使用优先选择英语，没有英语时选择列表中的第一项。右击托盘图标，打开 **识别语言** 即可切换并保存，也可以在设置里更改。每次框选使用一种语言，不会自动猜测图片中的语种。

OCR 完全在本机运行，无需单独的 OCR 密钥或模型文件。新装 Windows OCR 组件后，重新打开托盘菜单或设置即可刷新列表。只有中文识别器时，需先在 Windows 中添加一种非中文 OCR 组件。[查看本机语言和识别流程](docs/ocr.md)

## 换行与识别

默认开启 **自动合并英文段落内的换行**。程序利用 OCR 单词位置、行距、缩进和标点推测段落，再把整理后的英文送去翻译。翻译菜单、表格或诗歌时，可以关闭此选项保留 OCR 原始分行。浮窗仍会根据宽度自动折行。

自动合并仅对英文启用，其他语言保留 OCR 分行。多栏、标题、列表和跨行连字符可能被误判，建议每次只框一栏。不同缩放比例的多显示器上界面可能模糊，受保护的窗口可能无法截图。

## 隐私与密钥

- 截图只在内存中处理，应用不保存截图或翻译历史。设置密钥后，每次框选识别成功都会把识别文字发送到 Google，请避免框选敏感内容。
- 配置在 `%LOCALAPPDATA%\SnapTrans\settings.json`。API Key 通过 Windows DPAPI 按当前用户加密，同账户运行的程序仍可能解密。清空密钥并保存即可移除。
- 卸载时退出托盘并删除 EXE。如需一并清除设置，删除上述配置文件。反馈问题时不要上传密钥、配置文件或含有隐私的截图。

## 常见问题

| 现象 | 处理方法 |
| --- | --- |
| 快捷键没有反应 | 先关闭设置窗口，确认托盘图标仍在。若组合键被占用，换一个再保存。 |
| 无法识别文字 | 检查所选语言和 Windows 对应的 OCR 组件，放大文字后重新框选。 |
| 连接失败或超时 | 检查网络能否访问 `translation.googleapis.com`，并在设置里测试连接。 |
| HTTP 403 / 429 | 403 请检查 API 授权、密钥限制、结算和配额。429 请稍后重试或检查请求频率。 |

## 项目结构

| 目录 | 内容 |
| --- | --- |
| [src/App](src/App) | 程序入口、系统托盘、快捷键和本地配置 |
| [src/Capture](src/Capture) | 桌面截图、框选与局部重绘 |
| [src/Ocr](src/Ocr) | Windows 识别器、文字行和英文段落重建 |
| [src/Translation](src/Translation) | Google 翻译请求与响应解析 |
| [src/UI](src/UI) | 设置、字体和译文浮窗 |
| [tests](tests) | 离线回归测试 |
| [scripts](scripts) | 构建辅助脚本 |
| [docs](docs) | [OCR 与语言支持](docs/ocr.md)、界面截图 |

## 从源码构建

在 Windows x64 的 PowerShell 中进入仓库根目录。构建脚本使用 .NET Framework 4.x 的 C# 编译器及 Windows Runtime 元数据，无需额外 NuGet 包。先从托盘退出正在运行的同路径程序。

~~~powershell
.\build.ps1
.\test.ps1
~~~

产物为 `bin\SnapTrans.exe`。离线测试使用合成图片和虚构密钥，覆盖 Windows OCR、段落重建、选区绘制、快捷键、浮窗、字体及 DPAPI 加解密。测试不会使用个人设置或调用翻译服务，需要已加载用户配置的交互式 Windows 会话、英文 OCR 和可用的 `Shift + F9`。

## 许可证

[MIT](LICENSE) © 2026 au12321ua
