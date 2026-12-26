using Caliber.Domain.Common;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Microsoft.Extensions.DependencyInjection;

namespace Caliber.Infrastructure.Seed;

/// <summary>
/// The languages whose sandbox images are part of this repository. Others join here together
/// with their image, so the catalogue never offers something that cannot run.
/// </summary>
public static class BuiltInLanguages
{
    /// <summary>
    /// Adds the entries that are missing. An entry that an Admin has disabled stays as it is.
    /// </summary>
    /// <returns>How many entries were added.</returns>
    public static async Task<int> AddBuiltInLanguagesAsync(this IServiceProvider services)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        ILanguageRepository catalogue = scope.ServiceProvider.GetRequiredService<ILanguageRepository>();
        IReadOnlyList<Language> present = await catalogue.ListAsync(CancellationToken.None);
        Language[] missing =
        [
            .. All().Where(language => !present.Any(
                known => known.Key == language.Key && known.Version == language.Version)),
        ];
        foreach (Language language in missing)
        {
            catalogue.Add(language);
        }

        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveAsync(CancellationToken.None);
        return missing.Length;
    }

    /// <summary>The same images and limits that the trial of the runner uses (runner/src/trial.rs).</summary>
    private static Language[] All() =>
    [
        new("python", "Python", "3.14", ProblemKind.Stdio, new LanguageRuntime(
            "caliber/sandbox-python:v1", "main.py", null, ["python3", "/work/main.py"],
            // The interpreter starts slowly and needs some memory for itself.
            TimeMultiplier: 3, MemoryOverheadMb: 16, MaxProcesses: 16)),
        Compiled("c", "C", "C17, GCC 14", "main.c", "gcc", "-std=c17"),
        Compiled("cpp", "C++", "C++20, GCC 14", "main.cpp", "g++", "-std=c++20"),
        new("javascript", "JavaScript", "Node.js 24", ProblemKind.Stdio, new LanguageRuntime(
            "caliber/sandbox-node:v1",
            "main.js",
            null,
            // On its own, Node.js gives up long before a large memory limit is reached. With this
            // option it may use all of it, and the sandbox stops whoever wants more.
            ["node", "--max-old-space-size-percentage=100", "/work/main.js"],
            TimeMultiplier: 2,
            MemoryOverheadMb: 64,
            // Seven threads belong to Node.js itself, and reading files can start four more.
            MaxProcesses: 32)),
        new("java", "Java", "JDK 25", ProblemKind.Stdio, new LanguageRuntime(
            "caliber/sandbox-java:v1",
            "Main.java",
            // The compiler is a Java program as well. These options only make it start faster.
            new CompileStep(
                ["javac", "-J-XX:+UseSerialGC", "-J-XX:TieredStopAtLevel=1", "-encoding", "UTF-8", "-d", "/build", "/work/Main.java"],
                20_000,
                512),
            [
                "java",
                // The simplest garbage collector is the fastest one for a small program on one core.
                "-XX:+UseSerialGC",
                "-XX:-UsePerfData",
                // Warnings of the machine would land in the output of the program.
                "-Xlog:disable",
                // Enough for a hundred thousand nested calls. An endless recursion still ends as such.
                "-Xss16m",
                // The heap gets a part of the memory and the machine itself the rest (ADR 0018). Which
                // of the two options counts depends on the size of the container.
                "-XX:MinRAMPercentage=80",
                "-XX:MaxRAMPercentage=80",
                "-XX:+ExitOnOutOfMemoryError",
                "-Dstdout.encoding=UTF-8",
                "-Dstderr.encoding=UTF-8",
                "-cp",
                "/build",
                "Main",
            ],
            TimeMultiplier: 2,
            MemoryOverheadMb: 96,
            // The machine has about fifteen threads of its own, and a thread pool is common in Java.
            MaxProcesses: 64,
            MemoryExitCode: 3)),
        new("csharp", "C#", "C# 14, .NET 10", ProblemKind.Stdio, new LanguageRuntime(
            "caliber/sandbox-dotnet:v1",
            "Program.cs",
            // The compiler alone, without a project (ADR 0019). Its options are part of the image.
            new CompileStep(
                [
                    "dotnet",
                    "exec",
                    "/caliber/compiler/csc.dll",
                    "-noconfig",
                    "@/caliber/options.rsp",
                    "-out:/build/main.dll",
                    "/work/Program.cs",
                ],
                20_000,
                512),
            ["dotnet", "exec", "--runtimeconfig", "/caliber/program.json", "/build/main.dll"],
            TimeMultiplier: 2,
            MemoryOverheadMb: 64,
            // .NET has a few threads of its own, and tasks run on a pool of threads.
            MaxProcesses: 64,
            // Set by a file that the image compiles together with every program.
            MemoryExitCode: 5)),
        new("sql", "SQL", "SQLite 3.46", ProblemKind.Sql, new LanguageRuntime(
            "caliber/sandbox-sqlite:v1",
            "query.sql",
            null,
            // Our own program in the image. It creates the tables, then it only allows to read (ADR 0020).
            ["python3", "-I", "/caliber/run_query.py", "/work/query.sql"],
            // The query itself is fast, but Python has to start for every test.
            TimeMultiplier: 2,
            MemoryOverheadMb: 32,
            MaxProcesses: 16,
            MemoryExitCode: 5)),
    ];

    private static Language Compiled(
        string key, string name, string version, string file, string compiler, string standard) =>
        new(key, name, version, ProblemKind.Stdio, new LanguageRuntime(
            "caliber/sandbox-gcc:v1",
            file,
            // The library for mathematics comes last, because the linker reads from left to right.
            new CompileStep([compiler, "-O2", standard, "-o", "/build/main", $"/work/{file}", "-lm"], 20_000, 512),
            ["/build/main"],
            TimeMultiplier: 1,
            MemoryOverheadMb: 0,
            MaxProcesses: 16));
}
