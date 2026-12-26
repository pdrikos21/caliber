"""Turns source code into the tokens that matter for a comparison.

Spaces, comments and the names that somebody chose are the first things that change in a copy, so
none of them survives here. Every pattern reads a character once and never goes back, because the
source comes from strangers and must not be able to keep the service busy.
"""

import re
from dataclasses import dataclass

# More than any solution of a question needs. The rest of a longer source is ignored.
MAX_TOKENS = 3000

_C_COMMENT = r"//[^\n]*|/\*(?:[\s\S]*?\*/|[\s\S]*)"
# A text that nobody closed ends with its line. Without this rule, one quote would hide the rest.
_TEXT = r'"(?:[^"\\\n]|\\.)*"?' + r"|'(?:[^'\\\n]|\\.)*'?"
_REST = r"|(?P<number>\d[\w.]*)|(?P<word>\w+)|(?P<sign>[^\s\w])"

_C_LIKE = re.compile(rf"(?P<comment>{_C_COMMENT})|(?P<text>`(?:[^`\\]|\\[\s\S])*`?|{_TEXT}){_REST}")
_PYTHON = re.compile(
    r"(?P<comment>#[^\n]*)"
    r'|(?P<text>"""(?:[\s\S]*?"""|[\s\S]*)'
    r"|'''(?:[\s\S]*?'''|[\s\S]*)"
    rf"|{_TEXT}){_REST}"
)
_SQL = re.compile(
    r"(?P<comment>--[^\n]*|/\*(?:[\s\S]*?\*/|[\s\S]*))"
    # Two quotes inside a text mean one, and a text may have several lines.
    rf"|(?P<text>'(?:[^']|'')*'?){_REST}"
)

# Words that belong to the language. They are its skeleton, so they stay as they are.
_C_WORDS = """
    auto break case char const continue default do double else enum extern float for goto if int
    long return short signed sizeof static struct switch typedef union unsigned void while bool
    true false null
"""
_WORDS = {
    "c": _C_WORDS + "NULL printf scanf malloc free",
    "cpp": _C_WORDS
    + """catch class constexpr delete namespace new nullptr operator private protected public
    template this throw try using virtual std vector map set string cin cout sort push_back""",
    "java": _C_WORDS
    + """abstract boolean byte catch class extends final finally implements import instanceof
    interface new package private protected public record super this throw throws try var yield""",
    "csharp": _C_WORDS
    + """as async await base byte catch class decimal delegate dynamic finally foreach in
    interface internal is lock namespace new object out override params private protected public
    readonly record ref sealed string this throw try using var virtual when where yield""",
    "javascript": """async await break case catch class const continue default delete do else export
    extends false finally for from function if import in instanceof let new null of return static
    super switch this throw true try typeof undefined var void while yield""",
    "python": """False None True and as assert async await break class continue def del elif else
    except finally for from global if import in is lambda nonlocal not or pass raise return try
    while with yield abs all any dict enumerate input int len list map max min open print range
    reversed set sorted str sum tuple zip""",
    "sql": """all and as asc avg between by case count cross delete desc distinct else end except
    exists from full group having in inner insert intersect into is join left like limit max min
    not null offset on or order outer over partition recursive right row_number select set sum
    then union update using values when where with""",
}
_KEYWORDS = {key: frozenset(words.split()) for key, words in _WORDS.items()}


@dataclass(frozen=True, slots=True)
class Token:
    """One piece of source code."""

    # What kind of piece it is. Every name looks the same here, and so does every number.
    shape: str
    # The piece as it was written.
    text: str
    # The first line is 1.
    line: int


def tokenise(source: str, language_key: str) -> list[Token]:
    """Splits a source into tokens. A language that is not known yet is read like C."""
    pattern = {"python": _PYTHON, "sql": _SQL}.get(language_key, _C_LIKE)
    keywords = _KEYWORDS.get(language_key, frozenset())
    ignores_case = language_key == "sql"
    tokens: list[Token] = []
    line, seen = 1, 0
    for match in pattern.finditer(source):
        line += source.count("\n", seen, match.start())
        seen = match.start()
        kind, text = match.lastgroup, match.group()
        if kind == "comment":
            continue
        if kind == "word":
            text = text.lower() if ignores_case else text
            shape = text if text in keywords else "name"
        elif kind == "sign":
            shape = text
        else:
            shape = str(kind)
        tokens.append(Token(shape, text, line))
        if len(tokens) == MAX_TOKENS:
            break
    return tokens
