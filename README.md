# 声轨工坊 · Stem Studio

![声轨工坊 App 封面](assets/cover.png)

> 本地、离线的人声与伴奏分离工具：导入视频或音频，导出标准 WAV 音轨，再用内置 AI 分离人声和伴奏。音频不会上传，全程在本机处理。

**在线下载页：** <https://xcxi.github.io/stem-studio/>

## 下载

| 版本 | 文件 | 说明 |
| --- | --- | --- |
| **Windows 高性能 GPU 版（推荐）** | [StemStudio-Windows-x64.exe](https://github.com/XCxi/stem-studio/releases/latest/download/StemStudio-Windows-x64.exe) | 单文件 exe，内置网页；使用 Microsoft Edge 的独立应用窗口启动，并强制使用高性能 GPU |
| **单文件网页版** | [StemStudio-Web.html](https://github.com/XCxi/stem-studio/releases/latest/download/StemStudio-Web.html) | 双击用较新的 Edge / Chrome 打开；完全离线；双显卡环境可能无法切换独显 |

也可以在 [Releases](https://github.com/XCxi/stem-studio/releases/latest) 查看所有版本和更新记录。

> 内置模型后 HTML 和 exe 都超过 240 MB，超过 GitHub 普通仓库单文件 100 MB 的限制，因此这两个文件通过 Release 附件发布。

## 双显卡与高性能 GPU

浏览器最终使用哪张显卡由浏览器和系统决定。网页版虽然可以在设置里选择“高性能 / 自动 / 低功耗”，但在不少双显卡笔记本上，即使请求高性能，WebGPU 仍会落到集成显卡。

**Windows 高性能 GPU 版**通过 Edge 启动参数强制使用高性能显卡，并在独立的应用窗口中运行。实测在 NVIDIA + Intel 双显卡的电脑上，WebGPU 适配器会切到 NVIDIA 独立显卡。

网页版首页和设置中都加入了这条提示；如果网页版仍然使用集成显卡，请下载桌面版。

## 功能

- 3 个内置 UVR MDX-Net 模型：
  - **Kim Vocal 2**：均衡型，适合大多数歌曲
  - **UVR-MDXNET KARA 2**：卡拉 OK，伴奏保留和声，只移除主唱
  - **UVR-MDX-NET Voc FT**：强去人声，适合制作纯伴奏
- 支持 WebGPU 与 WASM CPU 计算，并可在设置中选择 GPU 偏好
- 界面支持中文 / English，可在右上角切换，语言选择会自动保存
- 支持导入 MP3、WAV、M4A/AAC、FLAC、OGG/Opus、MP4、MOV、WEBM 等含音轨文件
- 大于 512 MB 的音频或视频会使用流式读取，仅提取音轨，不一次性把整个文件载入内存
- 导入后可下载原始 WAV 音轨，以及分离后的人声与伴奏 WAV
- 本地处理，不上传文件，不需要联网

## Windows 桌面版说明

- 单文件 exe，内置页面，不需要另外下载 HTML
- 需要 Windows 10/11 和 Microsoft Edge
- 使用独立的 Edge 应用配置和窗口，不修改日常 Edge 的显卡设置
- 首次启动会在 `%LOCALAPPDATA%\StemStudio` 准备页面缓存，之后直接进入
- 桌面版会强制使用高性能 GPU，并隐藏“下载软件版”的提示
- exe 未签名，首次运行时 Windows 可能提示“未知发布者”；请确认文件来自本仓库的 Releases 后再运行

## 网页版说明

- 建议使用较新的 Microsoft Edge 或 Chrome
- HTML 内置全部模型和运行时，可完全离线使用
- 首次打开 240 MB 左右的页面需要一点时间
- 大视频的流式音轨提取依赖 WebCodecs
- 双显卡用户如发现没有使用高性能显卡，请改用 Windows 桌面版

## 第三方开源组件

页面中的“开源声明”包含完整许可文本和上游链接，主要包括：

- UVR MDX-Net 模型（MIT）
- web-audio-separation 0.3.1（MIT）
- ONNX Runtime Web 1.29.0（MIT）
- Mediabunny 1.66.8（MPL-2.0）
- PFFFT（BSD-like）

页面定制部分与 Windows 启动器 © 2026 云汐予；第三方组件版权归各自作者，并遵循各自的许可。

## 应用图标

应用图标用于 Windows exe、网页 favicon 和下载页：

- [1024×1024 PNG](assets/icon-1024.png)
- [512×512 PNG](assets/icon.png)
- [Windows ICO](assets/icon.ico)

---

制作：云汐予
