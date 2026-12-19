# Godot Web: C# to external WebAssembly buffers

This small benchmark compares three ways of calling the **same** external
Wasm function from a Godot C# scene in a browser. No game assets, external
services, or special compiler for the numeric module are required.
This uses an **unofficial .NET Web port**, not an official Godot C# export.
See the [official Web export documentation](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_web.html).

## Run

Use Python 3.10+, a .NET SDK capable of targeting net9.0 (tested with
11.0.101), NuGet access and a WebGL 2 browser with Wasm threads. Download
`Godot_v4.7.2-stable_mono_web_export_macos_arm64.zip` from the
[unofficial ComplexRobot release](https://github.com/ComplexRobot/godot-dotnet-web-export/releases/tag/4.7.2-stable).
The builder checks the archive's SHA-256 and extracts only portable NuGet
packages and the Web release template. It also runs on Linux. It does not
install the editor or modify an installed SDK.

```sh
python3 build.py ~/Downloads/Godot_v4.7.2-stable_mono_web_export_macos_arm64.zip
python3 serve.py
```

Open http://127.0.0.1:18765/ and wait for **Verified**. Reload to repeat.
Do not open the HTML via `file://`: the server provides COOP and COEP for
cross-origin isolation. Stop it with Ctrl+C. `build/` is disposable; do not
commit it. Optional automated check: with Google Chrome installed and
`require("playwright")` available to Node, run `node check.cjs` in another
terminal while the server is running.

To test without modifying the generated JavaScript, append `--public-only`
to both the build and check commands. The Direct column will show a dash.
The HTML page supplies the two public methods in both builds.

## What the experiment measures

`index.html` loads `kernel.wasm` before starting Godot. The module has
its own one-page memory, which the kernel never grows. `kernel.wat` is the readable source; `kernel.hex`
holds its hand-encoded WebAssembly binary as hex so no WAT compiler is
required. To try a modified kernel, compile it with `wat2wasm kernel.wat
-o build/site/kernel.wasm` after building. The external function computes
`out[i] = 1.5 * in[i] + 0.25` for each double.

* **Base64**: C# encodes an array, calls JavaScript through the public
  `JavaScriptBridge` interface, and decodes the returned string. The JS
  adapter uses `atob` and `btoa`. This is one workaround, not a claim
  that Godot requires Base64 or that this is its fastest supported path.
* **Public words**: C# reinterprets each double as two signed 32-bit
  words and fills a reusable `Variant[]` on every call. One variadic
  `JavaScriptObject.Call` passes these scalars to JS. `Int32Array.set`
  writes them into the Wasm input region. This preserves the bits even
  when scalar floats pass through single-precision `real_t`. JS returns a
  bounded `Uint8Array` over the output. `JsBufferToPackedByteArray` copies
  it into Godot; the managed bytes are copied into the destination doubles.
  This is not a bulk upload: argument conversion scales with element count
  and browser argument limits apply. Both runtimes use little-endian data here.
* **Direct**: C# pins two arrays for one synchronous call. The adapter
  copies input bytes from Godot's heap into the module, calls `transform`,
  then copies the output back into the pinned destination. This is **two
  copies, not zero-copy**. No pointers or Godot heap views are retained.

By default, `build.py` inserts `bridge.js` in the generated `index.js` at the private
interface lookup before its normal window lookup, only for `NumericDemo`.
This gives the adapter access to the template's `HEAPU8`. The build fails
if the expected anchor changes. This is a trusted-code prototype, not a
public Godot API. Do not pass untrusted offsets or use this with asynchronous
callbacks. A public API should take bounded numeric buffers rather than
expose pointers or the entire heap, and specify synchronous lifetimes and
destination capacity. The external module loader is independent of that API.

## Why use words?

In [Godot 4.8's argument conversion](https://github.com/godotengine/godot/blob/6b1d9928daae3867beddb1110a99468b4b09cf34/platform/web/javascript_bridge_singleton.cpp#L210-L241)
and [JS dispatch](https://github.com/godotengine/godot/blob/6b1d9928daae3867beddb1110a99468b4b09cf34/platform/web/js/libs/library_godot_javascript_singleton.js#L79-L101),
neither `PackedByteArray` nor `PackedFloat64Array` becomes a JS typed array.
Converting doubles to bytes alone does not solve that boundary. In reverse,
[JavaScriptBridge](https://docs.godotengine.org/en/stable/classes/class_javascriptbridge.html)
can copy a JS buffer. We return a `Uint8Array` rather than a `Float64Array`
subview because [this implementation](https://github.com/godotengine/godot/blob/6b1d9928daae3867beddb1110a99468b4b09cf34/platform/web/js/libs/library_godot_javascript_singleton.js#L320-L337)
can copy the whole backing buffer for other view types. A plain `ArrayBuffer`
also represents the entire allocation. These source observations are separate
from the port measurements below.

## Mac measurements

Apple M4 Max, macOS 27.2.1 arm64, headless Google Chrome 159.0.8154.108
via `check.cjs`, .NET SDK 11.0.100, ComplexRobot 4.7.2 `d1cc83495`
(Emscripten 6.0.5, threaded ExportRelease). Units: µs per complete call.

| Doubles | Base64 | Public words | Direct |
| ---: | ---: | ---: | ---: |
| 8 | 22.15 | 24.45 | 2.03 |
| 128 | 205.10 | 49.10 | 1.37 |
| 1024 | 1589.45 | 309.77 | 1.90 |

In a separate `--public-only` run with byte-identical template JS, Base64
took 21.70 / 201.93 / 1578.50 µs and Public words took 25.02 / 48.60 /
308.02 µs respectively. The public workaround beat Base64 at 128 and
1024 doubles, but not at 8. This compares implementations, not just copy cost.

`Demo.cs` checks every element against a C# reference before and after
timing, varying low input bits between checks to catch stale results and
precision loss. All paths use the same input during timing. Each size uses
200 warm-ups per method, then five batches of 200 calls per method, rotating
the first method. The statistic is the median of the five batch means.
Timing includes marshaling, input transfer, computation and output transfer
into a reused array. It excludes startup, validation and rendering. Runtime
tiering, GC and ascending size order can affect results; small differences
do not establish scaling or predict application-wide speedup.

## Historical two-path run

Linux, headless Chrome 159.0.8154.58, Godot 4.7.2 Mono Web `d1cc83495`.
Times are microseconds per complete round trip, not standalone Wasm timings.

| Doubles | Base64 | Binary |
| ---: | ---: | ---: |
| 8 | 66.68 | 5.80 |
| 128 | 427.55 | 5.45 |
| 1024 | 3106.65 | 4.07 |

The [original benchmark](https://github.com/tomohisa/godot-web-wasm-buffer-sample/tree/db5f1593eee34e61cb283262fd072ae4d68ae002)
alternated two methods with the same warm-up and batch counts. Its Linux
numbers were not reproduced on the Mac: the original Mac run gave Base64
24.90 / 211.92 / 1624.78 µs and Binary (Direct) 2.72 / 1.68 / 2.08 µs.
