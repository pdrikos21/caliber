"""The door: the words of the contract, and nothing else."""

from typing import Any
from uuid import uuid4

from fastapi.testclient import TestClient

from caliber_analysis.app import app

from .test_similarity import ORIGINAL, RENAMED

client = TestClient(app)


def request(*sources: str) -> dict[str, Any]:
    return {
        "schemaVersion": 1,
        "languageKey": "python",
        "starterCode": "",
        "atLeastPercent": 70,
        "submissions": [{"submissionId": str(uuid4()), "source": source} for source in sources],
    }


def test_the_answer_has_the_fields_of_the_contract() -> None:
    message = request(ORIGINAL, RENAMED, "print(1)")
    first, second, short = [entry["submissionId"] for entry in message["submissions"]]
    answer = client.post("/similarity", json=message)
    assert answer.status_code == 200
    report = answer.json()
    names = report["pairs"][0].pop("percentWithNames")
    assert 0 < names < 30
    assert report == {
        "schemaVersion": 1,
        "pairs": [
            {
                "firstId": first,
                "secondId": second,
                "percent": 100,
                "firstLines": [[1, 15]],
                "secondLines": [[2, 20]],
            }
        ],
        "pairCount": 1,
        "tooShortIds": [short],
    }


def test_a_message_that_breaks_the_contract_is_refused() -> None:
    valid = request(ORIGINAL, RENAMED)
    twice = [valid["submissions"][0]] * 2
    for change in (
        {"schemaVersion": 2},
        {"submissions": valid["submissions"][:1]},
        {"submissions": twice},
        {"atLeastPercent": 0},
        {"languageKey": "C++"},
        {"candidateName": "Eleni"},
    ):
        assert client.post("/similarity", json=valid | change).status_code == 422, change


def test_it_is_alive_and_describes_itself_to_nobody() -> None:
    assert client.get("/health").status_code == 200
    assert client.get("/docs").status_code == 404
    assert client.get("/openapi.json").status_code == 404
