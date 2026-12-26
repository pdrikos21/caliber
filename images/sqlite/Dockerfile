# Sandbox image for SQL. SQLite is part of Python, and run_query.py is all that we add.
FROM python:3.14-slim-trixie

COPY run_query.py /caliber/run_query.py

RUN mkdir /work /build && chown 10001:10001 /build

USER 10001:10001
WORKDIR /work
