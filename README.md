# 人性化的截图

按 **F1** 框选，截图自动复制并原位贴在最上层；需要标注时，直接在贴图上画，不弹编辑窗口。

## 下载并使用

1. [下载最新版 Windows 便携 ZIP](https://github.com/Hqy2517/humanized-screenshot/releases/latest/download/Humanized-Screenshot-Windows.zip)，先解压。
2. 双击解压目录中的 **Start-F1.cmd**。不需要安装，程序不会开机自启。
3. 按 **F1** 框选：截图会自动复制到剪贴板，并同时出现在框选的位置。

适用于 Windows 10/11，需要 .NET Framework 4.x（建议 4.8 或系统自带的更新版本）。如果 F1 被 ShareX 或其他程序占用，只解除对方的 F1 绑定，再启动本工具。退出可在系统托盘选择「退出并释放 F1」；退出后即可删除解压目录，不影响原 ShareX 安装。

## 框选流畅度（v1.2.0）

每次 F1 冻结一次桌面。选区拖动复用预先绘好的暗色背景，只更新选区变化的像素带，不重复整屏蒙暗或缩放。松手后的复制、原位贴图和标注不变。

在解压目录运行 Benchmark.cmd 可使用人工生成的 1080p、1440p、4K 图案做对照测试，输出为每帧绘制用时而非端到端输入延迟。冷启动缓存开销单独报告。基准不读取屏幕或剪贴板。

## 在原图上标注

- 截图正下方是**居中、放大、无外框**的一排工具。图标之间透明。点**画笔、方框或箭头**，在当前贴图上直接标注。
- 点色点切换颜色，点笔宽圆点更换粗细。可用撤销和重做图标，也可按 **Ctrl+Z / Ctrl+Y**。
- 点**勾**或按 **Enter**，保存本次标注到贴图并自动复制。点**叉**或按 **Esc**，放弃本次标注，保留上一次结果。
- 截图靠近屏幕底边时，工具会优先摆到仍能看到的位置，不移动原图。正常截图保持框选的原始位置和像素大小；多个显示器不连续、截图会被截断时，预览才会适配屏幕，输出图片仍是原尺寸。

## 拖出与关闭

- 结束标注后，拖右上角**浅色小手**，把当前图片作为 PNG 放进接受 Windows 文件拖放的应用。
- 目标接受后只关闭当前贴图；目标拒绝或取消拖动则保留。工具不会替你发送消息，接收后的行为由目标应用决定。
- 不在标注时，拖图片其他区域只会移动贴图，右键可以关图。
- 细描边、工具栏和小手只显示在预览中，不会写入复制或拖出的原尺寸图片。拖出 PNG 时才在本机暂存文件，程序按期限清扫自己创建的临时文件。不联网、不自动上传。

## 源码、构建和验证

- 完整源码在 **Source/**（C# / WinForms，无需下载第三方依赖）。这是独立工具，不是 ShareX 补丁。
- 运行 **Build.cmd** 用系统 .NET Framework 的 C# 编译器生成 **F1PinOffset.exe**。
- 运行 **Test-F1.cmd** 可查看合成图的自检报告：定位、透明点击区、直接标注、撤销、取消、PNG/DIB 编码及文件拖放。测试不使用真实剪贴板或聊天。
- 对应二进制、SHA-256 以及历史版本见 [Releases](https://github.com/Hqy2517/humanized-screenshot/releases)。

## English

Portable Windows screenshot pinning with optional in-place annotation. Extract the ZIP, run **Start-F1.cmd**, and press **F1** to select, copy, and pin. The centered frameless toolbar lets you draw freehand, boxes, and arrows on the original-sized pin. Use the check mark to apply and copy or Escape to cancel. The top-right hand exports a PNG by standard Windows drag-and-drop; the tool never sends a message. Full source, build scripts, and synthetic tests are included in the repository.