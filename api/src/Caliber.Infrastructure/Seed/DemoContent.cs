using Caliber.Domain.Languages;
using Caliber.Domain.Problems;

namespace Caliber.Infrastructure.Seed;

/// <summary>The questions of the demonstration. They are our own and not copied from another platform.</summary>
internal static class DemoContent
{
    /// <summary>Easy. An int that overflows and a division of whole numbers both fail the hidden tests.</summary>
    public static StdioContent SumAndAverage(IReadOnlyCollection<Language> languages) => new(
        """
        Read a list of whole numbers and print two lines: their sum, and their average with exactly two decimals.

        **Input:** the first line holds `n`, from 1 to 100000. The second line holds `n` numbers from -1000000000 to 1000000000, separated by spaces.

        **Output:** the sum on the first line, the average on the second one.

        Example input:

            4
            1 2 3 4

        Example output:

            10
            2.50
        """,
        new ExecutionLimits(),
        languages,
        [
            TestCase.ForProgram("4\n1 2 3 4\n", "10\n2.50\n", isHidden: false),
            TestCase.ForProgram("3\n-5 0 2\n", "-3\n-1.00\n", isHidden: false),
            TestCase.ForProgram("1\n7\n", "7\n7.00\n", isHidden: true),
            TestCase.ForProgram("3\n1 1 2\n", "4\n1.33\n", isHidden: true, weight: 2),
            TestCase.ForProgram(
                "4\n1000000000 1000000000 1000000000 1000000000\n", "4000000000\n1000000000.00\n", isHidden: true, weight: 2),
        ]);

    /// <summary>Medium. Counting is not enough, and a recursive solution in Python fails on the deep test.</summary>
    public static StdioContent BalancedBrackets(IReadOnlyCollection<Language> languages) => new(
        """
        A text holds only the characters `(`, `)`, `[`, `]`, `{` and `}`. It is balanced when every bracket is closed by one of the same kind, in the right order.

        **Input:** one line with 0 to 100000 characters. It can be empty.

        **Output:** `YES` when the text is balanced, otherwise `NO`. An empty text is balanced.

        Example input:

            {[()]}

        Example output:

            YES
        """,
        new ExecutionLimits(),
        languages,
        [
            TestCase.ForProgram("{[()]}\n", "YES\n", isHidden: false),
            TestCase.ForProgram("(]\n", "NO\n", isHidden: false),
            TestCase.ForProgram("\n", "YES\n", isHidden: true),
            TestCase.ForProgram("(()\n", "NO\n", isHidden: true),
            TestCase.ForProgram(")(\n", "NO\n", isHidden: true),
            TestCase.ForProgram("([)]\n", "NO\n", isHidden: true, weight: 2),
            TestCase.ForProgram(new string('(', 50_000) + new string(')', 50_000) + "\n", "YES\n", isHidden: true, weight: 2),
        ]);

    /// <summary>Hard. Testing every number by division is correct but far too slow, a sieve is fast enough.</summary>
    public static StdioContent CountPrimes(IReadOnlyCollection<Language> languages) => new(
        """
        Count the prime numbers from 1 to `n`, including `n`.

        **Input:** one line with `n`, from 0 to 10000000.

        **Output:** how many prime numbers there are.

        The time limit is short on purpose. Think about the largest input before you start.

        Example input:

            10

        Example output:

            4
        """,
        new ExecutionLimits(),
        languages,
        [
            TestCase.ForProgram("10\n", "4\n", isHidden: false),
            TestCase.ForProgram("100\n", "25\n", isHidden: false),
            TestCase.ForProgram("0\n", "0\n", isHidden: true),
            TestCase.ForProgram("2\n", "1\n", isHidden: true),
            TestCase.ForProgram("1000000\n", "78498\n", isHidden: true, weight: 2),
            TestCase.ForProgram("10000000\n", "664579\n", isHidden: true, weight: 4),
        ]);

    /// <summary>
    /// Medium. A plain join forgets the customers without an order, and a sum over nothing is NULL.
    /// Two customers with the same name are different people.
    /// </summary>
    public static SqlContent BestCustomers(IReadOnlyCollection<Language> databases)
    {
        const string tables = """
            CREATE TABLE customers (id INTEGER PRIMARY KEY, name TEXT NOT NULL);
            CREATE TABLE orders (id INTEGER PRIMARY KEY, customer_id INTEGER NOT NULL, total REAL NOT NULL);

            """;
        return new SqlContent(
            """
            A shop has two tables:

            - `customers (id, name)`
            - `orders (id, customer_id, total)`

            Return the name of every customer and the sum of all their orders, the highest sum first. Customers without an order are part of the result, with the sum 0. When two sums are equal, the customer with the smaller `id` comes first.

            The database is SQLite.
            """,
            new ExecutionLimits(),
            databases,
            [
                TestCase.ForQuery(
                    tables + """
                    INSERT INTO customers VALUES (1, 'Ada'), (2, 'Bob'), (3, 'Cy');
                    INSERT INTO orders VALUES (1, 1, 10.5), (2, 1, 4.5), (3, 2, 20);
                    """,
                    """[["Bob", 20], ["Ada", 15], ["Cy", 0]]""",
                    isHidden: false),
                TestCase.ForQuery(
                    tables + """
                    INSERT INTO customers VALUES (1, 'Maria'), (2, 'Nikos'), (3, 'Maria');
                    INSERT INTO orders VALUES (1, 3, 0.1), (2, 3, 0.2), (3, 1, 7), (4, 2, 7);
                    """,
                    """[["Maria", 7], ["Nikos", 7], ["Maria", 0.3]]""",
                    isHidden: true,
                    weight: 2),
                TestCase.ForQuery(
                    tables + "INSERT INTO customers VALUES (2, 'Eve'), (1, 'Dora');",
                    """[["Dora", 0], ["Eve", 0]]""",
                    isHidden: true),
                TestCase.ForQuery(tables, "[]", isHidden: true),
            ],
            OrderMatters: true);
    }

    /// <summary>About idempotency.</summary>
    public static ChoiceContent RepeatedOrder() => Choice(
        """
        A shop sends `POST /orders`. The network drops the answer, so the browser sends the same request again. What makes sure that only one order is created?
        """,
        "The browser waits longer before it sends the request again.",
        "The request carries a unique key, and the server keeps the result of every key.",
        "The connection uses HTTPS, so the same request cannot arrive twice.",
        "The database has an index on the date of the order, so the second one is found faster.",
        correct: 2,
        "With a key, the server recognises the repetition and returns the first result. Waiting only makes it less likely, "
            + "and neither encryption nor speed has anything to do with it.");

    /// <summary>About compatible changes.</summary>
    public static ChoiceContent BreakingChange() => Choice(
        "A public REST API has clients that you do not control. Which change can break them?",
        "A new endpoint next to the existing ones.",
        "A new optional field in a request, with a default value.",
        "Another name for a field of an existing response.",
        "A faster query behind an endpoint, with the same result.",
        correct: 3,
        "Clients read the field by its old name and no longer find it. The other three leave everything in place that clients rely on.");

    /// <summary>About transactions.</summary>
    public static ChoiceContent PowerCut() => Choice(
        """
        A transaction takes money from one account and adds it to another. The power fails between the two steps. After the restart, neither account has changed. Which property of the transaction is this?
        """,
        "Atomicity",
        "Consistency",
        "Isolation",
        "Durability",
        correct: 1,
        "Atomicity means all or nothing. Durability is about changes that were already confirmed, and isolation about transactions that run at the same time.");

    /// <summary>About levels of testing. The company of the demonstration owns this one.</summary>
    public static ChoiceContent DateFormat() => Choice(
        """
        One service writes dates as `31/12/2026`, the other one expects `2026-12-31`. Each of them passes its own unit tests. Which kind of test finds the mistake first?
        """,
        "A load test of the second service.",
        "More unit tests with a replaced partner.",
        "A static analysis of the code style.",
        "An integration test of both services together.",
        correct: 4,
        "The mistake lies between the services. A replaced partner repeats the wrong assumption, so only the real pair shows it.");

    private static ChoiceContent Choice(
        string statement, string first, string second, string third, string fourth, int correct, string explanation) => new(
        statement,
        [.. new[] { first, second, third, fourth }.Select((text, index) => new ChoiceOption(text, index + 1 == correct))],
        explanation);
}
