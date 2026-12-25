# Sandbox image for Java. It holds the JDK of Eclipse Temurin and nothing of ours.
FROM eclipse-temurin:25-jdk-noble

RUN mkdir /work /build && chown 10001:10001 /build

USER 10001:10001
WORKDIR /work
