"""Finds solutions that share more than chance explains.

The method is the one of well-known tools such as MOSS: every solution becomes the set of all its
short runs of tokens, and two solutions are as similar as the shorter one is contained in the
longer one. So it does not help to move functions around or to add code that does nothing.
"""

from array import array
from collections import Counter
from collections.abc import Iterable, Iterator, Sequence
from dataclasses import dataclass
from itertools import combinations

from .tokens import Token, tokenise

# Tokens in a row that have to be the same. Fewer would find "for i in range" in everybody's code.
RUN = 7
# Runs of its own that a solution needs. With fewer, two honest people easily write the same.
MIN_RUNS = 25
# Nobody reads more pairs than this. The most similar ones come first.
MAX_PAIRS = 200

Lines = list[tuple[int, int]]


@dataclass(frozen=True, slots=True)
class Pair:
    """Two solutions that are similar."""

    first: int
    second: int
    # How much of the shorter solution is in the longer one, without looking at names.
    percent: int
    # The same with the names as they were written. Close to the other value means: copied as it is.
    percent_with_names: int
    # The lines that they share, from and to.
    first_lines: Lines
    second_lines: Lines


@dataclass(frozen=True, slots=True)
class Comparison:
    """What came out for all solutions of one question in one language."""

    # The most similar pairs first, at most MAX_PAIRS.
    pairs: list[Pair]
    # All pairs that reach the percentage, also those that are not in the list.
    pair_count: int
    # Solutions with too little of their own to say anything about them.
    too_short: list[int]


class _Solution:
    """One solution, prepared once and then compared with all the others."""

    def __init__(self, tokens: Sequence[Token]) -> None:
        self.tokens = tokens
        self.shapes = _runs([token.shape for token in tokens])
        # The runs that say something, each one with a number, see _numbered.
        self.own: frozenset[int] = frozenset()

    def without(self, runs: set[int]) -> None:
        """Forgets runs that say nothing, for example those of the code that everybody was given."""
        numbered = zip(_numbered(self.shapes), self.shapes, strict=True)
        self.own = frozenset(number for number, run in numbered if run not in runs)

    def names(self) -> set[int]:
        """The same runs with the names as they were written."""
        names = _runs([token.text for token in self.tokens])
        both = zip(_numbered(self.shapes), _numbered(names), strict=True)
        return {name for shape, name in both if shape in self.own}

    def lines_of(self, shared: frozenset[int]) -> Lines:
        """The lines of the shared runs. Lines without code between two of them belong to them."""
        starts = [start for start, run in enumerate(_numbered(self.shapes)) if run in shared]
        marked = {token.line for start in starts for token in self.tokens[start : start + RUN]}
        lines: Lines = []
        is_open = False
        for line in sorted({token.line for token in self.tokens}):
            if line in marked:
                lines.append((lines.pop()[0], line) if is_open else (line, line))
            is_open = line in marked
        return lines


def _runs(words: Sequence[str]) -> array[int]:
    """One number for every run, in the order of the program. Equal runs have equal numbers."""
    return array("q", (hash(tuple(words[start : start + RUN])) for start in range(len(words) - RUN + 1)))


def _numbered(runs: Iterable[int]) -> Iterator[int]:
    """
    The same runs, but the second one of its kind differs from the first one. So a program with
    three equal loops shares only one of them with a program that has one.
    """
    count: Counter[int] = Counter()
    for run in runs:
        yield hash((run, count[run]))
        count[run] += 1


def _percent(shared: int, first: int, second: int) -> int:
    """Rounded down, so 100 really means all of it."""
    return 100 * shared // max(1, min(first, second))


def compare(sources: Sequence[str], language_key: str, starter_code: str, at_least: int) -> Comparison:
    """Compares every solution with every other one."""
    solutions = [_Solution(tokenise(source, language_key)) for source in sources]

    # What everybody was given says nothing. What many people wrote does count: when a solution
    # leaks, most of them can have the same one, and that must not hide it.
    given = set(_Solution(tokenise(starter_code, language_key)).shapes)
    for solution in solutions:
        solution.without(given)

    long_enough = [index for index, solution in enumerate(solutions) if len(solution.own) >= MIN_RUNS]
    found: list[tuple[int, int, int]] = []
    for first, second in combinations(long_enough, 2):
        one, other = solutions[first].own, solutions[second].own
        percent = _percent(len(one & other), len(one), len(other))
        if percent >= at_least:
            found.append((percent, first, second))
    found.sort(key=lambda pair: (-pair[0], pair[1], pair[2]))

    pairs = [_describe(first, second, percent, solutions) for percent, first, second in found[:MAX_PAIRS]]
    too_short = sorted(set(range(len(solutions))) - set(long_enough))
    return Comparison(pairs, len(found), too_short)


def _describe(first: int, second: int, percent: int, solutions: Sequence[_Solution]) -> Pair:
    """Adds what a person wants to know about a pair, only for the pairs that somebody will see."""
    one, other = solutions[first], solutions[second]
    shared = one.own & other.own
    one_names, other_names = one.names(), other.names()
    return Pair(
        first=first,
        second=second,
        percent=percent,
        percent_with_names=_percent(len(one_names & other_names), len(one_names), len(other_names)),
        first_lines=one.lines_of(shared),
        second_lines=other.lines_of(shared),
    )
