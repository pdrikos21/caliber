// This file is compiled together with every program.

// What a new console project of .NET 10 brings along by itself.
global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
global using System.Net.Http;
global using System.Threading;
global using System.Threading.Tasks;

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

/// <summary>
/// Ends a program that runs out of memory with an exit code of its own (ADR 0019). A type that belongs
/// to a file cannot clash with a name in the program.
/// </summary>
file static class MemoryWatch
{
    /// <summary>What .NET raises at the first lack of memory, because of a setting in the Dockerfile.</summary>
    private const int Trap = 5;

    [DllImport("libc", EntryPoint = "signal")]
    private static extern nint OnSignal(int signal, nint handler);

    /// <summary>
    /// Without memory, not even an empty method of C# can run for sure. So the answer to the signal
    /// is a function of the system. It gets the number of the signal, and that is the exit code.
    /// </summary>
    [ModuleInitializer]
    internal static void Start() =>
        OnSignal(Trap, NativeLibrary.GetExport(NativeLibrary.Load("libc.so.6"), "_exit"));
}
