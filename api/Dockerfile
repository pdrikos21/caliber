# The api. The first stage compiles, the second one holds only the result and the runtime.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
# The cache keeps the packages between two builds, so only the first one is slow.
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/Caliber.Api -c Release -o /app --nologo

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# A user without rights, prepared by the image of Microsoft.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Caliber.Api.dll"]
