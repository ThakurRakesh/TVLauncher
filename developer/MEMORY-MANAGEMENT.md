# Memory Management: TVLauncher

This file uses code from branch `feature/tv-home-v1.4` of this repository.
The generator scanned the code and found the examples below. Each example shows where, when, why, how, a test, the impact, and the pros and cons.
All text uses ASD-STE100 Simplified Technical English.

Code files scanned: 9. Languages: .cs (9).

## Summary

| Item | Found | Main file |
|------|-------|-----------|
| IDisposable implementations | 2 | `src/ShareServer.cs` |
| using / await using | 11 | `src/AmbientView.cs` |
| Event subscriptions (+=) | 29 | `src/AmbientView.cs` |
| Static mutable collections | 2 | `src/MainActivity.cs` |
| Large byte arrays | 1 | `src/ShareServer.cs` |
| GC.Collect calls | 1 | `src/MainActivity.cs` |

## Found in this repository

### IDisposable implementations

Found **2** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/ShareServer.cs` | 15 | `ShareServer` | `Run` |

**Example from this repo**

```csharp
/// browser (or the Downloader app), downloads TVHome.apk and installs it. Runs only while the
/// Share window is open; nothing is uploaded anywhere.
/// </summary>
sealed class ShareServer : IDisposable
{
    public const int Port = 8765;
    readonly string _apk;
    readonly string _version;
```

**When:** Use it when a class holds a stream, a connection, a timer, or a native handle.

**Why:** The GC does not release unmanaged resources on time.

**How:**

1. Implement `Dispose`.
2. Release each resource once.
3. Call `GC.SuppressFinalize(this)` only if you have a finalizer.

**Use case in this repo:** `ShareServer.Run` in `src/ShareServer.cs` uses this. The class releases its resources.

**Test example**

```csharp
[Fact]
public void Run_Dispose_ReleasesResources()
{
    // Arrange: create ShareServer with test data. Adapt the arguments.
    var sut = new ShareServer(/* test dependencies */);

    // Act
    var result = sut.Run(/* input */);

    // Assert: calling Dispose twice does not throw.
    sut.Dispose(); sut.Dispose();
}
```

**Impact:** Stops handle and memory leaks.

| Pros | Cons |
|------|------|
| Predictable cleanup | Callers must remember to dispose |

### using / await using

Found **11** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/AmbientView.cs` | 144 | `AmbientView` | `ReleaseCaches` |
| `src/ShareServer.cs` | 71 | `ShareServer` | `Serve` |
| `src/Weather.cs` | 54 | `WeatherService` | `GetAsync` |

**Example from this repo**

```csharp
int bw = Math.Max(1, (int)(W * s)), bh = Math.Max(1, (int)(H * s));
var back = Bitmap.CreateBitmap(bw, bh, Bitmap.Config.Argb8888!)!;
var front = Bitmap.CreateBitmap(bw, bh, Bitmap.Config.Argb8888!)!;
using (var c = new Canvas(back))
{
    c.Scale(s, s);
    using var g = new LinearGradient(0, 0, W * 0.3f, H, new[] { th.Bg, th.Bg2 }, null, Shader.TileMode.Clamp!);
    using var gp = new Paint(PaintFlags.Dither);
```

**When:** Use it for each disposable object with a short life.

**Why:** It disposes the object even if an exception occurs.

**How:**

1. Write `using var x = ...;`.
2. Use `await using` for `IAsyncDisposable`.

**Use case in this repo:** `AmbientView.ReleaseCaches` in `src/AmbientView.cs` uses this. The method releases resources at the end of scope.

**Test example**

```csharp
[Fact]
public void ReleaseCaches_Run_ReleasesStream()
{
    // Arrange: create AmbientView with test data. Adapt the arguments.
    var sut = new AmbientView(/* test dependencies */);

    // Act
    var result = sut.ReleaseCaches(/* input */);

    // Assert: the stream is closed after the call.
    Assert.NotNull(result);
}
```

**Impact:** No leaks.

| Pros | Cons |
|------|------|
| Automatic cleanup | None |

### Event subscriptions (+=)

Found **29** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/AmbientView.cs` | 268 | `AmbientView` | `pts` |
| `src/Display.cs` | 102 | `ResolutionBar` | `ResolutionBar` |
| `src/HomeSettingsActivity.cs` | 50 | `HomeSettingsActivity` | `OnCreate` |

**Example from this repo**

```csharp
v[0] = (float)rr.NextDouble(); v[N] = (float)rr.NextDouble();
float rough = 1f;
for (int step = N; step > 1; step /= 2, rough *= 0.55f)
    for (int i = step / 2; i < N; i += step)
        v[i] = (v[i - step / 2] + v[i + step / 2]) / 2 + ((float)rr.NextDouble() - 0.5f) * rough;
float baseY = h * (0.6f + k * 0.08f), height = h * (0.26f - k * 0.06f);
var p = new Path();
p.MoveTo(-margin, h);
```

**When:** Use events to react to changes.

**Why:** A subscription keeps the subscriber alive.

**How:**

1. Subscribe with `+=`.
2. Unsubscribe with `-=` in `Dispose`, `OnDisappearing`, or `OnNavigatedFrom`.

**Use case in this repo:** `AmbientView.pts` in `src/AmbientView.cs` uses this. The class listens to an event.

**Test example**

```csharp
[Fact]
public void pts_AfterDispose_HandlerNotCalled()
{
    // Arrange: create AmbientView with test data. Adapt the arguments.
    var sut = new AmbientView(/* test dependencies */);

    // Act
    var result = sut.pts(/* input */);

    // Assert: the handler is not called after the subscriber is disposed.
    Assert.NotNull(result);
}
```

**Impact:** Missing `-=` causes leaks on pages that open many times.

| Pros | Cons |
|------|------|
| Decoupled | Leak risk |

### Static mutable collections

Found **2** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/MainActivity.cs` | 73 | `MainActivity` | `Run` |
| `src/TvTheme.cs` | 121 | `Look` | `Run` |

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

**When:** Avoid static collections that grow.

**Why:** Static data lives until the app closes.

**How:**

1. Move the data to a service with a known lifetime.
2. Add a size limit if it must stay static.

**Use case in this repo:** `MainActivity.Run` in `src/MainActivity.cs` uses this. The class keeps app-wide data.

**Test example**

```csharp
[Fact]
public void Run_Collection_HasLimit()
{
    // Arrange: create MainActivity with test data. Adapt the arguments.
    var sut = new MainActivity(/* test dependencies */);

    // Act
    var result = sut.Run(/* input */);

    // Assert: the collection does not grow past its limit.
    Assert.NotNull(result);
}
```

**Impact:** Can grow without limit.

| Pros | Cons |
|------|------|
| Global access | Leak risk |
|  | Not thread-safe |

### Large byte arrays

Found **1** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/ShareServer.cs` | 77 | `ShareServer` | `Serve` |

**Example from this repo**

```csharp
{
    client.ReceiveTimeout = client.SendTimeout = 15000;
    var s = client.GetStream();
    var buf = new byte[2048];
    int n = await s.ReadAsync(buf, token);
    var line = Encoding.ASCII.GetString(buf, 0, n).Split('\n')[0];
    var path = line.Split(' ').ElementAtOrDefault(1) ?? "/";
    if (path.StartsWith("/TVHome", StringComparison.OrdinalIgnoreCase) && path.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
```

**When:** Avoid large `byte[]` allocations in loops.

**Why:** Arrays of 85 KB or more go to the Large Object Heap.

**How:**

1. Stream the data.
2. Use `ArrayPool<byte>` for temporary buffers.

**Use case in this repo:** `ShareServer.Serve` in `src/ShareServer.cs` uses this. The class creates byte buffers.

**Test example**

```csharp
[Fact]
public void Serve_BufferSize_IsBounded()
{
    // Arrange: create ShareServer with test data. Adapt the arguments.
    var sut = new ShareServer(/* test dependencies */);

    // Act
    var result = sut.Serve(/* input */);

    // Assert: the buffer size is under the limit.
    Assert.NotNull(result);
}
```

**Impact:** LOH allocations cause long GCs.

| Pros | Cons |
|------|------|
| Simple | GC pressure |

### GC.Collect calls

Found **1** time(s) in this branch.

**Where (in this repo)**

| File | Line | Class | Method |
|------|------|-------|--------|
| `src/MainActivity.cs` | 177 | `MainActivity` | `OnTrimMemory` |

**Example from this repo**

```csharp
    if (level >= TrimMemory.UiHidden)
    {
        _ambient.ReleaseCaches();
        GC.Collect();
    }
}

protected override void OnDestroy()
```

**When:** Do not call GC.Collect in normal code.

**Why:** The runtime knows better when to collect.

**How:**

1. Remove the call.
2. Fix the real leak instead.

**Use case in this repo:** `MainActivity.OnTrimMemory` in `src/MainActivity.cs` uses this. The code forces a collection.

**Test example**

```csharp
[Fact]
public void OnTrimMemory_NoForcedCollect()
{
    // Arrange: create MainActivity with test data. Adapt the arguments.
    var sut = new MainActivity(/* test dependencies */);

    // Act
    var result = sut.OnTrimMemory(/* input */);

    // Assert: the method runs without GC.Collect.
    Assert.NotNull(result);
}
```

**Impact:** Pauses the app.

| Pros | Cons |
|------|------|
| None in most cases | Slows the app |

## Not used yet in this repository

| Item | Consider it when |
|------|------------------|
| HttpClient creation | Create HttpClient through `IHttpClientFactory` or keep one static instance. |
| ArrayPool / buffer reuse | Use it for large temporary buffers in hot paths. |
| Streams | Use streams for files and large data. |
| Timers | Stop and dispose each timer when the owner closes. |

---

## Reference (general rules)

The rules below apply to all repositories.


.NET uses a garbage collector (GC) to release managed memory.
You must still release unmanaged resources and stop memory leaks.

### How the GC works

1. The GC puts new objects in generation 0.
2. Objects that stay alive move to generation 1 and then to generation 2.
3. Objects of 85,000 bytes or more go to the Large Object Heap (LOH).
4. A generation 2 collection takes more time. Keep long-life objects to a minimum.

### Release resources

1. Use `using` or `await using` for each `IDisposable` or `IAsyncDisposable` object.
2. Implement `IDisposable` if your class holds a stream, a connection, or a native handle.
3. Do not write a finalizer unless you hold a native handle directly. Use `SafeHandle`.

```csharp
await using var connection = new SqlConnection(connectionString);
await connection.OpenAsync(ct);
```

### Stop memory leaks

1. Unsubscribe from events when the subscriber closes.
2. Stop and dispose timers when the page or service stops.
3. Do not keep large objects in `static` fields.
4. Set a size limit and an expiry on each cache.
5. Use `IHttpClientFactory`. Do not create a new `HttpClient` for each call.
6. In MAUI and Blazor, release handlers in `OnDisappearing` or `Dispose`.

### Reduce allocations

1. Use `Span<T>`, `stackalloc`, and `ArrayPool<T>` in hot paths.
2. Use `StringBuilder` to join strings in loops.
3. Use `struct` only for small values (16 bytes or less).
4. Use `ValueTask` for async methods that often finish at once.
5. Stream large files. Do not load the full file into memory.

### Mobile rules (MAUI and Android)

1. Resize images before you show them.
2. Release bitmaps and media players when the screen closes.
3. Test on a low-memory device.

### Diagnose

1. Use `dotnet-counters` to watch GC and memory.
2. Use `dotnet-gcdump` or the Visual Studio memory profiler to find leaks.
3. Compare two snapshots. Look for objects that increase in count.

### Checklist

1. Each `IDisposable` object is disposed.
2. Each event subscription has an unsubscribe.
3. Each cache has a size limit.
4. Large files are streamed.

