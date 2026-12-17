# Godot Web: C# to external WebAssembly buffers

This small benchmark compares two ways of calling the **same** external
Wasm function from a Godot C# scene in a browser. No game assets, external
services, or special compiler for the numeric module are required.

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

## What the experiment measures

`index.html` loads `kernel.wasm` before starting Godot. The module has
its own fixed-size memory. `kernel.wat` is the readable source; `kernel.hex`
holds its hand-encoded WebAssembly binary as hex so no WAT compiler is
required. To try a modified kernel, compile it with `wat2wasm kernel.wat
-o build/site/kernel.wasm` after building. The external function computes
`out[i] = 1.5 * in[i] + 0.25` for each double.

* **Base64**: C# encodes an array, calls JavaScript through the public
  `JavaScriptBridge` interface, and decodes the returned string. The JS
  adapter uses `atob` and `btoa`. This is one workaround, not a claim
  that Godot requires Base64 or that this is its fastest supported path.
* **Binary**: C# pins two arrays for one synchronous call. The adapter
  copies input bytes from Godot's heap into the module, calls `transform`,
  then copies the output back into the pinned destination. This is **two
  copies, not zero-copy**. No pointers or Godot heap views are retained.

`build.py` inserts `bridge.js` in the generated `index.js` at the private
interface lookup before its normal window lookup, only for `NumericDemo`.
This gives the adapter access to the template's `HEAPU8`. The build fails
if the expected anchor changes. This is a trusted-code prototype, not a
public Godot API. Do not pass untrusted offsets or use this with asynchronous
callbacks. A public API should take bounded numeric buffers rather than
expose pointers or the entire heap, and specify synchronous lifetimes and
destination capacity. The external module loader is independent of that API.

## Example run

Linux, headless Chrome 159.0.8154.58, Godot 4.7.2 Mono Web `d1cc83495`.
Times are microseconds per complete round trip, not standalone Wasm timings.

| Doubles | Base64 | Binary |
| ---: | ---: | ---: |
| 8 | 66.68 | 5.80 |
| 128 | 427.55 | 5.45 |
| 1024 | 3106.65 | 4.07 |

`Demo.cs` checks every output against a C# reference before and after
measurement. Inputs use exactly representable fractions. Each size uses
200 warm-ups per method and five batches of 200 calls, alternating which
method runs first. The table shows the median batch mean. Timing excludes
startup, validation and rendering. Results depend on the browser, runtime
tiering, GC, data size and encoding implementation. Sizes run in ascending
order, so do not infer scaling from small differences in binary timings.
This is not a prediction of application-wide speedup.
