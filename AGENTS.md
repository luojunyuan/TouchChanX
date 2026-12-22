## Architecture & Tech Stack
- **Framework**: .NET (WPF)
- **Pattern**: Reactive MVVM powered by **R3** (Cysharp's modern Reactive Extensions for .NET).

### Coding Styles
- View / ViewModel Separation.
- Use .NET 11 new features like `Union` whenever you can.
- Replace all control event subscriptions (+=) with R3 observables by wrapping them in an Event() helper method.
- Use CsWin32 instead of manual P/Invoke unless necessary.
- Replace imperative logic with reactive patterns wherever appropriate, leveraging R3 to its fullest potential.