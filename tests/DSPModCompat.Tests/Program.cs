using System;
using System.Collections.Generic;

namespace DSPModCompat.Tests;

internal static class Check
{
    private static int passed;
    private static int failed;

    private static int Main()
    {
        EngineTests.Run();
        PreloaderTests.Run();
        ModuleTests.Run();
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    internal static void Test(string name, Action run)
    {
        try
        {
            run();
            passed++;
            Console.WriteLine($"PASS {name}");
        }
        catch (Exception ex)
        {
            failed++;
            Console.Error.WriteLine($"FAIL {name}\n{ex}");
        }
    }

    internal static void True(bool value)
    {
        if (!value) throw new InvalidOperationException("Expected true");
    }

    internal static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"Expected {expected}, got {actual}");
    }
}
