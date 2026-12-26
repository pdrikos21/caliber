using Caliber.Api.Security;
using Caliber.Application.Languages;
using Caliber.Domain.Languages;
using Caliber.Domain.Problems;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Caliber.Api.Languages;

/// <summary>How a compiled language is built.</summary>
/// <param name="Command">Program and arguments as separate items.</param>
/// <param name="TimeMs">Time limit, from 1000 to 60000.</param>
/// <param name="MemoryMb">Memory limit, from 64 to 1024.</param>
public sealed record CompileModel(IReadOnlyList<string> Command, int TimeMs, int MemoryMb);

/// <summary>Adds an entry to the catalogue.</summary>
/// <param name="Key">Short key, for example python.</param>
/// <param name="DisplayName">Name shown to people, for example Python.</param>
/// <param name="Version">Version shown to people, for example 3.14.</param>
/// <param name="Kind">Stdio or Sql.</param>
/// <param name="Image">A sandbox image of Caliber, for example caliber/sandbox-python:v1.</param>
/// <param name="SourceFileName">Name of the source file, for example main.py.</param>
/// <param name="Compile">Build step, or nothing for an interpreted language.</param>
/// <param name="RunCommand">Program and arguments as separate items.</param>
/// <param name="TimeMultiplier">Multiplies the time limit of a question, from 1 to 10.</param>
/// <param name="MemoryOverheadMb">MB added for the language itself, up to 512.</param>
/// <param name="MaxProcesses">Processes and threads together, up to 256.</param>
/// <param name="MemoryExitCode">Exit code of a runtime that ends by itself when its memory is used up, or nothing.</param>
public sealed record AddLanguageRequest(
    string Key,
    string DisplayName,
    string Version,
    ProblemKind Kind,
    string Image,
    string SourceFileName,
    CompileModel? Compile,
    IReadOnlyList<string> RunCommand,
    decimal TimeMultiplier,
    int MemoryOverheadMb,
    int MaxProcesses,
    int? MemoryExitCode = null)
{
    internal Language ToLanguage() => new(
        Key,
        DisplayName,
        Version,
        Kind,
        new LanguageRuntime(
            Image,
            SourceFileName,
            Compile is null ? null : new CompileStep(Compile.Command, Compile.TimeMs, Compile.MemoryMb),
            RunCommand,
            TimeMultiplier,
            MemoryOverheadMb,
            MaxProcesses,
            MemoryExitCode));
}

/// <summary>An entry of the catalogue, as authors choose it.</summary>
/// <param name="Id">Identity of the entry. Questions refer to it.</param>
/// <param name="Key">Short key, shared by all versions of the language.</param>
/// <param name="DisplayName">Name shown to people.</param>
/// <param name="Version">Version shown to people.</param>
/// <param name="Kind">The kind of question it answers.</param>
/// <param name="IsEnabled">False when new questions may not use it.</param>
/// <param name="TimeMultiplier">The time limit of a question is multiplied by it.</param>
public sealed record LanguageResponse(
    Guid Id, string Key, string DisplayName, string Version, ProblemKind Kind, bool IsEnabled, decimal TimeMultiplier)
{
    internal static LanguageResponse From(Language language) => new(
        language.Id, language.Key, language.DisplayName, language.Version, language.Kind, language.IsEnabled,
        language.Runtime.TimeMultiplier);
}

/// <summary>The language catalogue.</summary>
[ApiController]
[Route("api/languages")]
[Authorize(Policy = Policies.Staff)]
public sealed class LanguagesController : ControllerBase
{
    private readonly LanguageService _languages;

    /// <summary>Creates the controller for one request.</summary>
    public LanguagesController(LanguageService languages) => _languages = languages;

    /// <summary>Lists the whole catalogue.</summary>
    [HttpGet]
    public async Task<IEnumerable<LanguageResponse>> List(CancellationToken cancellationToken) =>
        (await _languages.ListAsync(cancellationToken)).Select(LanguageResponse.From);

    /// <summary>Adds an entry. Only for an Admin, because it decides what runs on the server.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType<LanguageResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<LanguageResponse>> Add(AddLanguageRequest request, CancellationToken cancellationToken) =>
        StatusCode(
            StatusCodes.Status201Created,
            LanguageResponse.From(await _languages.AddAsync(request.ToLanguage(), cancellationToken)));

    /// <summary>Offers an entry to new questions again. Only for an Admin.</summary>
    [HttpPost("{id:guid}/enable")]
    [Authorize(Policy = Policies.Admin)]
    public async Task<LanguageResponse> Enable(Guid id, CancellationToken cancellationToken) =>
        LanguageResponse.From(await _languages.SetEnabledAsync(id, true, cancellationToken));

    /// <summary>Stops offering an entry. Earlier submissions keep their verdict. Only for an Admin.</summary>
    [HttpPost("{id:guid}/disable")]
    [Authorize(Policy = Policies.Admin)]
    public async Task<LanguageResponse> Disable(Guid id, CancellationToken cancellationToken) =>
        LanguageResponse.From(await _languages.SetEnabledAsync(id, false, cancellationToken));
}
