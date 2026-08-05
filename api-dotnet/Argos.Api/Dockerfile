# Build multi-stage: la imagen final no lleva el SDK ni el codigo fuente.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copiar solo los csproj primero: la capa de restore se cachea y no se
# invalida cada vez que cambia una linea de codigo.
COPY Argos.sln .
COPY Argos.Domain/*.csproj          Argos.Domain/
COPY Argos.Application/*.csproj     Argos.Application/
COPY Argos.Infrastructure/*.csproj  Argos.Infrastructure/
COPY Argos.Api/*.csproj             Argos.Api/
COPY Argos.Tests/*.csproj           Argos.Tests/
RUN dotnet restore Argos.Api/Argos.Api.csproj

COPY . .
RUN dotnet publish Argos.Api/Argos.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
RUN adduser --disabled-password --gecos "" --uid 1001 argos
COPY --from=build --chown=argos:argos /app/publish .
USER argos
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
HEALTHCHECK --interval=15s --timeout=3s --start-period=20s --retries=3 \
  CMD ["dotnet", "--info"]
ENTRYPOINT ["dotnet", "Argos.Api.dll"]
