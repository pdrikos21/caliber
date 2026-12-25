# Sandbox image for C#. The first stage is only there to take the compiler out of the SDK, because
# "dotnet build" would need a project, a writable disk and several times as long.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS sdk
RUN mkdir -p /caliber/ref \
 && cp -r /usr/share/dotnet/sdk/*/Roslyn/bincore /caliber/compiler \
 && cp /usr/share/dotnet/packs/Microsoft.NETCore.App.Ref/*/ref/net10.0/*.dll /caliber/ref/
COPY Prelude.cs program.json options.rsp /caliber/
# One line per library, so a program can use everything that belongs to .NET itself.
RUN ls /caliber/ref/*.dll | sed 's/^/-reference:/' >> /caliber/options.rsp

FROM mcr.microsoft.com/dotnet/runtime:10.0
COPY --from=sdk /caliber /caliber

# 1. The disk is read-only and nobody debugs here, so .NET must not prepare for a debugger.
# 2. The same numbers and dates everywhere, and no search for the languages of the system.
# 3. A signal at the first lack of memory. Prelude.cs turns it into an exit code.
ENV DOTNET_EnableDiagnostics=0 \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 \
    DOTNET_GCBreakOnOOM=1

RUN mkdir /work /build && chown 10001:10001 /build

USER 10001:10001
WORKDIR /work
