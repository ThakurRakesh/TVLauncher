# Coding Standards: TVLauncher

This file uses code from branch `feature/tv-home-v1.4` of this repository.
The generator scanned the code and found the examples below. Each example shows where, when, why, how, a test, the impact, and the pros and cons.
All text uses ASD-STE100 Simplified Technical English.

Code files scanned: 9. Languages: .cs (9).

## Project settings

Projects with nullable reference types on: 1 of 1.

## Findings in this repository

| Check | Count | Example file |
|-------|-------|--------------|
| async void methods | 0 | - |
| Blocking on tasks (.Result / .Wait()) | 2 | `src/MainActivity.cs` |
| Empty catch blocks | 6 | `src/HomeSettingsActivity.cs` |
| Catch all exceptions | 12 | `src/Display.cs` |
| TODO / FIXME / HACK comments | 0 | - |
| Console.WriteLine in app code | 0 | - |
| Private fields without _ prefix | 0 | - |
| var (JavaScript) | 0 | - |

**Largest files**

| File | Lines |
|------|-------|
| `src/MainActivity.cs` | 931 |
| `src/AmbientView.cs` | 630 |
| `src/Widgets.cs` | 487 |
| `src/HomeSettingsActivity.cs` | 434 |
| `src/Weather.cs` | 346 |

### Blocking on tasks (.Result / .Wait())

Found 2 time(s).

| File | Line | Method |
|------|------|--------|
| `src/MainActivity.cs` | 436 | `OnBackPressed` |

**Example from this repo**

```csharp
    _weatherBusy = true;
    Task.Run(() => WeatherService.GetAsync(this, force)).ContinueWith(t =>
    {
        var w = t.IsCompletedSuccessfully ? t.Result : null;
        RunOnUiThread(() => { _weatherBusy = false; if (!IsFinishing) _weather?.Show(w); });
    });
}
```

**Rule:** Await the task.

**Why:** Blocking can deadlock the UI thread.

**How to fix:** Make the caller async and use `await`.

**Test example**

```csharp
[Fact]
public void OnBackPressed_DoesNotThrow()
{
    // Arrange: create MainActivity with test data. Adapt the arguments.
    var sut = new MainActivity(/* test dependencies */);

    // Act
    var result = sut.OnBackPressed(/* input */);

    // Assert: the method completes without an unhandled exception.
    Assert.NotNull(result);
}
```

**Impact:** Fewer crashes and clearer code.

| Pros of the fix | Cons of the fix |
|------|------|
| Safer, consistent code | Small refactor effort |

### Empty catch blocks

Found 6 time(s).

| File | Line | Method |
|------|------|--------|
| `src/HomeSettingsActivity.cs` | 260 | `w` |
| `src/MainActivity.cs` | 183 | `OnDestroy` |
| `src/ShareServer.cs` | 47 | `a` |

**Example from this repo**

```csharp
for (int i = 0; i < SamplePkgs.Length; i++)
{
    Drawable? icon = null;
    try { icon = pm.GetApplicationIcon(SamplePkgs[i]); } catch { }
    var e = new AppEntry(SampleNames[i], SamplePkgs[i], icon, false, null, Icon: icon);
    var tile = new Tile(this, Dp(w), Dp(h), e, 8, hero) { Focusable = false };
    ((LinearLayout.LayoutParams)tile.LayoutParameters!).MarginEnd = Dp(10);
    tile.Apply(t);
```

**Rule:** Log or handle each exception.

**Why:** Empty catch hides errors.

**How to fix:** Log the exception. Show a clear message.

**Test example**

```csharp
[Fact]
public void w_DoesNotThrow()
{
    // Arrange: create HomeSettingsActivity with test data. Adapt the arguments.
    var sut = new HomeSettingsActivity(/* test dependencies */);

    // Act
    var result = sut.w(/* input */);

    // Assert: the method completes without an unhandled exception.
    Assert.NotNull(result);
}
```

**Impact:** Fewer crashes and clearer code.

| Pros of the fix | Cons of the fix |
|------|------|
| Safer, consistent code | Small refactor effort |

### Catch all exceptions

Found 12 time(s).

| File | Line | Method |
|------|------|--------|
| `src/Display.cs` | 75 | `Apply` |
| `src/HomeSettingsActivity.cs` | 164 | `OnPause` |
| `src/MainActivity.cs` | 615 | `DispatchKeyEvent` |

**Example from this repo**

```csharp
            if (Look.Quality == 2 && a.WindowManager!.DefaultDisplay!.IsWideColorGamut)
                a.Window!.Class.GetMethod("setColorMode", Java.Lang.Integer.Type)!.Invoke(a.Window, Java.Lang.Integer.ValueOf(1));
        }
        catch (Exception ex) { Android.Util.Log.Warn("TvHome", "display mode: " + ex.Message); }
    }
}

/// <summary>
```

**Rule:** Catch only exceptions you can handle. Keep one global handler.

**Why:** Broad catches can hide real bugs.

**How to fix:** Catch a specific type, or rethrow after logging.

**Test example**

```csharp
[Fact]
public void Apply_DoesNotThrow()
{
    // Arrange: prepare the input. Adapt the arguments.

    // Act
    var result = Resolution.Apply(/* input */);

    // Assert: the method completes without an unhandled exception.
    Assert.NotNull(result);
}
```

**Impact:** Fewer crashes and clearer code.

| Pros of the fix | Cons of the fix |
|------|------|
| Safer, consistent code | Small refactor effort |

---

## Reference (general rules)

The rules below apply to all repositories.


These rules apply to all code in this repository.
C# rules come first. JavaScript and TypeScript rules follow.

### General rules

1. Keep the code simple. Do not write 1000 lines when 100 lines do the task.
2. Write one responsibility in one class.
3. Keep a method short. Try to keep it below 30 lines.
4. Give each name a clear meaning. Do not use abbreviations.
5. Do not repeat code. Move shared code into one method.
6. Use the standard library before you write new code.
7. Use in-house or free code before paid or restricted packages.

### C# naming

| Item | Style | Example |
|------|-------|---------|
| Class, record, struct | PascalCase | `InvoiceService` |
| Interface | `I` + PascalCase | `IInvoiceRepository` |
| Method | PascalCase verb | `CalculateTotal()` |
| Async method | ends with `Async` | `SaveAsync()` |
| Property | PascalCase | `CreatedOn` |
| Local variable, parameter | camelCase | `invoiceId` |
| Private field | `_` + camelCase | `_logger` |
| Constant | PascalCase | `MaxRetryCount` |

### C# rules

1. Turn on nullable reference types (`<Nullable>enable</Nullable>`).
2. Use `async` and `await` for all I/O. Do not use `.Result` or `.Wait()`.
3. Pass a `CancellationToken` to each async method that can take a long time.
4. Use dependency injection. Do not use `new` for services.
5. Use `record` for data that does not change.
6. Use `using` or `await using` for each `IDisposable` object.
7. Catch only the exceptions that you can handle.
8. Log each exception with structured logging. Do not log secrets.
9. Validate all input at the boundary (API, UI, file).
10. Write XML doc comments on public types and methods.

### Error handling

1. Do not let the app crash. Add a global exception handler.
2. Show a clear message to the user when an error occurs.
3. Return `ProblemDetails` from APIs for errors.
4. Use the Result pattern for expected failures. Use exceptions for unexpected failures.

### JavaScript and TypeScript

1. Use TypeScript with `strict` mode when possible.
2. Use `const` by default. Use `let` only when the value changes.
3. Do not use `var`.
4. Use `async` and `await`. Do not chain long `.then()` calls.
5. Use camelCase for variables and functions. Use PascalCase for components and classes.

### UI rules

1. Make each screen fit phones, tablets, desktops, and screens up to 8K.
2. Give each screen a Back button and a Home button.
3. Make the phone Back button go to the previous screen. It must not close the app.
4. Do not close a screen automatically.
5. Show the hand cursor on each clickable item.
6. Show a loader while a process runs. Remove the loader when the process stops.

### Tests

1. Write unit tests for business logic.
2. Write tests that start the app and check that it does not crash.
3. Name a test `Method_Condition_Result`. Example: `Save_EmptyName_ReturnsError`.
4. Use the Arrange, Act, Assert layout.

