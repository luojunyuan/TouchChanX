# TouchChan 触控酱

Windows 游戏启动器和触屏辅助工具。使用 .NET 11、WPF、Avaron 和 R3，跟随系统主题。启动时按 Windows 区域格式选择界面语言和字体。中文地区使用简体中文，日语地区使用日文，其他地区回退到英文。资源由 `Microsoft.CodeAnalysis.ResxSourceGenerator` 生成强类型访问器。

## 启动方式

双击 `TouchChan.exe` 打开游戏库。也可以把游戏程序或快捷方式拖到 `TouchChan.exe` 上，或在命令行传入一个路径，直接进入游戏。

```powershell
.\TouchChan.exe
.\TouchChan.exe "D:\Games\My Game\Game.exe"
.\TouchChan.exe ".\游戏快捷方式.lnk"
```

相对路径按调用时所在的目录解析。已在库中的游戏沿用自己的 DPI 和启动方式。直接启动时，显式传入的快捷方式会提供本次的参数和工作目录。未入库的游戏按默认选项临时运行。传参不会切换游戏库的选中项。

触控酱已经运行时，命令会交给已有实例处理。已有游戏窗口会被附加或切回前台。无参数再次启动可随时打开游戏库。仅通过参数启动时，游戏库保持隐藏，最后一个游戏退出后触控酱自动结束。

## 使用

- 在游戏库选择“添加游戏”，或拖入一个或多个 `.exe`、`.lnk` 文件。游戏卡片大小固定，窗口宽度变化时自动换行。悬停在卡片或底部游戏名上可查看完整路径。单击选中，双击或回车可执行右下角的主操作。“…”可以重命名或从游戏库移除，游戏文件保留在原处。
- 游戏库按所选游戏的完整程序路径查找窗口。未运行时点“启动游戏”。在其他地方启动的游戏可以点“附加游戏”接入小白点和游戏工具，无需重新启动。触控酱已跟随的游戏点“返回游戏”即可切回，最小化的窗口会自动还原。
- 底部悬浮卡片显示所选游戏的名称和上次运行日期。成功启动或附加时按游戏进程的启动时间记录，读取受限时使用接入时间。仅检测到窗口、启动失败或返回游戏都不会刷新记录。日期按本地时区和区域格式显示，游戏运行时优先显示“运行中”。
- 直接启动或通过第三方启动器启动时，触控酱图标会显示在当前显示器中央，游戏窗口就绪后自动消失。附加和返回游戏时跳过启动画面。
- 点击“启动游戏”右边的箭头，更改当前游戏的启动方式和高 DPI 兼容模式。DPI 选项默认勾选，启动时向子进程的 `__COMPAT_LAYER` 添加 `HighDpiAware`。改动从下次启动生效。第三方启动器是否把环境传给游戏取决于启动器自身。
- 第一次选择第三方启动器时，选一个可执行文件即可。默认参数为 `{GamePath}`，执行时自动替换成带引号的游戏路径。其他游戏仍各自选择直接启动或使用该启动器。齿轮打开设置，路径和参数由使用此启动器的游戏共享。高级选项提供参数编辑、预览和实际测试。有效修改自动保存，参数不完整时保留上一次可用的配置。直接启动快捷方式时保留其参数和工作目录。
- “游戏工具”中的轻触点击、触控手势和电量浮窗由所有游戏共用，可随时切换，立即生效。工具按钮用 Avaron `InfoBadge` 显示已启用的工具数。点工具说明或拖动 `ToggleSwitch` 均可切换。轻触点击为需要鼠标输入的游戏补发一次鼠标点击，游戏原生支持触摸时建议关闭。双指轻触模拟右键，三指轻触发送空格，双指上下滑动滚动。轻触和手势仅处理前台已附加游戏的客户区，跳过标题栏、边框、遮挡窗口和小白点。手势中途切换游戏会取消本次操作。
- 轻点小白点展开菜单。默认提供游戏、截图、设备、调低音量、调高音量和全屏。按住普通菜单项并滑到另一项，松手执行最后指向的操作。音量、亮度和移动可按住连续调整。中心箭头或右键逐级返回，点菜单外立即收起。菜单闲置 33 秒后自动收起。
- 拖动小白点可在客户区四边停靠。快速甩动会根据最近的轨迹选择方向。触点越过游戏边界时立即结束拖动，在穿出点吸回，手指移回来不会继续拖。闲置 4 秒后小白点逐渐变淡，触摸或鼠标移入时恢复。
- 右键小白点，或进入“设置 → 外观 → 自定义辅助触控”，可以锁定位置、减少动画、调节闲置时的不透明度、指定双击操作和编辑顶层菜单。默认关闭双击，轻点直接响应。启用双击后第一次轻点会等待 0.3 秒。点预览中的图标来更换操作，选择已在菜单上的操作会交换位置。用加减号增减到 1 至 8 个图标。只保留一项时轻点会直接执行该项。
- 在小白点中选择“游戏 → 锁定”，半透明遮罩会挡住游戏窗口和标题栏，游戏继续运行。点“冻结”暂停这个游戏进程的线程。点“解锁”恢复运行并保留遮罩。点“取消”、按 Esc 或关闭遮罩都会恢复游戏并返回小白点。冻结时从游戏库点“返回游戏”可找回遮罩。
- 冻结会暂停整个进程，包括它的其他窗口。请避开存档、联网对局等场景，冻结期间请勿强制结束触控酱。游戏权限不足时会显示冻结失败提示。
- 手势提示从游戏所在显示器顶部滑入。连续操作会更新同一条提示。电量浮窗开启后立即显示在屏幕右上角，下次启动触控酱时自动恢复。有前台游戏时使用该游戏所在的显示器，否则使用主窗口所在的显示器。浮窗显示充放电状态、电量、预估时间、最近 30 次有效读数的平均功率和剩余容量。放电时间优先使用系统估值，缺少估值时根据电量和功耗估算。充电时用待充容量和当前平均充电功率估算充满时间，实际速度可能随电量变化。缺少数据的项目显示“—”。
- 小圆点默认为圆形。在“设置 → 外观”中开启“旧样式小圆点”可切换到圆角方形。所有游戏共用这一设置，切换立即生效并自动保存。
- 同一用户会话中只运行一个实例，可以同时跟随多款游戏。每个可执行文件路径对应一个游戏窗口和一个独立的小白点。游戏启动中或运行时关闭主窗口会隐藏它。再次双击 `TouchChan.exe` 会将原主窗口带到前台，即使它已隐藏、最小化或被其他窗口遮住。最后一个游戏结束且游戏库隐藏时程序自动退出。
- 设置底部的“关于”卡片显示版本号。点开可查看开源项目、反馈方式和许可。点面包屑中的“设置”、标题栏返回按钮或按 Esc、Alt+← 可逐级返回，保留设置页的滚动位置和输入内容。
- 游戏库、工具开关、停靠位置和启动器配置保存在 `%LOCALAPPDATA%\TouchChan\settings.json`，可读取旧版游戏库中的全局启动方式。

## 开发和验证

Windows 11 和 .NET 11 SDK。解决方案按相对路径引用 `..\..\Avaron` 的控件源码，需包含 `InfoBadge` 和 `ToggleSwitch`。本次验证使用 Avaron `cb8e87a`。在本目录运行以下命令。

```powershell
dotnet build TouchChan.slnx -c Release
dotnet run --project TouchChan -c Release
dotnet run --project TouchChan.Tests -c Release
```

Avaron 源码在其他位置时，可按项目构建并指定 `dotnet build TouchChan\TouchChan.csproj -c Release -p:AvaronRoot=D:\src\Avaron`。

测试使用独立设置、命名管道和临时测试程序。无参数测试逻辑并回放 6,548 组 WpfTouch 数学样本、菜单坐标及 1,222 个 QuartzCore 动画采样。`--ui` 和 `--activity` 只对测试程序执行冻结，使用进程心跳验证暂停、恢复和多游戏隔离。`--visual` 离屏检查浅色布局、空状态和添加游戏，并测量预热后 UI 线程的图形属性更新耗时与分配量。这个数值不含输入、GPU 合成和游戏开销。`--reveal` 验证重复启动时的前台激活和窗口状态恢复。`--direct` 验证命令行直接启动、转发快捷方式和唤起游戏库。`--ui`、`--activity` 和 `--reveal` 需要交互式桌面，会启动测试窗口并模拟触摸，运行期间请保持测试窗口可见。设置 `TOUCHCHAN_TEST_MOUSE=1` 可额外验证鼠标点击穿透，此项会移动并恢复鼠标。可通过 `TOUCHCHAN_TEST_LANGUAGE` 指定界面测试语言，默认 `zh-CN`。

```powershell
dotnet run --project TouchChan.Tests -c Release -- --visual "$env:TEMP\TouchChan-Visual"
dotnet run --project TouchChan.Tests -c Release -- --reveal "$env:TEMP\TouchChan-Reveal"
dotnet run --project TouchChan.Tests -c Release -- --direct "$env:TEMP\TouchChan-Direct"
dotnet run --project TouchChan.Tests -c Release -- --activity "$env:TEMP\TouchChan-Activity"
dotnet run --project TouchChan.Tests -c Release -- --ui "$env:TEMP\TouchChan-UI"
```

## 结构与兼容范围

- [ControlEvents](TouchChan/Views/ControlEvents.cs) 通过 `Event()` 将 WPF 事件转成 R3 流。页面负责焦点、弹层、拖放和布局。[MainWindowViewModel](TouchChan/ViewModels/MainWindowViewModel.cs) 负责导航和启动决策，离开设置时断开当前编辑页的订阅。
- [SettingsAutosave](TouchChan/Services/SettingsAutosave.cs) 在最后一次修改后等待 350 毫秒再写入设置。隐藏或关闭游戏库时立即写入待保存的修改。[SingleInstance](TouchChan/Services/SingleInstance.cs) 使用当前用户的命名管道在同一会话内转发游戏路径或显示游戏库的请求。
- [TouchChan.Splash](TouchChan.Splash/README.md) 负责 GDI+ 启动画面。启动新游戏时才加载图标，在游戏窗口就绪、启动失败或取消时释放。
- [LaunchRequest](TouchChan/Models/LaunchRequest.cs) 用 .NET 11 联合类型区分启动游戏和查找已有窗口。附加或返回时只传游戏路径。启动时 [GameLauncher](TouchChan/Services/GameLauncher.cs) 按可执行文件路径查找窗口，最长等待约 30 秒。选择的程序应与实际展示游戏窗口的程序相符。
- [GamePath](TouchChan/Models/GamePath.cs) 用 `WindowsShortcutFactory` 读取快捷方式的目标、参数和工作目录。游戏库按目标程序的完整路径去重。
- 各项目在 `NativeMethods.txt` 中列出需要的 Windows API，由 CsWin32 生成声明。测试项目使用 `product` 别名引用应用和输入库，避免不同程序集生成的同名类型冲突。
- `GameWorkspace` 管理多个游戏会话、一次 Raw Input 注册和一个共享的显示器浮层。`GameSession` 为每款游戏管理小白点和锁定遮罩。小白点使用游戏 HWND 作为 owner，以 WinEvent 跟随客户区，空闲时用 `SetWindowRgn` 裁剪。主窗口由系统绘制 Mica。菜单展开时从前台游戏客户区的菜单矩形取一次 49 × 49 像素的样本，在工作线程模糊处理。菜单尺寸变化时会重新取样。图像只在内存中使用，收起时释放引用。无法读取时使用深色半透明底。
- `HudWindow` 是显示器级的置顶、穿透、不激活窗口。`BatteryMonitor` 仅在电池卡片可见时每秒采样一次。`GestureToast` 用 R3 的 `Switch` 在收到新手势时取消旧的隐藏计时。
- `TouchChan.Input` 使用 Raw Input 和 HID 触屏报告识别触点，交由游戏会话检查窗口归属。实体触屏需要支持对应的 HID 报告。普通窗口和无边框窗口适合使用浮层，独占全屏或拥有更高权限的游戏可能限制叠加显示和模拟输入。

### 修改小白点交互

| 需求 | 入口 |
| --- | --- |
| 调整菜单层级、图标和位置 | [TouchMenus](TouchChan/Models/TouchMenus.cs) 定义游戏命令与页面，[TouchMenu](TouchChan/Models/TouchMenu.cs) 统一布局和命中坐标，[MenuEditor](TouchChan/Views/MenuEditor.xaml) 复用游戏内图形 |
| 调整游戏锁定 | [LockWindow](TouchChan/Overlays/LockWindow.xaml.cs) 在冻结前解除窗口所有权，[GameSuspension](TouchChan/Services/GameSuspension.cs) 核对进程归属，按线程记录并释放每次挂起，部分失败时回滚 |
| 实现游戏命令 | [GameCommands](TouchChan/Services/GameCommands.cs) 只操作当前游戏窗口 |
| 调整拖拽、点击和松手行为 | [PointerEvents](TouchChan/Overlays/PointerEvents.cs) 合并鼠标和触摸事件，[AssistiveViewModel](TouchChan/ViewModels/AssistiveViewModel.cs) 决定状态转换 |
| 修改停靠规则 | [AssistiveLayout](TouchChan/Models/AssistiveLayout.cs) 使用客户区内的 DIP 坐标，[AssistiveWindow](TouchChan/Overlays/AssistiveWindow.cs) 负责转换为 Win32 裁剪区域 |
| 调整动画 | [AssistiveMotion](TouchChan/Models/AssistiveMotion.cs) 定义吸边、展开和翻页曲线。[AssistiveSurface](TouchChan/Overlays/Assistive/AssistiveSurface.cs) 仅在动画期间订阅合成帧。[PanelVisual](TouchChan/Overlays/Assistive/PanelVisual.cs) 复用各页图标、文字和阴影 |
| 修改双击、闲置和菜单连按 | [AssistiveViewModel.Timers](TouchChan/ViewModels/AssistiveViewModel.Timers.cs) 用 R3 管理双击等待、闲置淡出、菜单自动收起和连续调整 |

小白点依赖 WPF 触摸捕获。启用 `Switch.System.Windows.Input.Stylus.DisableStylusAndTouchSupport` 会关闭这条输入路径，即使同时启用 `EnablePointerSupport`。游戏区域的手势识别由单独的 [GameTouchInput](TouchChan/Services/GameTouchInput.cs) 接入。



### 辅助触控来源

本项目移植了 [AvaTouch 的 WpfTouch](https://github.com/luojunyuan/AvaTouch/tree/e1f347f620ead95bac195d0e70401d8c5fea7971/WpfTouch) 中的停靠算法、动效、绘制方法、部分图标蒙版和测试向量。参考实现采用 1024 × 768 的固定画布。触控酱按游戏客户区和当前 DPI 计算位置，默认小白点直径为 76 DIP，菜单最大为 390 DIP。静止状态的命中区按圆形或圆角方形裁剪，保留周围游戏按键的触控空间。游戏中的窗口不获取键盘焦点。

[图标蒙版](TouchChan/Images/Assistive) 与[验证数据](TouchChan.Tests/Fixtures) 的权利归各自权利人所有。上游 README 提醒对外分发前核对素材授权。
