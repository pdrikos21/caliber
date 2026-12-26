"""What counts in a program, and what a copy may change without hiding anything."""

import time

import pytest

from caliber_analysis.tokens import MAX_TOKENS, tokenise


def shapes(source: str, language: str = "python") -> str:
    return " ".join(token.shape for token in tokenise(source, language))


def test_names_numbers_texts_and_comments_do_not_matter() -> None:
    assert shapes("total = 1  # start") == "name = number"
    assert shapes("x=27") == shapes("total = 1  # start")
    assert shapes("print('a', \"b\")") == "print ( text , text )"


@pytest.mark.parametrize(
    ("language", "source", "expected"),
    [
        ("python", '"""a\nb""" if x', "text if name"),
        ("cpp", "/* a\n b */ int x; // end", "int name ;"),
        ("csharp", "var x = 'a';", "var name = text ;"),
        ("javascript", "const s = `a ${b}\n`;", "const name = text ;"),
        ("sql", "SELECT Name FROM t WHERE a = 'it''s' -- end", "select name from name where name = text"),
        ("rust", "let x = 1;", "name name = number ;"),
    ],
)
def test_every_language_has_its_own_comments_and_texts(language: str, source: str, expected: str) -> None:
    assert shapes(source, language) == expected


def test_a_token_knows_its_line() -> None:
    tokens = tokenise('a\n\n"""x\ny"""\nb', "python")
    assert [(token.text[:3], token.line) for token in tokens] == [("a", 1), ('"""', 3), ("b", 5)]


def test_an_open_quote_hides_only_its_own_line() -> None:
    assert shapes("x = 'open\ny = 1") == "name = text name = number"


def test_an_endless_source_is_cut() -> None:
    assert len(tokenise("x " * (MAX_TOKENS * 2), "python")) == MAX_TOKENS


@pytest.mark.parametrize("piece", ["/*", '"', '\\"', "'''", "`${", "a", "1.", "''", '"\\', "\n"])
@pytest.mark.parametrize("language", ["python", "cpp", "sql"])
def test_no_source_keeps_the_service_busy(piece: str, language: str) -> None:
    started = time.monotonic()
    tokenise(piece * (65_536 // len(piece)), language)
    assert time.monotonic() - started < 1
