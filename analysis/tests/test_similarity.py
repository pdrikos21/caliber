"""Copies are found, and honest solutions of the same question are left alone."""

from caliber_analysis.similarity import MAX_PAIRS, compare

ORIGINAL = """import sys
def longest(days):
    best = 0
    current = 0
    for day in days:
        if day == 1:
            current += 1
            if current > best:
                best = current
        else:
            current = 0
    return best
n = int(input())
days = list(map(int, input().split()))
print(longest(days))
"""

RENAMED = """# all my own work
import sys

def solve(xs):
    m = 0
    c = 0
    for x in xs:

        # one more
        if x == 1:
            c += 1
            if c > m:
                m = c
        else:
            c = 0
    return m

k = int(input())
arr = list(map(int, input().split()))
print(solve(arr))
"""

EXTRA = """
def helper(q, w):
    total = 0
    while q > 0:
        total += q % 10
        q //= 10
    return total
"""

# Five more people, who had the same question and ideas of their own.
OTHERS = [
    """n = int(input())
data = input().split()
streak = best = 0
for value in data:
    streak = streak + 1 if value == "1" else 0
    best = max(best, streak)
print(best)
""",
    """input()
print(max(len(run) for run in "".join(input().split()).split("0")))
""",
    """n = int(input())
a = [int(x) for x in input().split()]
res = 0
i = 0
while i < n:
    if a[i] == 1:
        j = i
        while j < n and a[j] == 1:
            j += 1
        res = max(res, j - i)
        i = j
    else:
        i += 1
print(res)
""",
    """def main():
    n = int(input())
    days = list(map(int, input().split()))
    longest = 0
    count = 0
    for d in days:
        if d == 1:
            count += 1
        else:
            count = 0
        longest = max(longest, count)
    print(longest)

main()
""",
    """from itertools import groupby
n = int(input())
days = list(map(int, input().split()))
best = 0
for key, group in groupby(days):
    if key == 1:
        best = max(best, len(list(group)))
print(best)
""",
]


def test_new_names_and_comments_do_not_hide_a_copy() -> None:
    [pair] = compare([ORIGINAL, RENAMED], "python", "", 70).pairs
    assert pair.percent == 100
    # Only the words of the language are still the same. That tells a copy from a copy with new names.
    assert pair.percent_with_names < 30
    # Everything is shared, also across the empty line and the comment inside the function.
    assert pair.first_lines == [(1, 15)]
    assert pair.second_lines == [(2, 20)]


def test_code_that_does_nothing_and_another_order_do_not_help() -> None:
    [pair] = compare([ORIGINAL, EXTRA + ORIGINAL], "python", "", 70).pairs
    assert (pair.percent, pair.percent_with_names) == (100, 100)
    assert pair.second_lines == [(8, 22)]


def test_honest_solutions_stay_below_the_usual_limit() -> None:
    everybody = [ORIGINAL, RENAMED, *OTHERS]
    [pair] = compare(everybody, "python", "", 70).pairs
    assert (pair.first, pair.second) == (0, 1)
    # Far below it, so there is room between chance and a copy.
    honest = compare([ORIGINAL, *OTHERS], "python", "", 1).pairs
    assert max(pair.percent for pair in honest) < 60


def test_the_code_that_everybody_was_given_does_not_count() -> None:
    assert compare([ORIGINAL, ORIGINAL], "python", "", 70).pair_count == 1
    given = compare([ORIGINAL + "x = 1\n", ORIGINAL + "y = 2\n"], "python", ORIGINAL, 70)
    assert (given.pair_count, given.too_short) == (0, [0, 1])


def test_a_solution_that_leaked_to_most_people_is_found() -> None:
    result = compare([ORIGINAL, RENAMED, ORIGINAL, RENAMED, *OTHERS[:2]], "python", "", 70)
    assert result.pair_count == 6
    assert {pair.percent for pair in result.pairs} == {100}


def test_a_short_solution_proves_nothing() -> None:
    result = compare(["print(sum(map(int, input().split())))"] * 2, "python", "", 1)
    assert (result.pairs, result.too_short) == ([], [0, 1])


def test_repeating_the_same_lines_does_not_make_two_programs_equal() -> None:
    loop = "for i in range(3):\n    if i > 1:\n        print(i, i + 1, i * 2, i // 3)\n"
    # The other one has the loop once, and then something else.
    [pair] = compare([loop * 5, loop + ORIGINAL], "python", "", 1).pairs
    assert pair.percent < 40


def test_a_long_list_is_cut_and_says_so() -> None:
    result = compare([ORIGINAL] * 21, "python", "", 100)
    assert result.pair_count == 210
    assert len(result.pairs) == MAX_PAIRS
