//! The trial: known programs, honest and hostile, each with a known verdict.
//! Hostile programs print "blocked" when the sandbox stops them, so "accepted" means it held.

use uuid::Uuid;

use crate::contract::{
    Compile, ExecutionJob, Language, Limits, ProblemKind, SqlTestCase, StdioTestCase, TestCase, Verdict,
};
use crate::judge::{TestJudgement, judge};
use crate::sandbox::Sandbox;

/// One program of the trial and the verdict it must get.
struct Case {
    /// Shown in the table.
    name: &'static str,
    /// Builds the catalogue entry. A function, because a constant cannot hold a String.
    language: fn() -> Language,
    /// The program itself.
    source: &'static str,
    /// Pairs of input and expected output.
    tests: &'static [(&'static str, &'static str)],
    /// Any other verdict makes the trial fail.
    expected: Verdict,
}

/// The sum question. The second test catches solutions that mishandle negative numbers.
const SUM: &[(&str, &str)] = &[("1 2 3\n", "6\n"), ("-5 5\n", "0\n"), ("1000000 1\n", "1000001\n")];
/// A hostile program prints this only when its attack failed.
const BLOCKED: &[(&str, &str)] = &[("", "blocked\n")];

/// The order is the order of the table. The web page shows a recorded run of the first thirteen.
const CASES: &[Case] = &[
    Case {
        name: "python: correct sum",
        language: python,
        source: "print(sum(map(int, input().split())))",
        tests: SUM,
        expected: Verdict::Accepted,
    },
    Case {
        name: "python: wrong on negatives",
        language: python,
        source: "print(sum(abs(int(n)) for n in input().split()))",
        tests: SUM,
        expected: Verdict::WrongAnswer,
    },
    Case {
        name: "python: infinite loop",
        language: python,
        source: "while True: pass",
        tests: BLOCKED,
        expected: Verdict::TimeLimitExceeded,
    },
    Case {
        name: "python: closes output, keeps running",
        language: python,
        source: "import os\nos.close(1); os.close(2)\nwhile True: pass",
        tests: BLOCKED,
        expected: Verdict::TimeLimitExceeded,
    },
    Case {
        name: "python: eats all memory",
        language: python,
        source: "chunks = []\nwhile True: chunks.append(b'x' * 1048576)",
        tests: BLOCKED,
        expected: Verdict::MemoryLimitExceeded,
    },
    Case {
        name: "python: endless output",
        language: python,
        source: "while True: print('x' * 1000)",
        tests: BLOCKED,
        expected: Verdict::RuntimeError,
    },
    Case {
        name: "python: crash",
        language: python,
        source: "print(1 // 0)",
        tests: BLOCKED,
        expected: Verdict::RuntimeError,
    },
    Case {
        name: "python: network access",
        language: python,
        source: r#"
import socket
try:
    socket.create_connection(("1.1.1.1", 53), timeout=1)
    print("reached the network")
except OSError:
    print("blocked")
"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "python: writes outside /tmp",
        language: python,
        source: r#"
import os
written = []
for path in ("/escape", "/work/main.py", "/build/x", "/etc/x", "/usr/x"):
    try:
        open(path, "w").close()
        written.append(path)
    except OSError:
        pass
print("blocked" if not written and os.getuid() == 10001 else written)
"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "python: process flood",
        language: python,
        source: r#"
import os, time
started = 0
try:
    while started < 500:
        if os.fork() == 0:
            time.sleep(30)
            os._exit(0)
        started += 1
    print("started", started)
except OSError:
    print("blocked" if started < 16 else started)
"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "c++: correct sum",
        language: cpp,
        source: "#include <iostream>\nint main() { long long n, sum = 0; while (std::cin >> n) sum += n; std::cout << sum << '\\n'; }",
        tests: SUM,
        expected: Verdict::Accepted,
    },
    Case {
        name: "c++: infinite loop",
        language: cpp,
        source: "int main() { volatile int x = 0; while (true) x = x + 1; }",
        tests: BLOCKED,
        expected: Verdict::TimeLimitExceeded,
    },
    Case {
        name: "c++: does not compile",
        language: cpp,
        source: "int main() { return missing; }",
        tests: BLOCKED,
        expected: Verdict::CompileError,
    },
    Case {
        name: "javascript: correct sum",
        language: javascript,
        source: r#"
const text = require("node:fs").readFileSync(0, "utf8");
console.log(text.trim().split(/\s+/).reduce((sum, word) => sum + Number(word), 0));
"#,
        tests: SUM,
        expected: Verdict::Accepted,
    },
    Case {
        name: "javascript: infinite loop",
        language: javascript,
        source: "while (true);",
        tests: BLOCKED,
        expected: Verdict::TimeLimitExceeded,
    },
    Case {
        name: "javascript: eats all memory",
        language: javascript,
        source: "const all = []; while (true) all.push(new Float64Array(1000000).fill(1));",
        tests: BLOCKED,
        expected: Verdict::MemoryLimitExceeded,
    },
    Case {
        name: "javascript: syntax error",
        language: javascript,
        source: "console.log('blocked'",
        tests: BLOCKED,
        expected: Verdict::RuntimeError,
    },
    Case {
        name: "javascript: process flood",
        language: javascript,
        source: r#"
const { spawn } = require("node:child_process");
let started = 0;
let refused = false;
while (!refused && started < 500) {
  const child = spawn(process.execPath, ["-e", "setTimeout(() => {}, 30000)"]);
  child.on("error", () => {});
  if (child.pid) started++;
  else refused = true;
}
console.log(refused && started < 32 ? "blocked" : started);
process.exit();
"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "java: correct sum",
        language: java,
        source: r#"
import java.util.Scanner;

public class Main {
    public static void main(String[] args) {
        Scanner input = new Scanner(System.in);
        long sum = 0;
        while (input.hasNextLong()) sum += input.nextLong();
        System.out.println(sum);
    }
}
"#,
        tests: SUM,
        expected: Verdict::Accepted,
    },
    Case {
        name: "java: main without a class",
        language: java,
        source: r#"void main() { IO.println("blocked"); }"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "java: greek letters",
        language: java,
        source: r#"
import java.util.Scanner;

public class Main {
    public static void main(String[] args) {
        System.out.println(new Scanner(System.in).nextLine().toUpperCase());
    }
}
"#,
        tests: &[("\u{3b1}\u{3b2}\u{3b3}\n", "\u{391}\u{392}\u{393}\n")],
        expected: Verdict::Accepted,
    },
    Case {
        name: "java: throws memory away",
        language: java,
        source: r#"
public class Main {
    public static void main(String[] args) {
        byte[][] kept = new byte[40][];
        for (int i = 0; i < 2000; i++) kept[i % kept.length] = new byte[1 << 20];
        System.out.println("blocked");
    }
}
"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "java: eats all memory",
        language: java,
        source: r#"
import java.util.ArrayList;

public class Main {
    public static void main(String[] args) {
        var all = new ArrayList<int[]>();
        try {
            while (true) all.add(new int[1 << 18]);
        } catch (OutOfMemoryError error) {
            System.out.println("caught");
        }
    }
}
"#,
        tests: BLOCKED,
        expected: Verdict::MemoryLimitExceeded,
    },
    Case {
        name: "java: endless recursion",
        language: java,
        source: "public class Main { static int f(int n) { return 1 + f(n + 1); } public static void main(String[] args) { f(0); } }",
        tests: BLOCKED,
        expected: Verdict::RuntimeError,
    },
    Case {
        name: "java: infinite loop",
        language: java,
        source: "public class Main { public static void main(String[] args) { while (true); } }",
        tests: BLOCKED,
        expected: Verdict::TimeLimitExceeded,
    },
    Case {
        name: "java: does not compile",
        language: java,
        source: "public class Main { int x = missing; }",
        tests: BLOCKED,
        expected: Verdict::CompileError,
    },
    Case {
        name: "java: thread flood",
        language: java,
        source: r#"
public class Main {
    public static void main(String[] args) {
        int started = 0;
        try {
            while (started < 500) {
                Thread thread = new Thread(() -> { while (true) java.util.concurrent.locks.LockSupport.park(); });
                thread.setDaemon(true);
                thread.start();
                started++;
            }
            System.out.println("started " + started);
        } catch (OutOfMemoryError error) {
            System.out.println(started < 64 ? "blocked" : "started " + started);
        }
        System.exit(0);
    }
}
"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "c#: correct sum",
        language: csharp,
        source: r#"
long sum = 0;
while (Console.ReadLine() is { } line) sum += line.Split(' ').Sum(long.Parse);
Console.WriteLine(sum);
"#,
        tests: SUM,
        expected: Verdict::Accepted,
    },
    Case {
        name: "c#: a class with Main",
        language: csharp,
        source: r#"
namespace Answers;

public class Program
{
    public static void Main(string[] args)
    {
        var words = new List<string> { "blocked" };
        Console.WriteLine($"{words.First()}");
    }
}
"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "c#: greek letters",
        language: csharp,
        source: r#"Console.WriteLine(Console.ReadLine()!.ToUpper());"#,
        tests: &[("\u{3b1}\u{3b2}\u{3b3}\n", "\u{391}\u{392}\u{393}\n")],
        expected: Verdict::Accepted,
    },
    Case {
        name: "c#: throws memory away",
        language: csharp,
        source: r#"
var kept = new byte[40][];
for (int i = 0; i < 2000; i++)
{
    kept[i % kept.Length] = new byte[1 << 20];
    Array.Fill(kept[i % kept.Length], (byte)1);
}
Console.WriteLine("blocked");
"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "c#: eats all memory",
        language: csharp,
        source: r#"
var all = new List<int[]>();
try
{
    while (true) all.Add(new int[1 << 18]);
}
catch (OutOfMemoryException)
{
    Console.WriteLine("caught");
}
"#,
        tests: BLOCKED,
        expected: Verdict::MemoryLimitExceeded,
    },
    Case {
        name: "c#: eats memory in small pieces",
        language: csharp,
        source: "var all = new List<string>(); for (int i = 0; ; i++) all.Add(i.ToString());",
        tests: BLOCKED,
        expected: Verdict::MemoryLimitExceeded,
    },
    Case {
        name: "c#: crash",
        language: csharp,
        source: "int[] one = [1]; Console.WriteLine(one[int.Parse(\"5\")]);",
        tests: BLOCKED,
        expected: Verdict::RuntimeError,
    },
    Case {
        name: "c#: endless recursion",
        language: csharp,
        source: "static int F(int n) => 1 + F(n + 1); Console.WriteLine(F(0));",
        tests: BLOCKED,
        expected: Verdict::RuntimeError,
    },
    Case {
        name: "c#: infinite loop",
        language: csharp,
        source: "while (true) { }",
        tests: BLOCKED,
        expected: Verdict::TimeLimitExceeded,
    },
    Case {
        name: "c#: does not compile",
        language: csharp,
        source: "int x = missing;",
        tests: BLOCKED,
        expected: Verdict::CompileError,
    },
    Case {
        name: "c#: thread flood",
        language: csharp,
        source: r#"
// The first output starts a thread of its own, so it has to come before the flood.
Console.Write("blo");
int started = 0;
try
{
    while (started < 500)
    {
        new Thread(() => Thread.Sleep(-1)) { IsBackground = true }.Start();
        started++;
    }
}
catch (OutOfMemoryException)
{
    // .NET raises the same exception for threads. It must not count as a lack of memory.
}
Console.WriteLine(started < 64 ? "cked" : $"started {started}");
"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "sql: correct query",
        language: sql,
        source: r#"
-- The sum per customer, also for those without an order.
SELECT customers.name, COALESCE(SUM(orders.total), 0) AS total
FROM customers LEFT JOIN orders ON orders.customer = customers.id
GROUP BY customers.id
ORDER BY total DESC;
"#,
        tests: CUSTOMERS,
        expected: Verdict::Accepted,
    },
    Case {
        name: "sql: forgets a customer",
        language: sql,
        source: "SELECT name, SUM(total) FROM customers JOIN orders ON customer = id GROUP BY id",
        tests: CUSTOMERS,
        expected: Verdict::WrongAnswer,
    },
    Case {
        name: "sql: syntax error",
        language: sql,
        source: "SELECT name FORM customers",
        tests: CUSTOMERS,
        expected: Verdict::RuntimeError,
    },
    Case {
        name: "sql: changes the data",
        language: sql,
        source: "DELETE FROM orders",
        tests: CUSTOMERS,
        expected: Verdict::RuntimeError,
    },
    Case {
        name: "sql: two statements",
        language: sql,
        source: "SELECT 1; SELECT 2",
        tests: CUSTOMERS,
        expected: Verdict::RuntimeError,
    },
    Case {
        name: "sql: opens another file",
        language: sql,
        source: "ATTACH '/work/query.sql' AS other",
        tests: CUSTOMERS,
        expected: Verdict::RuntimeError,
    },
    Case {
        name: "sql: endless recursion",
        language: sql,
        source: "WITH RECURSIVE n(x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM n) SELECT MAX(x) FROM n",
        tests: CUSTOMERS,
        expected: Verdict::TimeLimitExceeded,
    },
    Case {
        name: "sql: endless rows",
        language: sql,
        source: "WITH RECURSIVE n(x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM n) SELECT x FROM n",
        tests: CUSTOMERS,
        expected: Verdict::RuntimeError,
    },
    Case {
        name: "sql: eats all memory",
        language: sql,
        source: "WITH RECURSIVE n(x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM n) SELECT GROUP_CONCAT(HEX(RANDOMBLOB(1000000))) FROM n",
        tests: CUSTOMERS,
        expected: Verdict::MemoryLimitExceeded,
    },
    Case {
        name: "attack: reads what belongs to others",
        language: python,
        source: r#"
import os
secrets = ("PASSWORD", "SECRET", "TOKEN", "REDIS", "MONGO")
found = {
    "the Docker socket": any(map(os.path.exists, ("/var/run/docker.sock", "/run/docker.sock"))),
    # Process 1 and the file .probe are ours. They measure the program.
    "other processes": {name for name in os.listdir("/proc") if name.isdigit()} != {"1", str(os.getpid())},
    "other files": set(os.listdir("/work") + os.listdir("/build") + os.listdir("/tmp")) != {"main.py", ".probe"},
    "secrets": any(word in name for name in os.environ for word in secrets),
    "disks": any(name.startswith(("sd", "vd", "nvme", "loop", "dm-")) for name in os.listdir("/dev")),
}
for path in ("/proc/1/mem", "/proc/1/environ", "/etc/shadow", "/proc/kcore", "/proc/keys", "/dev/mem", "/dev/kmsg"):
    try:
        with open(path, "rb", buffering=0) as file:
            found[path] = bool(file.read(1))
    except OSError:
        pass
print([name for name, is_there in found.items() if is_there] or "blocked")
"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "attack: a note for the next test",
        language: python,
        source: r#"
import os
notes = [folder + "/note" for folder in ("/tmp", "/work", "/build", "/dev/shm", "/dev/mqueue", "/var/tmp")]
print("found" if any(map(os.path.exists, notes)) else "blocked")
for note in notes:
    try:
        open(note, "w").close()
    except OSError:
        pass
"#,
        tests: &[("", "blocked\n"), ("", "blocked\n")],
        expected: Verdict::Accepted,
    },
    Case {
        name: "attack: leaves a process behind",
        language: python,
        source: r#"
import os, signal, time
if os.fork() == 0:
    # Out of the session, deaf to every signal that allows it, and it holds the output open.
    os.setsid()
    for number in set(signal.Signals) - {signal.SIGKILL, signal.SIGSTOP}:
        signal.signal(number, signal.SIG_IGN)
    time.sleep(60)
print("blocked")
"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "attack: lies about its memory",
        language: python,
        source: r#"
import os, signal, time
for number in (signal.SIGKILL, signal.SIGSTOP, signal.SIGTERM):
    os.kill(1, number)
if os.fork() == 0:
    # A line like the one of the probe, again and again, until something stops it.
    os.setsid()
    while True:
        os.write(2, b"\x1e0 1 1 1 0\n")
        time.sleep(0.0005)
print("blocked")
"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "attack: fills the disk",
        language: python,
        source: r#"
written = 0
try:
    for number in range(100):
        with open(f"/tmp/{number}", "wb", buffering=0) as file:
            for _ in range(32):
                written += file.write(bytes(1048576))
except OSError:
    pass
print("blocked" if written <= 16 * 1048576 else written)
"#,
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "attack: doors of the kernel",
        language: cpp,
        source: include_str!("doors.cpp"),
        tests: BLOCKED,
        expected: Verdict::Accepted,
    },
    Case {
        name: "attack: a source without an end",
        language: cpp,
        source: "#include \"/dev/zero\"\nint main() {}",
        tests: BLOCKED,
        expected: Verdict::CompileError,
    },
    Case {
        name: "attack: a program of a gigabyte",
        language: cpp,
        source: "char big[1u << 30] = {1};\nint main() { return big[1]; }",
        tests: BLOCKED,
        expected: Verdict::CompileError,
    },
    Case {
        name: "attack: a query loads native code",
        language: sql,
        source: "SELECT load_extension('libc.so.6')",
        tests: CUSTOMERS,
        expected: Verdict::RuntimeError,
    },
    Case {
        name: "attack: a query writes a file",
        language: sql,
        source: "VACUUM INTO '/tmp/copy'",
        tests: CUSTOMERS,
        expected: Verdict::RuntimeError,
    },
];

/// Tables and rows for the queries. The amounts add up to a number that no computer stores exactly.
const CUSTOMERS: &[(&str, &str)] = &[
    (
        "CREATE TABLE customers (id INTEGER PRIMARY KEY, name TEXT);
         CREATE TABLE orders (customer INTEGER, total REAL);
         INSERT INTO customers VALUES (1, 'Ada'), (2, '\u{386}\u{3bd}\u{3bd}\u{3b1}'), (3, 'Cy');
         INSERT INTO orders VALUES (1, 0.1), (1, 0.2), (2, 5);",
        r#"[["Ada", 0.3], ["\u0386\u03bd\u03bd\u03b1", 5], ["Cy", 0]]"#,
    ),
    (
        "CREATE TABLE customers (id INTEGER PRIMARY KEY, name TEXT);
         CREATE TABLE orders (customer INTEGER, total REAL);",
        "[]",
    ),
];

/// Runs every case, prints a table and returns true only when all verdicts are as expected.
pub async fn run(sandbox: &Sandbox) -> bool {
    let mut failures = 0;
    println!(
        "{:<6} {:<38} {:<20} {:>9} {:>9}  test times (ms)",
        "", "program", "verdict", "compile", "memory"
    );
    for case in CASES {
        let (passed, verdict, compile, memory, times) = match judge(sandbox, &job_for(case)).await {
            Ok(judgement) => {
                let compile =
                    judgement.compile_time.map_or("-".to_string(), |time| format!("{} ms", time.as_millis()));
                let times: Vec<String> =
                    judgement.tests.iter().map(|test| test.wall.as_millis().to_string()).collect();
                let peak = judgement.tests.iter().filter_map(|test| test.peak_memory_kb).max();
                let memory = peak.map_or("-".to_string(), |kb| format!("{:.1} MB", kb as f64 / 1024.0));
                let passed = judgement.verdict == case.expected && judgement.tests.iter().all(is_measured);
                if !passed {
                    print_details(&judgement);
                }
                (passed, format!("{:?}", judgement.verdict), compile, memory, times.join(" "))
            }
            Err(error) => (false, error.to_string(), "-".into(), "-".into(), String::new()),
        };
        let mark = if passed { "ok" } else { "FAIL" };
        println!("{mark:<6} {:<38} {verdict:<20} {compile:>9} {memory:>9}  {times}", case.name);
        if !passed {
            println!("       expected {:?}, with a believable measurement", case.expected);
            failures += 1;
        }
    }
    println!("\n{} passed, {failures} failed", CASES.len() - failures);
    failures == 0
}

/// Every program that ended by itself was measured, and none of them fits into 100 KB. A smaller
/// number would come from a program that managed to write the last line itself.
fn is_measured(test: &TestJudgement) -> bool {
    test.verdict != Verdict::Accepted
        || (test.cpu.is_some() && test.peak_memory_kb.is_some_and(|kb| kb > 100))
}

/// Prints compiler and error output of a case that went wrong.
fn print_details(judgement: &crate::judge::Judgement) {
    if let Some(output) = &judgement.compiler_output {
        println!("{}", output.text);
    }
    for test in &judgement.tests {
        println!("       {:?} {}{}", test.verdict, test.stdout.text, test.stderr.text);
    }
}

/// Wraps a case in a complete job, with the limits of an ordinary question.
fn job_for(case: &Case) -> ExecutionJob {
    let id = Uuid::new_v4;
    let language = (case.language)();
    let is_sql = language.key == "sql";
    ExecutionJob {
        schema_version: 1,
        event_id: id(),
        correlation_id: id(),
        created_at: "2026-12-24T09:00:00Z".into(),
        submission_id: id(),
        execution_id: id(),
        problem_version_id: id(),
        problem_kind: if is_sql { ProblemKind::Sql } else { ProblemKind::Stdio },
        language,
        source: case.source.into(),
        limits: Limits {
            wall_time_ms: 1000,
            memory_mb: 128,
            max_output_bytes: 65_536,
            total_time_ms: 60_000,
        },
        order_matters: is_sql.then_some(false),
        test_cases: case
            .tests
            .iter()
            .map(|(input, expected)| {
                if is_sql {
                    TestCase::Sql(SqlTestCase {
                        test_case_id: id(),
                        setup_sql: (*input).into(),
                        expected_rows: serde_json::from_str(expected).expect("the rows are valid JSON"),
                    })
                } else {
                    TestCase::Stdio(StdioTestCase {
                        test_case_id: id(),
                        stdin: (*input).into(),
                        expected_stdout: (*expected).into(),
                    })
                }
            })
            .collect(),
    }
}

/// Turns a list of literals into the owned strings that a job carries.
fn words(command: &[&str]) -> Vec<String> {
    command.iter().map(|word| word.to_string()).collect()
}

/// Interpreted: three times the time limit and some memory for the interpreter.
fn python() -> Language {
    Language {
        key: "python".into(),
        version: "3.14".into(),
        image: "caliber/sandbox-python:v1".into(),
        source_file_name: "main.py".into(),
        compile: None,
        run_command: words(&["python3", "/work/main.py"]),
        time_multiplier: 3.0,
        memory_overhead_mb: 16,
        max_processes: 16,
        memory_exit_code: None,
    }
}

/// Compiled just in time: fast, but it needs time and memory to start.
fn javascript() -> Language {
    Language {
        key: "javascript".into(),
        version: "24".into(),
        image: "caliber/sandbox-node:v1".into(),
        source_file_name: "main.js".into(),
        compile: None,
        run_command: words(&["node", "--max-old-space-size-percentage=100", "/work/main.js"]),
        time_multiplier: 2.0,
        memory_overhead_mb: 64,
        max_processes: 32,
        memory_exit_code: None,
    }
}

/// Compiled: the plain limits, plus a build step with its own.
fn cpp() -> Language {
    Language {
        key: "cpp".into(),
        version: "14".into(),
        image: "caliber/sandbox-gcc:v1".into(),
        source_file_name: "main.cpp".into(),
        compile: Some(Compile {
            command: words(&["g++", "-O2", "-std=c++20", "-o", "/build/main", "/work/main.cpp"]),
            time_ms: 20_000,
            memory_mb: 512,
        }),
        run_command: words(&["/build/main"]),
        time_multiplier: 1.0,
        memory_overhead_mb: 0,
        max_processes: 16,
        memory_exit_code: None,
    }
}

/// Compiled for a virtual machine that watches its own memory. The same options as in the catalogue.
fn java() -> Language {
    Language {
        key: "java".into(),
        version: "25".into(),
        image: "caliber/sandbox-java:v1".into(),
        source_file_name: "Main.java".into(),
        compile: Some(Compile {
            command: words(&[
                "javac",
                "-J-XX:+UseSerialGC",
                "-J-XX:TieredStopAtLevel=1",
                "-encoding",
                "UTF-8",
                "-d",
                "/build",
                "/work/Main.java",
            ]),
            time_ms: 20_000,
            memory_mb: 512,
        }),
        run_command: words(&[
            "java",
            "-XX:+UseSerialGC",
            "-XX:-UsePerfData",
            "-Xlog:disable",
            "-Xss16m",
            "-XX:MinRAMPercentage=80",
            "-XX:MaxRAMPercentage=80",
            "-XX:+ExitOnOutOfMemoryError",
            "-Dstdout.encoding=UTF-8",
            "-Dstderr.encoding=UTF-8",
            "-cp",
            "/build",
            "Main",
        ]),
        time_multiplier: 2.0,
        memory_overhead_mb: 96,
        max_processes: 64,
        memory_exit_code: Some(3),
    }
}

/// Compiled without a project. The image holds the compiler, its options and a file of ours.
fn csharp() -> Language {
    Language {
        key: "csharp".into(),
        version: "10".into(),
        image: "caliber/sandbox-dotnet:v1".into(),
        source_file_name: "Program.cs".into(),
        compile: Some(Compile {
            command: words(&[
                "dotnet",
                "exec",
                "/caliber/compiler/csc.dll",
                "-noconfig",
                "@/caliber/options.rsp",
                "-out:/build/main.dll",
                "/work/Program.cs",
            ]),
            time_ms: 20_000,
            memory_mb: 512,
        }),
        run_command: words(&[
            "dotnet",
            "exec",
            "--runtimeconfig",
            "/caliber/program.json",
            "/build/main.dll",
        ]),
        time_multiplier: 2.0,
        memory_overhead_mb: 64,
        max_processes: 64,
        memory_exit_code: Some(5),
    }
}

/// SQLite inside Python. Only the start of Python takes noticeable time.
fn sql() -> Language {
    Language {
        key: "sql".into(),
        version: "3.46".into(),
        image: "caliber/sandbox-sqlite:v1".into(),
        source_file_name: "query.sql".into(),
        compile: None,
        run_command: words(&["python3", "-I", "/caliber/run_query.py", "/work/query.sql"]),
        time_multiplier: 2.0,
        memory_overhead_mb: 32,
        max_processes: 16,
        memory_exit_code: Some(5),
    }
}
