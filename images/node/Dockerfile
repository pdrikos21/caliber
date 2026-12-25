# Sandbox image for JavaScript. It holds Node.js and nothing of ours.
FROM node:24-trixie-slim

RUN mkdir /work /build && chown 10001:10001 /build

USER 10001:10001
WORKDIR /work
