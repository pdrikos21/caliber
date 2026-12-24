# Sandbox image for C and C++. Debian trixie ships GCC 14.
FROM debian:trixie-slim

RUN apt-get update \
 && apt-get install -y --no-install-recommends gcc g++ libc6-dev \
 && rm -rf /var/lib/apt/lists/*

RUN mkdir /work /build && chown 10001:10001 /build

USER 10001:10001
WORKDIR /work
