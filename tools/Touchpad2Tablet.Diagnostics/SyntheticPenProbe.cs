using System.Runtime.InteropServices;
using Touchpad2Tablet.Core.Input;

namespace Touchpad2Tablet.Diagnostics;

internal static class SyntheticPenProbe
{
    public static int Run(string[] args)
    {
        var x = double.Parse(Value(args, "--x") ?? "0.3");
        var y = double.Parse(Value(args, "--y") ?? "0.6");
        var pressure = uint.Parse(Value(args, "--pressure") ?? "800");
        var holdMilliseconds = int.Parse(Value(args, "--hold") ?? "120");

        Console.WriteLine("pointer devices before:");
        foreach (var device in PointerProbe.Devices())
            Console.WriteLine("  " + device);

        using var device2 = SyntheticPenDevice.TryCreate(out var error);
        if (device2 is null)
        {
            Console.WriteLine("CreateSyntheticPointerDevice FAILED: " + error);
            return 1;
        }

        Console.WriteLine("CreateSyntheticPointerDevice: ok");

        Console.WriteLine("pointer devices after create:");
        foreach (var pointerDevice in PointerProbe.Devices())
            Console.WriteLine("  " + pointerDevice);

        var (width, height, originX, originY) = PointerProbe.VirtualScreen();
        var targetX = originX + (int)Math.Round(x * width);
        var targetY = originY + (int)Math.Round(y * height);
        var (beforeX, beforeY) = PointerProbe.Cursor();

        var horizon = device2.Inject(targetX, targetY, SyntheticPenDevice.State.Hover, pressure, out var hoverError);
        Console.WriteLine($"hover inject ok={horizon} error={hoverError}");

        var down = device2.Inject(targetX, targetY, SyntheticPenDevice.State.Down, pressure, out var downError);
        Console.WriteLine($"down  inject ok={down} error={downError}");
        Thread.Sleep(holdMilliseconds);

        var (afterX, afterY) = PointerProbe.Cursor();
        Console.WriteLine($"cursor before=({beforeX},{beforeY}) after=({afterX},{afterY}) target=({targetX},{targetY})");
        Console.WriteLine($"cursor moved={afterX != beforeX || afterY != beforeY}");

        var move = device2.Inject(targetX + 40, targetY + 30, SyntheticPenDevice.State.Move, pressure, out var moveError);
        Thread.Sleep(60);
        var (movedX, movedY) = PointerProbe.Cursor();
        Console.WriteLine($"move  inject ok={move} error={moveError} cursor=({movedX},{movedY}) expected=({targetX + 40},{targetY + 30})");

        var up = device2.Inject(targetX + 40, targetY + 30, SyntheticPenDevice.State.Up, pressure, out var upError);
        Console.WriteLine($"up    inject ok={up} error={upError}");

        Thread.Sleep(60);
        Console.WriteLine("pointer devices after dispose (still inside using):");
        foreach (var pointerDevice in PointerProbe.Devices())
            Console.WriteLine("  " + pointerDevice);

        return 0;
    }

    private static string? Value(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }

        return null;
    }
}
