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
            using var text = new StringName("base64");
            using var binary = new StringName("binary");
            Benchmark(new[] { 8, 128, 1024 }[_step++], bridge, text, binary);
        }
        catch (Exception error)
        {
            _step = 3;
            GD.PushError(error.Message);
            JavaScriptBridge.Eval("window.demoFailed()", true);
        }
    }

    private static void Benchmark(int length, JavaScriptObject bridge, StringName text, StringName binary)
    {
        var input = new double[length];
        var output = new double[length];
        for (int i = 0; i < length; i++) input[i] = (i - length / 2) * 0.125;

        void Base64()
        {
            using var reply = bridge.Call(text, Convert.ToBase64String(MemoryMarshal.AsBytes(input.AsSpan())));
            if (!Convert.TryFromBase64String(reply.AsString(), MemoryMarshal.AsBytes(output.AsSpan()), out int bytes)
                || bytes != length * sizeof(double)) throw new InvalidOperationException("Bad encoded result");
        }
        unsafe void Binary()
        {
            fixed (double* src = input, dst = output)
            {
                using var reply = bridge.Call(binary, (long)(nuint)src, (long)(nuint)dst, length);
                if (reply.AsInt32() != length) throw new InvalidOperationException("Bad binary result");
            }
        }
        void Verify(Action call)
        {
            Array.Fill(output, double.NaN);
            call();
            for (int i = 0; i < length; i++)
                if (output[i] != (i - length / 2) * 0.125 * 1.5 + 0.25)
                    throw new InvalidOperationException($"Mismatch at {i}");
        }
        Verify(Base64);
        Verify(Binary);
        for (int i = 0; i < 200; i++) { Base64(); Binary(); }
        var a = new double[5];
        var b = new double[5];
        for (int i = 0; i < a.Length; i++)
        {
            if (i % 2 == 0) { a[i] = Measure(Base64); b[i] = Measure(Binary); }
            else { b[i] = Measure(Binary); a[i] = Measure(Base64); }
        }
        Verify(Binary);
        Verify(Base64);
        Array.Sort(a);
        Array.Sort(b);
        GD.Print($"BUFFER_OK count={length} base64_us={a[2]:F2} binary_us={b[2]:F2}");
        using var row = bridge.Call("report", length, a[2], b[2]);
    }

    private static double Measure(Action call)
    {
        var start = Stopwatch.GetTimestamp();
        for (int i = 0; i < 200; i++) call();
        return Stopwatch.GetElapsedTime(start).TotalMicroseconds / 200;
    }
}
