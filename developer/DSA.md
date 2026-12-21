# Data Structures and Algorithms: TVLauncher

This file uses code from branch `feature/tv-home-v1.4` of this repository.
The generator scanned the code and found the examples below. Each example shows where, when, why, how, a test, the impact, and the pros and cons.
All text uses ASD-STE100 Simplified Technical English.

Code files scanned: 9. Languages: .cs (9).

## Summary

| Item | Found | Main file |
|------|-------|-----------|
| List<T> (dynamic array) | 14 | `src/HomeSettingsActivity.cs` |
| Dictionary<TKey,TValue> (hash map) | 10 | `src/AmbientView.cs` |
| HashSet<T> (unique set) | 8 | `src/MainActivity.cs` |
| Array (fixed size) | 39 | `src/AmbientView.cs` |
| Sorting (Sort / OrderBy) | 2 | `src/MainActivity.cs` |
| LINQ queries | 11 | `src/Display.cs` |
| Random / shuffle | 4 | `src/AmbientView.cs` |

## Found in this repository

### List<T> (dynamic array)

Found **14** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/HomeSettingsActivity.cs` | 33 | `HomeSettingsActivity` | `Run` |
| `src/MainActivity.cs` | 53 | `MainActivity` | `Run` |
| `src/Weather.cs` | 113 | `WeatherService` | `Parse` |

**Example from this repo**

```csharp
FrameLayout _preview = null!;
TextView _about2 = null!;
AmbientView? _previewAmbient;
readonly List<Tile> _previewTiles = new();
readonly Handler _handler = new(Looper.MainLooper!);
int _demo;
readonly List<Pill> _pills = new();
readonly List<SettingRow> _rows = new();
```

**When:** Use it for an ordered list that you read by index or loop over.

**Why:** Add at the end is O(1). Read by index is O(1).

**How:**

1. Set the capacity if you know the count: `new List<T>(count)`.
2. Use `Add` to append.
3. Do not call `Contains` or `Remove` in a loop on large lists.

**Use case in this repo:** `HomeSettingsActivity.Run` in `src/HomeSettingsActivity.cs` uses this. The list keeps items in order for display or processing.

**Test example**

```csharp
[Fact]
public void Run_AddItems_KeepsOrder()
{
    // Arrange: create HomeSettingsActivity with test data. Adapt the arguments.
    var sut = new HomeSettingsActivity(/* test dependencies */);

    // Act
    var result = sut.Run(/* input */);

    // Assert: the items come back in the same order.
    Assert.NotNull(result);
}
```

**Impact:** Find is O(n). A `Contains` call inside a loop gives O(n²).

| Pros | Cons |
|------|------|
| Simple and fast for index access | Slow search by value |
| Low memory overhead | Insert or remove in the middle is O(n) |

### Dictionary<TKey,TValue> (hash map)

Found **10** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/AmbientView.cs` | 36 | `AmbientView` | `Run` |
| `src/MainActivity.cs` | 55 | `MainActivity` | `Run` |
| `src/TvTheme.cs` | 121 | `Look` | `Run` |

**Example from this repo**

```csharp
readonly Paint _p = new(PaintFlags.AntiAlias | PaintFlags.Dither);
readonly Paint _pts = new(PaintFlags.AntiAlias);
readonly Paint _fill = new(PaintFlags.Dither);
readonly Dictionary<int, Shader> _cache = new();
readonly float[][] _starPts = new float[Groups][];
readonly float[] _starSize = new float[Groups], _starSpeed = new float[Groups], _starPhase = new float[Groups];
readonly float[][] _dustBase = new float[Groups][];    // x, y (0..1), speed, phase
readonly float[][] _dustPts = new float[Groups][];
```

**When:** Use it when you find items by a key many times.

**Why:** Find, add, and remove by key are O(1) on average.

**How:**

1. Select a key type with a good hash (string, int, Guid).
2. Use `TryGetValue`. Do not call `ContainsKey` and then the indexer.
3. Set the capacity for large data.

**Use case in this repo:** `AmbientView.Run` in `src/AmbientView.cs` uses this. The class finds a value by its key without a loop.

**Test example**

```csharp
[Fact]
public void Run_KnownKey_ReturnsValue()
{
    // Arrange: create AmbientView with test data. Adapt the arguments.
    var sut = new AmbientView(/* test dependencies */);

    // Act
    var result = sut.Run(/* input */);

    // Assert: a known key returns its value and an unknown key returns null/false.
    Assert.NotNull(result);
}
```

**Impact:** Changes an O(n) search to O(1). Uses more memory than a list.

| Pros | Cons |
|------|------|
| O(1) lookup | No order |
| Clear key-based code | Not thread-safe |

### HashSet<T> (unique set)

Found **8** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/MainActivity.cs` | 73 | `MainActivity` | `Run` |

**Example from this repo**

```csharp
bool _firstBuild = true;

/// <summary>Apps shown on a fresh Home; every other app starts hidden and can be shown from the + tile.</summary>
static readonly HashSet<string> DefaultShownApps = new()
{
    "com.google.android.youtube.tv", "in.startv.hotstar", "com.companyname.zqvideoplayer", LiveTv,
    "com.rtk.mediabrowser", "com.alphainventor.filemanager", "com.android.vending",
};
```

**When:** Use it to keep unique values or to check 'is this value present?' fast.

**Why:** Contains is O(1).

**How:**

1. Add items with `Add`. It returns false for a duplicate.
2. Use `Contains` for checks.
3. Use `UnionWith`/`IntersectWith` for set math.

**Use case in this repo:** `MainActivity.Run` in `src/MainActivity.cs` uses this. The class removes duplicates or checks membership fast.

**Test example**

```csharp
[Fact]
public void Run_DuplicateValue_IsIgnored()
{
    // Arrange: create MainActivity with test data. Adapt the arguments.
    var sut = new MainActivity(/* test dependencies */);

    // Act
    var result = sut.Run(/* input */);

    // Assert: a duplicate is not added twice.
    Assert.NotNull(result);
}
```

**Impact:** Removes O(n) `List.Contains` calls.

| Pros | Cons |
|------|------|
| O(1) membership | No order |
| Stops duplicates | No index access |

### Array (fixed size)

Found **39** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/AmbientView.cs` | 37 | `AmbientView` | `Run` |
| `src/Clock.cs` | 12 | `ClockPrefs` | `Run` |
| `src/HomeSettingsActivity.cs` | 25 | `HomeSettingsActivity` | `Run` |

**Example from this repo**

```csharp
readonly Paint _pts = new(PaintFlags.AntiAlias);
readonly Paint _fill = new(PaintFlags.Dither);
readonly Dictionary<int, Shader> _cache = new();
readonly float[][] _starPts = new float[Groups][];
readonly float[] _starSize = new float[Groups], _starSpeed = new float[Groups], _starPhase = new float[Groups];
readonly float[][] _dustBase = new float[Groups][];    // x, y (0..1), speed, phase
readonly float[][] _dustPts = new float[Groups][];
readonly float[][] _rainBase = new float[RainGroups][]; // x, y phase, speed, length
```

**When:** Use an array when the size does not change.

**Why:** Arrays are the fastest and smallest collection.

**How:**

1. Create it with the final size.
2. Use `Array.Sort` and `Array.BinarySearch` on it.
3. Use `Span<T>` to work on slices.

**Use case in this repo:** `AmbientView.Run` in `src/AmbientView.cs` uses this. The class keeps a fixed set of values (grid, board, buffer).

**Test example**

```csharp
[Fact]
public void Run_Index_ReturnsStoredValue()
{
    // Arrange: create AmbientView with test data. Adapt the arguments.
    var sut = new AmbientView(/* test dependencies */);

    // Act
    var result = sut.Run(/* input */);

    // Assert: the value at an index is the value that was stored.
    Assert.NotNull(result);
}
```

**Impact:** O(1) index access. No resize cost.

| Pros | Cons |
|------|------|
| Fast | Fixed size |
| Low memory |  |

### Sorting (Sort / OrderBy)

Found **2** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/MainActivity.cs` | 690 | `MainActivity` | `DispatchKeyEvent` |
| `src/Widgets.cs` | 44 | `Ui` | `Run` |

**Example from this repo**

```csharp
    foreach (var p in (Store.GetString("order_" + row.Id, "") ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries))
        rank.TryAdd(p, rank.Count);
    result[row.Id] = result[row.Id]
        .OrderBy(a => rank.TryGetValue(a.Package, out var r) ? r : 10000)
        .ThenBy(a => { int i = Array.IndexOf(row.DefaultOrder, a.Package); return i < 0 ? 100 : i; })
        .ThenBy(a => a.Label.StartsWith("HDMI", StringComparison.OrdinalIgnoreCase) ? 0 : a.Label == "AV" ? 1 : 2)
        .ThenBy(a => a.Label, StringComparer.CurrentCultureIgnoreCase).ToList();
}
```

**When:** Use it to put data in order for display or for binary search.

**Why:** Built-in sort is O(n log n).

**How:**

1. Use `OrderBy` for a new sorted sequence.
2. Use `List.Sort` to sort in place.
3. Sort once. Do not sort inside a loop.

**Use case in this repo:** `MainActivity.DispatchKeyEvent` in `src/MainActivity.cs` uses this. The class shows items in order.

**Test example**

```csharp
[Fact]
public void DispatchKeyEvent_Sort_ReturnsAscendingOrder()
{
    // Arrange: create MainActivity with test data. Adapt the arguments.
    var sut = new MainActivity(/* test dependencies */);

    // Act
    var result = sut.DispatchKeyEvent(/* input */);

    // Assert: each item is less than or equal to the next item.
    Assert.NotNull(result);
}
```

**Impact:** O(n log n).

| Pros | Cons |
|------|------|
| Simple | Extra cost if repeated |
| Stable with OrderBy |  |

### LINQ queries

Found **11** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/Display.cs` | 67 | `Resolution` | `Apply` |
| `src/MainActivity.cs` | 192 | `MainActivity` | `OnNewIntent` |

**Example from this repo**

```csharp
if (modes.Length > 0)
{
    var want = Steps[step];
    var m = modes.FirstOrDefault(x => x.PhysicalHeight <= want.H * 1.05) ?? modes[^1];
    var lp = a.Window!.Attributes!;
    lp.PreferredDisplayModeId = m.ModeId;
    a.Window.Attributes = lp;
}
```

**When:** Use LINQ for clear filter, map, and group code.

**Why:** It is short and easy to read.

**How:**

1. Use `Any()` instead of `Count() > 0`.
2. Call `ToList()` once if you read the result many times.
3. Avoid LINQ in very hot loops.

**Use case in this repo:** `Resolution.Apply` in `src/Display.cs` uses this. The class filters and maps data.

**Test example**

```csharp
[Fact]
public void Apply_Filter_ReturnsMatchingItems()
{
    // Arrange: prepare the input. Adapt the arguments.

    // Act
    var result = Resolution.Apply(/* input */);

    // Assert: only matching items are returned.
    Assert.NotNull(result);
}
```

**Impact:** Each pass is O(n). Repeated enumeration costs more.

| Pros | Cons |
|------|------|
| Readable | Hidden allocations |
| Composable | Deferred execution can repeat work |

### Random / shuffle

Found **4** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/AmbientView.cs` | 60 | `AmbientView` | `AmbientView` |
| `src/Widgets.cs` | 351 | `Pill` | `Run` |

**Example from this repo**

```csharp
_theme = theme; _wallpaper = wallpaper; _motion = motion;
_d = c.Resources!.DisplayMetrics!.Density;
_pts.StrokeCap = Paint.Cap.Round;
var r = new Random(11);
for (int g = 0; g < Groups; g++)
{
    _starSize[g] = (1.2f + g * 0.9f) * _d;
    _starSpeed[g] = 0.6f + g * 0.45f;
```

**When:** Use random numbers for games, sampling, and shuffles.

**Why:** It gives variety.

**How:**

1. Use `Random.Shared` for games.
2. Use `RandomNumberGenerator` for tokens and keys.
3. Use Fisher–Yates for shuffle.

**Use case in this repo:** `AmbientView.AmbientView` in `src/AmbientView.cs` uses this. The class makes random choices.

**Test example**

```csharp
[Fact]
public void AmbientView_Shuffle_KeepsAllItems()
{
    // Arrange: create AmbientView with test data. Adapt the arguments.
    var sut = new AmbientView(/* test dependencies */);

    // Act
    var result = sut.AmbientView(/* input */);

    // Assert: the shuffled list has the same items.
    Assert.NotNull(result);
}
```

**Impact:** O(1) per number.

| Pros | Cons |
|------|------|
| Simple | `Random` is not secure |

## Not used yet in this repository

| Item | Consider it when |
|------|------------------|
| Queue<T> (first in, first out) | Use it to process items in arrival order, or for breadth-first search. |
| Stack<T> (last in, first out) | Use it for undo, back navigation, or depth-first search. |
| PriorityQueue<T,P> (heap) | Use it when you always need the smallest (or highest priority) item next. |
| Concurrent collections / Channel<T> | Use them when many threads read and write the same collection. |
| Sorted collections | Use them when you need items in key order all the time. |
| Span<T> / Memory<T> / stackalloc | Use them in hot paths to read slices without copies. |
| StringBuilder | Use it when you join many strings in a loop. |
| Binary search | Use it to find a value in sorted data. |
| Cache (memoization) | Use a cache when the same result is asked for many times. |
| Hashing (SHA-256 etc.) | Use a hash to check integrity or to make a fixed-size key. |
| Map / Set (JavaScript) | Use Map/Set for keyed or unique data. |
| Array methods (JavaScript) | Use array methods to transform lists. |
| dict / set / deque (Python) | Use dict/set for O(1) lookups, deque for queues, heapq for priority. |

---

## Reference (general rules)

The rules below apply to all repositories.


This file helps you select the correct data structure and algorithm.
Big-O gives the time cost as the data size (n) increases.

### Select a data structure

| Need | .NET type | Find | Add | Remove |
|------|-----------|------|-----|--------|
| Ordered list, index access | `List<T>` | O(n) | O(1)* | O(n) |
| Fast find by key | `Dictionary<TKey,TValue>` | O(1) | O(1) | O(1) |
| Unique values | `HashSet<T>` | O(1) | O(1) | O(1) |
| Sorted by key | `SortedDictionary<TKey,TValue>` | O(log n) | O(log n) | O(log n) |
| First in, first out | `Queue<T>` | - | O(1) | O(1) |
| Last in, first out | `Stack<T>` | - | O(1) | O(1) |
| Smallest item first | `PriorityQueue<T,TPriority>` | O(1) peek | O(log n) | O(log n) |
| Many threads | `ConcurrentDictionary`, `Channel<T>` | O(1) | O(1) | O(1) |
| Data that does not change | `FrozenDictionary`, `ImmutableArray<T>` | O(1) | - | - |

*Amortized.

### Rules

1. Use `Dictionary` or `HashSet` when you search by key in a loop.
2. Do not call `List.Contains()` inside a loop on large data. This gives O(n²).
3. Set the capacity when you know the size: `new List<T>(count)`.
4. Use `Span<T>` and `Memory<T>` to process slices without copies.
5. Use `StringBuilder` to join many strings in a loop.

### Common algorithms

| Problem | Algorithm | Cost |
|---------|-----------|------|
| Sort | `Array.Sort` / `List.Sort` (introsort) | O(n log n) |
| Search in sorted data | Binary search (`Array.BinarySearch`) | O(log n) |
| Shortest path, no weights | Breadth-first search | O(V + E) |
| Shortest path, weights | Dijkstra with `PriorityQueue` | O((V + E) log V) |
| Dependency order | Topological sort | O(V + E) |
| Repeated sub-problems | Dynamic programming with a cache | depends |
| Range sums | Prefix sum array | O(1) per query |
| Window over a sequence | Sliding window, two pointers | O(n) |

### Database rules

1. Add an index for each column in a frequent `WHERE` or `JOIN`.
2. Do not run a query inside a loop (N+1 problem).
3. Use paging for large lists.
4. Select only the columns that you need.

### Checklist

1. You know the Big-O cost of each loop on large data.
2. Lookups by key use a hash-based type.
3. Queries use indexes and paging.

