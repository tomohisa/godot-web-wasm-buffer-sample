// Inserted inside the template's interface lookup, where HEAPU8 is in scope.
if (name === "NumericDemo") {
    const {memory, transform} = window.demoKernel;
    const bytes = new Uint8Array(memory.buffer);
    return GodotJSWrapper.get_proxied({
        ...window.NumericDemo,
        hasDirect: true,
        binary(src, dst, count) {
            const size = count * 8;
            if (![src, dst, count].every(Number.isSafeInteger) || count < 1 || count > 2048 ||
                src < 0 || dst < 0 || src + size > HEAPU8.length || dst + size > HEAPU8.length)
                throw new RangeError("Invalid buffer range");
            bytes.set(HEAPU8.subarray(src, src + size));
            transform(size);
            HEAPU8.set(bytes.subarray(16384, 16384 + size), dst);
            return count;
        }
    });
}
