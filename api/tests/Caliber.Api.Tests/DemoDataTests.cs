using System.Globalization;
using System.Net;
using System.Text.Json;
using Caliber.Infrastructure.Seed;
using Microsoft.AspNetCore.Mvc.Testing;
using static Caliber.Api.Tests.Requests;

namespace Caliber.Api.Tests;

/// <summary>The demonstration data: it can be used at once, and its expected answers are right.</summary>
[Collection(ApiTests.Name)]
public class DemoDataTests
{
    private readonly ApiFixture _fixture;

    public DemoDataTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task A_visitor_finds_a_published_assessment()
    {
        await using WebApplicationFactory<Program> api = DemoApi();
        Browser recruiter = await SignInAsync(api, DemoData.RecruiterEmail);
        JsonElement ready = await AssessmentAsync(recruiter, "Published");

        Assert.Equal("100", Text(ready, "totalPoints"));
        Assert.Equal(8, ready.GetProperty("questions").GetArrayLength());
        // Every question names a skill, so the results have something to group.
        Assert.DoesNotContain("\"skills\":[]", ready.ToString());
        // And two people of the company can judge the same candidate by the same criteria.
        Assert.Equal(3, ready.GetProperty("criteria").GetArrayLength());
        Browser interviewer = await SignInAsync(api, DemoData.InterviewerEmail);
        Assert.Equal(Text(ready, "id"), Text(await AssessmentAsync(interviewer, "Published"), "id"));
        JsonElement draft = await AssessmentAsync(recruiter, "Draft");
        Assert.Equal("Short warm-up", Text(draft, "title"));

        // The debugging task has starter code for each of our six languages, and its solution waits for a runner.
        JsonElement streak = draft.GetProperty("questions").EnumerateArray().Single(question => Text(question, "title") == "The longest streak");
        string path = $"/api/problems/{Text(streak, "problemId")}";
        Assert.Equal(6, (await OkAsync(recruiter.GetAsync(path))).GetProperty("starterCode").GetArrayLength());
        Assert.Equal("Queued", Text(await OkAsync(recruiter.GetAsync($"{path}/check")), "status"));

        Browser candidate = await SignInAsync(api, DemoData.CandidateEmail);
        Assert.Equal("Candidate", await Browser.ReadAsync(await candidate.GetAsync("/api/auth/me"), "role"));
    }

    [Fact]
    public async Task Another_start_adds_nothing()
    {
        await using (WebApplicationFactory<Program> first = DemoApi())
        {
            await SignInAsync(first, DemoData.RecruiterEmail);
        }

        await using WebApplicationFactory<Program> second = DemoApi();
        Browser recruiter = await SignInAsync(second, DemoData.RecruiterEmail);
        Assert.Equal("2", Text(await OkAsync(recruiter.GetAsync("/api/assessments")), "total"));
        JsonElement languages = await OkAsync(recruiter.GetAsync("/api/languages"));
        string[] expected = ["c", "cpp", "csharp", "java", "javascript", "python", "sql"];
        Assert.Equal(
            expected,
            languages.EnumerateArray().Select(language => Text(language, "key")).Where(key => key != "test").Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task The_expected_answers_are_right()
    {
        // A wrong expected answer would cost every candidate points. So each program question is
        // solved here a second time, and every test has to agree.
        Dictionary<string, Func<string, string>> solutions = new()
        {
            ["Sum and average"] = SumAndAverage,
            ["Balanced brackets"] = BalancedBrackets,
            ["Count the primes"] = CountPrimes,
        };

        await using WebApplicationFactory<Program> api = DemoApi();
        Browser recruiter = await SignInAsync(api, DemoData.RecruiterEmail);
        JsonElement ready = await AssessmentAsync(recruiter, "Published");
        JsonElement[] programs =
            [.. ready.GetProperty("questions").EnumerateArray().Where(question => Text(question, "kind") == "Stdio")];
        Assert.Equal(solutions.Count, programs.Length);

        foreach (JsonElement question in programs)
        {
            JsonElement problem = await OkAsync(recruiter.GetAsync($"/api/problems/{Text(question, "problemId")}"));
            // At least Python, C, C++, JavaScript, Java and C#. Other tests may have added a language of their own before.
            Assert.True(problem.GetProperty("languageIds").GetArrayLength() >= 6);
            foreach (JsonElement test in problem.GetProperty("tests").EnumerateArray())
            {
                Assert.Equal(Text(test, "expected"), solutions[Text(problem, "title")](Text(test, "input")));
            }
        }
    }

    [Fact]
    public async Task There_is_no_usual_password()
    {
        await using WebApplicationFactory<Program> api = _fixture.NewApi(1000, null, ("Startup:DemoData", "true"));
        Exception problem = Assert.ThrowsAny<Exception>(() => ApiFixture.NewClient(api));
        Assert.Contains("DemoPassword", problem.ToString());
    }

    private WebApplicationFactory<Program> DemoApi() => _fixture.NewApi(
        1000,
        null,
        ("Startup:AddLanguages", "true"),
        ("Startup:DemoData", "true"),
        ("Startup:DemoPassword", ApiFixture.Password));

    private static async Task<Browser> SignInAsync(WebApplicationFactory<Program> api, string email)
    {
        Browser browser = new(ApiFixture.NewClient(api));
        Assert.Equal(HttpStatusCode.OK, (await browser.LoginAsync(email, ApiFixture.Password)).StatusCode);
        return browser;
    }

    /// <summary>The only assessment of the demonstration in this state, with its questions.</summary>
    private static async Task<JsonElement> AssessmentAsync(Browser recruiter, string status)
    {
        JsonElement list = await OkAsync(recruiter.GetAsync($"/api/assessments?status={status}"));
        string id = Text(Assert.Single(list.GetProperty("items").EnumerateArray()), "id");
        return await OkAsync(recruiter.GetAsync($"/api/assessments/{id}"));
    }

    private static string SumAndAverage(string input)
    {
        long[] numbers = [.. input.Split('\n')[1].Split(' ').Select(text => long.Parse(text, CultureInfo.InvariantCulture))];
        return string.Create(CultureInfo.InvariantCulture, $"{numbers.Sum()}\n{(decimal)numbers.Sum() / numbers.Length:F2}\n");
    }

    private static string BalancedBrackets(string input)
    {
        Stack<char> open = new();
        foreach (char bracket in input.TrimEnd('\n'))
        {
            int kind = ")]}".IndexOf(bracket, StringComparison.Ordinal);
            if (kind < 0)
            {
                open.Push(bracket);
            }
            else if (open.Count == 0 || open.Pop() != "([{"[kind])
            {
                return "NO\n";
            }
        }

        return open.Count == 0 ? "YES\n" : "NO\n";
    }

    private static string CountPrimes(string input)
    {
        int last = int.Parse(input, CultureInfo.InvariantCulture);
        bool[] composite = new bool[last + 1];
        int count = 0;
        for (long number = 2; number <= last; number++)
        {
            if (composite[number])
            {
                continue;
            }

            count++;
            for (long multiple = number * number; multiple <= last; multiple += number)
            {
                composite[multiple] = true;
            }
        }

        return $"{count}\n";
    }
}
