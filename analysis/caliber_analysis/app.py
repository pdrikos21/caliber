"""The door to the comparison. Only the api can reach it, through a network of their own."""

from threading import Lock
from typing import Annotated, Literal
from uuid import UUID

from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, ConfigDict, Field
from pydantic.alias_generators import to_camel

from .similarity import MAX_PAIRS, Lines, compare

Source = Annotated[str, Field(max_length=65_536)]


class Message(BaseModel):
    """The names of the contracts are in camelCase, and an unknown field is an error."""

    model_config = ConfigDict(alias_generator=to_camel, extra="forbid", validate_by_name=True)


class Submission(Message):
    """One solution. Whose it is, only the api knows."""

    submission_id: UUID
    source: Annotated[Source, Field(min_length=1)]


class SimilarityRequest(Message):
    """See contracts/schemas/similarity-request.v1.schema.json."""

    schema_version: Literal[1]
    language_key: Annotated[str, Field(pattern="^[a-z][a-z0-9]{0,19}$")]
    starter_code: Source
    at_least_percent: Annotated[int, Field(ge=1, le=100)]
    submissions: Annotated[list[Submission], Field(min_length=2, max_length=200)]


class SimilarPair(Message):
    """Two solutions that share more than the request allows, and the lines that they share."""

    first_id: UUID
    second_id: UUID
    percent: int
    percent_with_names: int
    first_lines: Lines
    second_lines: Lines


class SimilarityReport(Message):
    """See contracts/schemas/similarity-report.v1.schema.json."""

    schema_version: Literal[1] = 1
    pairs: Annotated[list[SimilarPair], Field(max_length=MAX_PAIRS)]
    pair_count: int
    too_short_ids: list[UUID]


# Nobody browses this service, so it does not describe itself.
app = FastAPI(title="Caliber analysis", openapi_url=None)

# A comparison keeps one processor busy. Two at once would only both take twice as long.
_one_at_a_time = Lock()


@app.get("/health")
def health() -> str:
    """Docker asks here whether the service is alive."""
    return "Healthy"


@app.post("/similarity")
def similarity(request: SimilarityRequest) -> SimilarityReport:
    """Compares the solutions of one question in one language."""
    ids = [submission.submission_id for submission in request.submissions]
    if len(set(ids)) != len(ids):
        raise HTTPException(422, "Every submission can be in the request only once.")
    with _one_at_a_time:
        found = compare(
            [submission.source for submission in request.submissions],
            request.language_key,
            request.starter_code,
            request.at_least_percent,
        )
    return SimilarityReport(
        pairs=[
            SimilarPair(
                first_id=ids[pair.first],
                second_id=ids[pair.second],
                percent=pair.percent,
                percent_with_names=pair.percent_with_names,
                first_lines=pair.first_lines,
                second_lines=pair.second_lines,
            )
            for pair in found.pairs
        ],
        pair_count=found.pair_count,
        too_short_ids=[ids[index] for index in found.too_short],
    )
