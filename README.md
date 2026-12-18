# 人性化的截图

**[下载 Windows 便携版 ZIP](https://github.com/huangqianyi2517/humanized-screenshot/releases/latest/download/Humanized-Screenshot-Windows.zip)** · [发布页与 SHA-256 校验](https://github.com/huangqianyi2517/humanized-screenshot/releases/latest)

1. 下载后**全部解压**到一个文件夹。
2. 双击 **`Start-F1.cmd`**，无需安装，不会开机自启。
3. 按 **F1** 拖框，松手即复制并在原位贴图。

Windows 10/11 桌面，需 .NET Framework 4.x（推荐 4.8，通常系统已自带）。若 F1 已被占用，请在原程序中解除**这一条**快捷键，再重开本工具。便携包未做商业签名；可核对发布页的 SHA-256，或根据下文自行构建。


一个独立的 Windows 本地截图工具：**F1 框选后，原位置顶并自动复制；拖右上角的小手，能把原图作为 PNG 文件放进支持文件拖放的应用。** 不需要用完截图再去找文件。

## 怎么用

1. **F1 框选。** 松开鼠标，截图会原位置顶，并复制到系统剪贴板。原位指位置和大小与选区相同；只有多屏空隙等会挡住贴图的情况才调整预览。剪贴板仍保留原尺寸。
2. **拖小手传图。** 从右上角的浅色小手拖向支持 Windows 文件拖放的应用。只在接收方接受时关闭这一张贴图；拒收或按 Esc 取消，都保留。此工具不替你点击「发送」；接收应用如何处理文件，由它自己决定。
3. **移动或关闭。** 拖图片其他地方只移位，右键关闭。半透明的 1 像素深灰细边只用于辨认置顶预览，复制的图和拖出的 PNG 都不带描边或手形图标。

## 安装与运行

- 在 Windows 10/11 桌面使用，需要 .NET Framework 4.x（推荐 4.8）及其自带编译器。**不依赖 .NET SDK、第三方包或管理员权限。**
- 若要从源码构建，运行 `Build.cmd` 生成 `F1PinOffset.exe`，再双击 `Start-F1.cmd`。未设开机自启。
- 如果 F1 已被 ShareX 或其他程序占用，本工具不会强抢。可先在原程序中解除 F1 绑定，只释放这一条快捷键，不必修改其他键。
- **停用／卸载：**在系统托盘选择「退出并释放 F1」，再删除解压目录即可；如果需要恢复原来的 F1，用原程序重新绑定。这是独立实现，不是 ShareX 插件或改版，不替换 ShareX 文件。

## 本地与验证

复制使用 Windows 剪贴板；工具会标记本次内容无需进入 Windows 剪贴板历史或云同步，不修改全局剪贴板设置。拖出小手时才生成本地临时 PNG，供接收应用读取；保留至少 24 小时后，工具只按自身命名清理其专用临时目录。这一工具没有联网、上传或自动发送功能。

`Test-F1.cmd` 使用合成图自检：原位、负坐标、多屏、置顶、手柄和描边、PNG/DIB 一致性、Windows 原生文件拖放及接受／取消后的窗口状态。测试会短暂显示合成贴图窗口，不接管 F1、不改当前系统剪贴板，也不联系真实聊天。接收效果依各应用的拖放支持而定。

## English summary

A standalone, local Windows screenshot helper. Press **F1** to select a region, copy the image, and pin it at the exact capture position wherever possible. Drag the small top-right hand to hand off an unmodified PNG to an app that accepts standard Windows file drops. Only an accepted drop closes that pin. The border exists only on the preview; the tool does not send messages or upload files. Build with `Build.cmd`, launch with `Start-F1.cmd`, and run `Test-F1.cmd` for synthetic verification.