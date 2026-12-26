# Compares solutions. The first stage installs the packages and tests the service, the second one
# holds only what runs.
FROM python:3.14-slim-trixie AS build
WORKDIR /app
COPY requirements.txt requirements-test.txt ./
# The cache keeps the packages between two builds, so only the first one is slow.
RUN --mount=type=cache,target=/root/.cache/pip \
    python -m venv /venv \
 && /venv/bin/pip install --disable-pip-version-check --no-deps -r requirements.txt \
 && python -m venv /test \
 && /test/bin/pip install --disable-pip-version-check -r requirements-test.txt
COPY . .
RUN /test/bin/mypy . && /test/bin/pytest -q

FROM python:3.14-slim-trixie
WORKDIR /app
ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1
COPY --from=build /venv /venv
COPY caliber_analysis ./caliber_analysis
# A user without rights and without a name. The service owns no file and writes none.
USER 10001:10001
EXPOSE 8000
CMD ["/venv/bin/uvicorn", "caliber_analysis.app:app", "--host", "0.0.0.0", "--port", "8000", "--no-access-log", "--no-server-header"]
