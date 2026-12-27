# OCR 与语言支持

SnapPin 在设置和托盘菜单里列出本机可用的非中文 OCR 语言。选中一种后，Windows 按该语言识别，Google 按对应源语言翻译。Google 翻译收到的是 OCR 输出的文字，目标语言为 `zh-CN`。如果识别时已经读错字符，翻译阶段无法查看截图来纠正它们。

## 查看本机的识别语言

在 Windows PowerShell 5.1 中运行以下只读命令，列出当前可用的识别器。

~~~powershell
[Windows.Media.Ocr.OcrEngine, Windows.Foundation, ContentType=WindowsRuntime]::AvailableRecognizerLanguages |
    Select-Object LanguageTag, DisplayName
~~~

系统支持的语言范围和当前安装的组件可能不同。可按[微软的说明](https://learn.microsoft.com/windows/powertoys/text-extractor#supported-languages)查询或安装 OCR 语言包。安装完成后重新打开托盘菜单，选择新语言。若已保存的语言失效，程序会优先寻找同语种的其他地区版本，然后尝试英语，最后使用列表首项。没有非中文识别器时，截图和贴图仍可使用。选择翻译后程序会提示安装识别组件，不会发送翻译请求。

## 从截图到译文

1. [OcrLanguage.cs](../src/Ocr/OcrLanguage.cs) 筛选本机识别器，并把地区标签转换为 Google 源语言代码，例如 `ja-JP` 对应 `ja`。[WindowsOcr.cs](../src/Ocr/WindowsOcr.cs) 在本机识别截图，将 Windows 的文字行和单词边界转换为按阅读顺序排列的 `TextLine`。
2. [Reader.cs](../src/Ocr/Reader.cs) 决定是否整理换行。启用该选项时，英文走 [Paragraphs.cs](../src/Ocr/Paragraphs.cs)，其他语言保留原始行，避免把英文空格和断词规则套用到日文等文本上。
3. [Google.cs](../src/Translation/Google.cs) 将整理后的文本、源语言和目标语言送往翻译接口，不传图片。

## 可选的开源方案

下面是后续扩展的候选项，当前版本没有打包这些组件。

- [Tesseract](https://github.com/tesseract-ocr/tesseract) 使用独立的[语言数据](https://tesseract-ocr.github.io/tessdoc/Data-Files-in-different-versions.html)，例如日文 `jpn`、韩文 `kor`。可以按需提供对应模型。
- [PaddleOCR](https://github.com/PaddlePaddle/PaddleOCR) 提供多语言检测和识别模型。可以评估通过 [RapidOCR](https://github.com/RapidAI/RapidOCR) 和 ONNX Runtime 在本地运行适用模型。

引入其他引擎时，应把模型和推理依赖的安装与主程序分开，保留轻量下载。新引擎需要返回文字、行位置和阅读顺序，并在实际截图上验证识别率、延迟和内存占用。语言覆盖、混排识别和自动判断语种是不同能力，需要分别测试。
