using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Godot;

public partial class Demo : Node
{
    private int _step;
    public override void _Ready()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        GD.Print("BUFFER_READY");
    }

    public override void _Process(double delta)
    {
        if (_step >= 3) return;
        try
        {
            using var bridge = JavaScriptBridge.GetInterface("NumericDemo");
            Benchmark(new[] { 8, 128, 1024 }[_step++], bridge);
        }
        catch (Exception error)
        {
            _step = 3;
            GD.PushError(error.Message);
            JavaScriptBridge.Eval("window.demoFailed()", true);
        }
    }

    private static void Benchmark(int length, JavaScriptObject bridge)
    {
        using var text = new StringName("base64");
        using var words = new StringName("words");
        using var binary = new StringName("binary");
        var args = new Variant[length * 2];
        var input = new double[length];
        var output = new double[length];

        void Base64()
        {
            using var reply = bridge.Call(text, Convert.ToBase64String(MemoryMarshal.AsBytes(input.AsSpan())));
            if (!Convert.TryFromBase64String(reply.AsString(), MemoryMarshal.AsBytes(output.AsSpan()), out int bytes)
                || bytes != length * sizeof(double)) throw new InvalidOperationException("Bad encoded result");
        }
        void Words()
        {
            // Preserve all 64 bits even when the bridge converts floats via single-precision real_t.
            var bits = MemoryMarshal.Cast<double, int>(input.AsSpan());
            for (int i = 0; i < bits.Length; i++) args[i] = bits[i];
            using var reply = bridge.Call(words, args);
            using var view = reply.As<JavaScriptObject>();
            var bytes = JavaScriptBridge.JsBufferToPackedByteArray(view);
            if (bytes.Length != length * sizeof(double)) throw new InvalidOperationException("Bad buffer size");
            MemoryMarshal.Cast<byte, double>(bytes.AsSpan()).CopyTo(output);
        }
        unsafe void Binary()
        {
            fixed (double* src = input, dst = output)
            {
                using var reply = bridge.Call(binary, (long)(nuint)src, (long)(nuint)dst, length);
                if (reply.AsInt32() != length) throw new InvalidOperationException("Bad binary result");
            }
        }
        void Verify(Action call, double offset)
        {
            for (int i = 0; i < length; i++) input[i] = (i - length / 2) * 0.125 + offset;
            Array.Fill(output, double.NaN);
            call();
            for (int i = 0; i < length; i++)
                if (output[i] != ((i - length / 2) * 0.125 + offset) * 1.5 + 0.25)
                    throw new InvalidOperationException($"Mismatch at {i}");
        }
        bool direct = bridge.Get("hasDirect").AsBool();
        Action[] methods = direct ? [Base64, Words, Binary] : [Base64, Words];
        for (int i = 0; i < methods.Length; i++) Verify(methods[i], i * Math.ScaleB(1, -40));
        for (int i = 0; i < 200; i++)
            foreach (var call in methods) call();
        var samples = Array.ConvertAll(methods, _ => new double[5]);
        for (int batch = 0; batch < 5; batch++)
        {
            for (int j = 0; j < methods.Length; j++)
            {
                int k = (batch + j) % methods.Length;
                samples[k][batch] = Measure(methods[k]);
            }
        }
        for (int i = 0; i < methods.Length; i++) Verify(methods[i], -(i + 1) * Math.ScaleB(1, -40));
        foreach (var values in samples) Array.Sort(values);
        using var row = bridge.Call("report", length, samples[0][2], samples[1][2],
            direct ? samples[2][2] : 0);
    }

    private static double Measure(Action call)
    {
        var start = Stopwatch.GetTimestamp();
        for (int i = 0; i < 200; i++) call();
        return Stopwatch.GetElapsedTime(start).TotalMicroseconds / 200;
    }
}
