// Each project generates private CsWin32 bindings. Keep the product types separate from the test bindings.
extern alias product;
global using product::TouchChan;
global using product::TouchChan.Input;
global using product::TouchChan.Models;
global using product::TouchChan.Overlays;
global using product::TouchChan.Services;
global using product::TouchChan.ViewModels;
global using product::TouchChan.Views;
global using static product::TouchChan.Services.WindowsApi;
