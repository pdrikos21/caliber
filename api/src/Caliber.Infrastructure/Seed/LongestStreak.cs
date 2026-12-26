using Caliber.Domain.Languages;
using Caliber.Domain.Problems;

namespace Caliber.Infrastructure.Seed;

/// <summary>
/// A debugging task of the demonstration. Every language starts with the same mistake: the
/// longest streak is only noted when a day without success ends it, so a streak at the very end is lost.
/// </summary>
internal static class LongestStreak
{
    /// <summary>The starter code by the key of the language.</summary>
    private static readonly Dictionary<string, string> Starters = new()
    {
        ["python"] = """
            n = int(input())
            days = input().split()

            best = 0
            current = 0
            for day in days:
                if day == "1":
                    current += 1
                else:
                    best = max(best, current)
                    current = 0

            print(best)

            """,
        ["javascript"] = """
            const [, second] = require('fs').readFileSync(0, 'utf8').split('\n');
            const days = second.trim().split(' ');

            let best = 0;
            let current = 0;
            for (const day of days) {
                if (day === '1') {
                    current++;
                } else {
                    best = Math.max(best, current);
                    current = 0;
                }
            }

            console.log(best);

            """,
        ["java"] = """
            import java.util.Scanner;

            public class Main {
                public static void main(String[] args) {
                    Scanner in = new Scanner(System.in);
                    int n = in.nextInt();
                    int best = 0;
                    int current = 0;
                    for (int i = 0; i < n; i++) {
                        if (in.nextInt() == 1) {
                            current++;
                        } else {
                            best = Math.max(best, current);
                            current = 0;
                        }
                    }
                    System.out.println(best);
                }
            }

            """,
        ["csharp"] = """
            Console.ReadLine();
            string[] days = Console.ReadLine()!.Split(' ');

            int best = 0;
            int current = 0;
            foreach (string day in days)
            {
                if (day == "1")
                {
                    current++;
                }
                else
                {
                    best = Math.Max(best, current);
                    current = 0;
                }
            }

            Console.WriteLine(best);

            """,
        ["cpp"] = """
            #include <algorithm>
            #include <iostream>

            int main() {
                int n;
                std::cin >> n;
                int best = 0;
                int current = 0;
                for (int i = 0; i < n; i++) {
                    int day;
                    std::cin >> day;
                    if (day == 1) {
                        current++;
                    } else {
                        best = std::max(best, current);
                        current = 0;
                    }
                }
                std::cout << best << '\n';
            }

            """,
        ["c"] = """
            #include <stdio.h>

            int main(void) {
                int n;
                scanf("%d", &n);
                int best = 0;
                int current = 0;
                for (int i = 0; i < n; i++) {
                    int day;
                    scanf("%d", &day);
                    if (day == 1) {
                        current++;
                    } else {
                        if (current > best) {
                            best = current;
                        }
                        current = 0;
                    }
                }
                printf("%d\n", best);
                return 0;
            }

            """,
    };

    /// <summary>Easy. The first example passes with the mistake, the second one shows it.</summary>
    public static StdioContent Content(IReadOnlyCollection<Language> languages) => new(
        """
        A team notes for every day whether all builds were green. The program in the editor should print the longest streak of green days. It is wrong for some inputs. **Find the mistake and correct it.** You may also write the program again.

        **Input:** the first line holds the number of days `n`, from 1 to 1000. The second line holds `n` numbers, separated by spaces: `1` for a green day and `0` for any other.

        **Output:** the length of the longest streak of green days.
        """,
        new ExecutionLimits(),
        languages,
        [
            TestCase.ForProgram("7\n1 1 0 1 0 0 0\n", "2\n", isHidden: false),
            TestCase.ForProgram("6\n1 0 0 1 1 1\n", "3\n", isHidden: false),
            TestCase.ForProgram("1\n1\n", "1\n", isHidden: true),
            TestCase.ForProgram("1\n0\n", "0\n", isHidden: true),
            TestCase.ForProgram("9\n1 1 1 1 0 1 1 1 0\n", "4\n", isHidden: true),
            TestCase.ForProgram($"1000\n{string.Join(' ', Enumerable.Repeat('1', 1000))}\n", "1000\n", isHidden: true, weight: 2),
        ],
        [
            .. languages.Where(language => Starters.ContainsKey(language.Key))
                .Select(language => new CodeSample(language.Id, Starters[language.Key])),
        ],
        languages.FirstOrDefault(language => language.Key == "python") is { } python
            // Noting the streak on every green day includes the last one.
            ? new CodeSample(python.Id, """
                input()
                best = current = 0
                for day in input().split():
                    current = current + 1 if day == "1" else 0
                    best = max(best, current)
                print(best)

                """)
            : null);
}
