# Object-Oriented Programming: TVLauncher

This file uses code from branch `feature/tv-home-v1.4` of this repository.
The generator scanned the code and found the examples below. Each example shows where, when, why, how, a test, the impact, and the pros and cons.
All text uses ASD-STE100 Simplified Technical English.

Code files scanned: 9. Languages: .cs (9).

## Summary

| Item | Found | Main file |
|------|-------|-----------|
| Inheritance (base classes) | 12 | `src/AmbientView.cs` |
| Polymorphism (override) | 30 | `src/AmbientView.cs` |
| Sealed classes | 12 | `src/AmbientView.cs` |
| Records (immutable data) | 5 | `src/MainActivity.cs` |

## Found in this repository

### Inheritance (base classes)

Found **12** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/AmbientView.cs` | 17 | `AmbientView` | `Run` |
| `src/Clock.cs` | 65 | `AnalogClock` | `Run` |
| `src/Display.cs` | 83 | `ResolutionBar` | `Run` |

**Example from this repo**

```csharp
/// created once, and nothing is allocated per frame. Motion level decides the frame rate
/// (Off = still, Smooth = ~30 fps, Premium = 60 fps). Drawing stops while Home is hidden.
/// </summary>
public sealed class AmbientView : View
{
    const float FadeMs = 800f;
    const int Groups = 4, StarsPerGroup = 20, DustPerGroup = 12, RainGroups = 3, Drops = 30;
```

**When:** Use it only for a true 'is a' relation.

**Why:** Shared code lives in the base class.

**How:**

1. Keep the hierarchy to two levels or less.
2. Mark the class `sealed` if no class inherits from it.
3. Prefer composition when you are not sure.

**Use case in this repo:** `AmbientView.Run` in `src/AmbientView.cs` uses this. The class reuses its base class behavior.

**Test example**

```csharp
[Fact]
public void Run_BaseBehavior_Works()
{
    // Arrange: create AmbientView with test data. Adapt the arguments.
    var sut = new AmbientView(/* test dependencies */);

    // Act
    var result = sut.Run(/* input */);

    // Assert: the inherited behavior gives the expected result.
    Assert.NotNull(result);
}
```

**Impact:** Less repeated code. Tighter coupling.

| Pros | Cons |
|------|------|
| Code reuse | Fragile base class |
|  | Hard to change |

### Polymorphism (override)

Found **30** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/AmbientView.cs` | 188 | `AmbientView` | `OnSizeChanged` |
| `src/Clock.cs` | 98 | `AnalogClock` | `OnDraw` |
| `src/Display.cs` | 111 | `ResolutionBar` | `OnKeyDown` |

**Example from this repo**

```csharp
    c.DrawBitmap(b, null, _dst, _bmp);
}

protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
{
    base.OnSizeChanged(w, h, oldw, oldh);
    ReleaseCaches();
    var r = new Random(_seed);
```

**When:** Use it when each type must do a step its own way.

**Why:** One call works for all derived types.

**How:**

1. Declare `virtual` or `abstract` in the base.
2. Use `override` in the derived class.
3. Call the base only if you need its logic.

**Use case in this repo:** `AmbientView.OnSizeChanged` in `src/AmbientView.cs` uses this. The class changes base behavior.

**Test example**

```csharp
[Fact]
public void OnSizeChanged_Override_ReturnsDerivedResult()
{
    // Arrange: create AmbientView with test data. Adapt the arguments.
    var sut = new AmbientView(/* test dependencies */);

    // Act
    var result = sut.OnSizeChanged(/* input */);

    // Assert: the derived class result is returned.
    Assert.NotNull(result);
}
```

**Impact:** Removes `if/switch` on type.

| Pros | Cons |
|------|------|
| Extensible | Harder to follow the flow |

### Sealed classes

Found **12** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/AmbientView.cs` | 17 | `AmbientView` | `Run` |
| `src/Clock.cs` | 65 | `AnalogClock` | `Run` |
| `src/Display.cs` | 83 | `ResolutionBar` | `Run` |

**Example from this repo**

```csharp
/// created once, and nothing is allocated per frame. Motion level decides the frame rate
/// (Off = still, Smooth = ~30 fps, Premium = 60 fps). Drawing stops while Home is hidden.
/// </summary>
public sealed class AmbientView : View
{
    const float FadeMs = 800f;
    const int Groups = 4, StarsPerGroup = 20, DustPerGroup = 12, RainGroups = 3, Drops = 30;
```

**When:** Use it for each class that is not designed for inheritance.

**Why:** It stops misuse and lets the JIT optimize calls.

**How:**

1. Add `sealed` to the class.

**Use case in this repo:** `AmbientView.Run` in `src/AmbientView.cs` uses this. The class cannot be inherited.

**Test example**

```csharp
[Fact]
public void Run_Behavior_Works()
{
    // Arrange: create AmbientView with test data. Adapt the arguments.
    var sut = new AmbientView(/* test dependencies */);

    // Act
    var result = sut.Run(/* input */);

    // Assert: the behavior is correct.
    Assert.NotNull(result);
}
```

**Impact:** Slightly faster calls. Safer design.

| Pros | Cons |
|------|------|
| Clear intent | Cannot extend later without a change |
| Faster |  |

### Records (immutable data)

Found **5** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/MainActivity.cs` | 22 | `RowDef` | `Run` |
| `src/TvTheme.cs` | 15 | `TvTheme` | `TvTheme` |
| `src/Weather.cs` | 16 | `WeatherDay` | `Run` |

**Example from this repo**

```csharp
namespace RakeshTvLauncher;

/// <summary>One row on Home. Each row keeps its own saved order and hidden list.</summary>
sealed record RowDef(string Id, string Title, int W, int H, string[] DefaultOrder, string[] DefaultHidden);

[Activity(Label = "TV Home", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTask,
          StateNotNeeded = true, ClearTaskOnLaunch = true, ScreenOrientation = ScreenOrientation.Landscape,
          Theme = "@style/HomeTheme",
```

**When:** Use a record for data that does not change.

**Why:** Value equality and immutability come free.

**How:**

1. Declare `record Name(...)`.
2. Use `with` to make a changed copy.

**Use case in this repo:** `RowDef.Run` in `src/MainActivity.cs` uses this. The type carries data between layers.

**Test example**

```csharp
[Fact]
public void Run_SameValues_AreEqual()
{
    // Arrange: create RowDef with test data. Adapt the arguments.
    var sut = new RowDef(/* test dependencies */);

    // Act
    var result = sut.Run(/* input */);

    // Assert: two records with the same values are equal.
    Assert.Equal(result, result);
}
```

**Impact:** Fewer side effects.

| Pros | Cons |
|------|------|
| Value equality | Not for entities with identity |
| Short syntax |  |

## Not used yet in this repository

| Item | Consider it when |
|------|------------------|
| Encapsulation (private fields) | Use it for each field that holds state. |
| Abstraction (interfaces) | Use an interface for each service that has more than one implementation, or that you must fake in tests. |
| Abstract classes | Use it when derived classes share code and must fill in some steps. |
| Composition (constructor dependencies) | Use it to build a class from smaller services. |
| Classes (JavaScript/TypeScript) | Use classes for objects with state and behavior. |

---

## Reference (general rules)

The rules below apply to all repositories.


This file gives the four OOP principles and how to use them in this code.

### 1. Encapsulation

Encapsulation keeps data and the methods that change it in one class.
Other code changes the data only through these methods.

1. Make fields `private`.
2. Give public access only through methods or properties.
3. Validate the value in the method that changes it.

```csharp
public sealed class Wallet
{
    private decimal _balance;

    public decimal Balance => _balance;

    public void Deposit(decimal amount)
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
        _balance += amount;
    }
}
```

### 2. Abstraction

Abstraction shows what an object does. It hides how the object does it.

1. Define an interface for each external service.
2. Let the caller use the interface, not the concrete class.

```csharp
public interface IFileStore
{
    Task SaveAsync(string path, Stream data, CancellationToken ct);
}
```

### 3. Inheritance

Inheritance lets a class use the members of a base class.

1. Use inheritance only for a true "is a" relation.
2. Keep the hierarchy short. Use a maximum of two levels.
3. Use composition when you are not sure.
4. Mark a class `sealed` if no class must inherit from it.

### 4. Polymorphism

Polymorphism lets one call do different things for different types.

```csharp
public abstract class Shape { public abstract double Area(); }
public sealed class Circle(double r) : Shape { public override double Area() => Math.PI * r * r; }
public sealed class Square(double s) : Shape { public override double Area() => s * s; }
```

### Composition over inheritance

Composition puts one object inside another object.
It is easier to change and to test than inheritance.

```csharp
public sealed class ReportService(IFileStore store, IPdfWriter writer) { }
```

### Checklist

1. Each class has one clear responsibility.
2. Fields are private.
3. Callers use interfaces.
4. The inheritance hierarchy has a maximum of two levels.

