# Sandbox image for Python. It holds an interpreter and nothing of ours.
FROM python:3.14-slim-trixie

# /work holds the source (always read-only for candidate code).
# /build holds compiler output. A new Docker volume copies this owner.
RUN mkdir /work /build && chown 10001:10001 /build

ENV PYTHONDONTWRITEBYTECODE=1 PYTHONUNBUFFERED=1
USER 10001:10001
WORKDIR /work
