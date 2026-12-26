"""Runs the query of a candidate against the tables of one test (ADR 0020).

The script that creates the tables arrives on the standard input, and the file with the query is
the only argument. The answer goes to the standard output: a line with the names of the columns,
then a line per row, each of them a JSON array. The expected rows never come in here.
"""

import json
import math
import sqlite3
import sys

# The runner knows this code: the author made a mistake, and not the candidate.
SETUP_FAILED = 3
# The language catalogue knows this one.
OUT_OF_MEMORY = 5

# All that a reading query needs. Changing data, other files and settings are none of it.
READING = {
    sqlite3.SQLITE_SELECT,
    sqlite3.SQLITE_READ,
    sqlite3.SQLITE_FUNCTION,
    sqlite3.SQLITE_RECURSIVE,
}


def allow(action, *_details):
    """SQLite asks this while it reads the query, so a forbidden one never starts."""
    return sqlite3.SQLITE_OK if action in READING else sqlite3.SQLITE_DENY


def plain(value):
    """Only numbers, texts and NULL can be compared."""
    if isinstance(value, bytes):
        raise ValueError("The result holds binary data. Only numbers, texts and NULL can be compared.")
    if isinstance(value, float) and math.isinf(value):
        raise ValueError("The result holds a number that is too large.")
    return value


def answer(database, query):
    """Prints row by row, so a huge result meets the output limit and not the memory limit."""
    result = database.execute(query)
    if result.description is None:
        raise ValueError("This is not a query. Write one SELECT.")
    print(json.dumps([column[0] for column in result.description], ensure_ascii=False))
    for row in result:
        print(json.dumps([plain(value) for value in row], ensure_ascii=False))


def explain(error):
    """The words of SQLite, except where they would not help."""
    if getattr(error, "sqlite_errorcode", None) == sqlite3.SQLITE_AUTH:
        return "Only a query that reads the tables is allowed."
    return str(error)


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    # Without its own transactions, Python sends nothing that we did not write.
    database = sqlite3.connect(":memory:", isolation_level=None)
    database.text_factory = lambda text: text.decode("utf-8", "replace")
    try:
        # The disk is read-only, so everything that is too big for a sort stays in memory as well.
        database.executescript("PRAGMA temp_store = MEMORY;")
        database.executescript(sys.stdin.buffer.read().decode("utf-8"))
    except (sqlite3.Error, sqlite3.Warning, ValueError) as error:
        print(f"The tables could not be created: {error}", file=sys.stderr)
        return SETUP_FAILED

    database.set_authorizer(allow)
    try:
        with open(sys.argv[1], encoding="utf-8") as file:
            answer(database, file.read())
    except (sqlite3.Error, sqlite3.Warning, ValueError) as error:
        sys.stdout.flush()
        print(explain(error), file=sys.stderr)
        return 1
    except MemoryError:
        return OUT_OF_MEMORY
    return 0


if __name__ == "__main__":
    sys.exit(main())
