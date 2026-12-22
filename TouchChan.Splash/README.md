# TouchChan.Splash

通过 GDI+ 将透明图片绘制到 Win32 分层窗口。窗口置顶、允许点击穿透，显示时保留当前窗口的焦点。

```csharp
using TouchChan.Splash;

using var splash = SplashScreen.Create(imageStream, SynchronizationContext.Current);
splash.Show();
await StartGameAsync();
```

传入 UI 同步上下文时，窗口在该线程创建和释放。省略上下文时，启动画面使用独立线程。每次启动创建一个实例，使用 `using` 确保离开作用域时关闭窗口。

可选参数 `referenceWindow` 指定参考窗口的 HWND，默认使用主显示器。图像在对应显示器的工作区居中，按 96 × 96 DIP 缩放。可选参数 `title` 用于本地化窗口标题。

项目沿用 TouchChanX 的启动画面实现，使用 CsWin32 生成 Win32 调用，`System.Drawing.Common` 由 .NET Desktop Runtime 提供。
