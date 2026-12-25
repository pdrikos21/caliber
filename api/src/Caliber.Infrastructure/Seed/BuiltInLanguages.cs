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
