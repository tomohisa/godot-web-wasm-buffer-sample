// Inserted inside the template's interface lookup, where HEAPU8 is in scope.
if (name === "NumericDemo") {
    const {memory, transform} = window.demoKernel;
    const bytes = new Uint8Array(memory.buffer);
    function run(input) {
        if (!input.length || input.length > 16384 || input.length % 8)
            throw new RangeError("Expected 1..2048 doubles");
        bytes.set(input, 0);
        transform(input.length);
        return bytes.subarray(16384, 16384 + input.length);
    }
    return GodotJSWrapper.get_proxied({
        base64(encoded) {
            const raw = atob(encoded);
            const input = new Uint8Array(raw.length);
            for (let i = 0; i < raw.length; i++) input[i] = raw.charCodeAt(i);
            return btoa(String.fromCharCode(...run(input)));
        },
        binary(src, dst, count) {
            const size = count * 8;
            if (![src, dst, count].every(Number.isSafeInteger) || count < 1 || count > 2048 ||
                src < 0 || dst < 0 || src + size > HEAPU8.length || dst + size > HEAPU8.length)
                throw new RangeError("Invalid buffer range");
            const result = run(HEAPU8.subarray(src, src + size));
            HEAPU8.set(result, dst);
            return count;
        },
        report: window.demoReport
    });
}
