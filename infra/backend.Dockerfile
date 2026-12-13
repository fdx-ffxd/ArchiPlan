FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY backend/Directory.Build.props backend/
COPY backend/ArchBudget.sln backend/
COPY backend/src/ArchBudget.Domain/ArchBudget.Domain.csproj backend/src/ArchBudget.Domain/
COPY backend/src/ArchBudget.Application/ArchBudget.Application.csproj backend/src/ArchBudget.Application/
COPY backend/src/ArchBudget.Infrastructure/ArchBudget.Infrastructure.csproj backend/src/ArchBudget.Infrastructure/
COPY backend/src/ArchBudget.WebApi/ArchBudget.WebApi.csproj backend/src/ArchBudget.WebApi/

RUN dotnet restore backend/src/ArchBudget.WebApi/ArchBudget.WebApi.csproj

COPY backend/src/ backend/src/
RUN dotnet publish backend/src/ArchBudget.WebApi/ArchBudget.WebApi.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# Native fontconfig + standard metric-compatible sans/mono fonts required by QuestPDF / SkiaSharp on Linux
RUN apt-get update \
    && apt-get install -y --no-install-recommends libfontconfig1 fontconfig fonts-liberation fonts-dejavu-core \
    && fc-cache -f \
    && rm -rf /var/lib/apt/lists/*

EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ArchBudget.WebApi.dll"]
