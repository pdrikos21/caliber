using Caliber.Domain.Common;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Practice;

/// <summary>A test of a practice task.</summary>
/// <param name="Id">Identity of the test. The runner returns it together with the verdict.</param>
/// <param name="Position">1 for the first one.</param>
/// <param name="Input">Standard input of a program, or the script that creates the tables.</param>
/// <param name="Expected">The output, or the rows as a JSON array of arrays.</param>
/// <param name="IsHidden">Whether candidates only hear the verdict.</param>
public sealed record PracticeTest(Guid Id, int Position, string Input, string Expected, bool IsHidden);

/// <summary>
/// A small task for the minutes before the clock starts. It belongs to Caliber and not to a
/// company, so it can never give a real question away. It is part of the code and not of the
/// database: its ids never change, and nobody can delete it by accident.
/// </summary>
public sealed class PracticeTask
{
    private readonly Dictionary<string, string> _starters;

    private PracticeTask(
        Guid id,
        ProblemKind kind,
        string title,
        string statement,
        IReadOnlyList<PracticeTest> tests,
        Dictionary<string, string> starters)
    {
        Id = id;
        Kind = kind;
        Title = title;
        Statement = statement;
        Tests = tests;
        _starters = starters;
    }

    /// <summary>All tasks. There is none for multiple choice, because a click needs no practice.</summary>
    public static IReadOnlyList<PracticeTask> All { get; } = [NewProgram(), NewQuery()];

    /// <summary>Identity of the task. Where a real question has a version, the messages have this.</summary>
    public Guid Id { get; }

    /// <summary>Program or query.</summary>
    public ProblemKind Kind { get; }

    /// <summary>Title, as candidates see it.</summary>
    public string Title { get; }

    /// <summary>The text of the task, in Markdown.</summary>
    public string Statement { get; }

    /// <summary>The usual limits of a question.</summary>
    public ExecutionLimits Limits { get; } = new();

    /// <summary>The tests, in order. One of them is hidden, so nobody meets that for the first time later.</summary>
    public IReadOnlyList<PracticeTest> Tests { get; }

    /// <summary>The tests without their content.</summary>
    public IReadOnlyList<TestSummary> TestSummaries =>
        [.. Tests.Select(test => new TestSummary(test.Id, test.Position, test.IsHidden, 1))];

    /// <summary>
    /// What the editor holds at the start: nearly the solution, with one mistake. So a candidate
    /// sees a wrong answer and a right one within a minute. Null for a language that is unknown here.
    /// </summary>
    /// <param name="languageKey">Short name of the language in the catalogue.</param>
    public string? StarterFor(string languageKey) => _starters.GetValueOrDefault(languageKey);

    /// <summary>Finds a task, or throws when there is none with this id.</summary>
    public static PracticeTask Find(Guid id) =>
        All.FirstOrDefault(task => task.Id == id)
        ?? throw new DomainException("practice.no_task", "This practice task does not exist.");

    private static PracticeTask NewProgram() => new(
        new Guid("5ca1ab1e-0000-4000-8000-000000000001"),
        ProblemKind.Stdio,
        "Add two numbers",
        """
        Read two whole numbers from one line and print their sum.

        In most languages, the editor already holds a program that reads the numbers, but it subtracts them. Submit it once as it is and look at what the tests say. Then correct it and submit it again.
        """,
        [
            new(new Guid("5ca1ab1e-0000-4000-8000-000000000011"), 1, "2 3\n", "5\n", false),
            new(new Guid("5ca1ab1e-0000-4000-8000-000000000012"), 2, "7 0\n", "7\n", false),
            new(new Guid("5ca1ab1e-0000-4000-8000-000000000013"), 3, "1000 -1\n", "999\n", true),
        ],
        new Dictionary<string, string>
        {
            ["python"] = """
                first, second = map(int, input().split())
                print(first - second)

                """,
            ["javascript"] = """
                const line = require('fs').readFileSync(0, 'utf8');
                const [first, second] = line.trim().split(' ').map(Number);
                console.log(first - second);

                """,
            ["c"] = """
                #include <stdio.h>

                int main(void) {
                    int first, second;
                    if (scanf("%d %d", &first, &second) == 2) {
                        printf("%d\n", first - second);
                    }
                    return 0;
                }

                """,
            ["cpp"] = """
                #include <iostream>

                int main() {
                    int first, second;
                    std::cin >> first >> second;
                    std::cout << first - second << '\n';
                }

                """,
            ["java"] = """
                import java.util.Scanner;

                public class Main {
                    public static void main(String[] args) {
                        Scanner scanner = new Scanner(System.in);
                        int first = scanner.nextInt();
                        int second = scanner.nextInt();
                        System.out.println(first - second);
                    }
                }

                """,
            ["csharp"] = """
                int[] numbers = [.. Console.ReadLine()!.Split(' ').Select(int.Parse)];
                Console.WriteLine(numbers[0] - numbers[1]);

                """,
        });

    private static PracticeTask NewQuery() => new(
        new Guid("5ca1ab1e-0000-4000-8000-000000000002"),
        ProblemKind.Sql,
        "The long books",
        """
        The table `books` knows the `title` and the number of `pages` of every book. Return the titles of all books with more than 300 pages.

        The editor already holds a query, but it returns the short books. Submit it once as it is and look at what the tests say. Then correct it and submit it again.
        """,
        [
            new(
                new Guid("5ca1ab1e-0000-4000-8000-000000000021"),
                1,
                """
                CREATE TABLE books (title TEXT, pages INTEGER);
                INSERT INTO books VALUES
                    ('Moby Dick', 635),
                    ('The Old Man and the Sea', 127),
                    ('Middlemarch', 880);

                """,
                """[["Moby Dick"], ["Middlemarch"]]""",
                false),
            new(
                new Guid("5ca1ab1e-0000-4000-8000-000000000022"),
                2,
                """
                CREATE TABLE books (title TEXT, pages INTEGER);
                INSERT INTO books VALUES ('Emma', 474), ('Walden', 300), ('The Trial', 255);

                """,
                """[["Emma"]]""",
                true),
        ],
        new Dictionary<string, string>
        {
            ["sql"] = """
                SELECT title
                FROM books
                WHERE pages < 300;

                """,
        });
}
