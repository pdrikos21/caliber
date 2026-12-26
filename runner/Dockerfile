# Builds and unit-tests the runner, so Rust is not needed on the host.
FROM rust:1.97-slim-trixie AS build
WORKDIR /app
COPY Cargo.toml Cargo.lock build.rs ./
COPY probe ./probe
COPY src ./src
# The cache mounts keep downloaded crates and compiled dependencies between builds.
RUN --mount=type=cache,target=/usr/local/cargo/registry \
    --mount=type=cache,target=/app/target \
    cargo test --release --locked \
 && cargo build --release --locked \
 && cp target/release/caliber-runner /caliber-runner

FROM debian:trixie-slim
COPY --from=build /caliber-runner /usr/local/bin/caliber-runner
ENTRYPOINT ["caliber-runner"]
