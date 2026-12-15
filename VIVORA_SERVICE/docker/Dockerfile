# VIVORA — imagem da API (ADR-0016). Contexto de build: VIVORA_SERVICE/
# Multi-stage: o SDK publica em Release; só o runtime ASP.NET entra na imagem final.
# Segredos nunca entram na imagem — o aplicativo lê chave, SMTP e seed do ambiente (ADR-0016 item 5).

FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
WORKDIR /src

# Camada de pacotes: só os csproj e as propriedades do build. Invalida quando eles mudam,
# não quando o código muda. Os projetos de teste ficam fora da imagem.
COPY Directory.Build.props global.json ./
COPY src/Api/Vivora.Api.csproj src/Api/
COPY src/Application/Vivora.Application.csproj src/Application/
COPY src/Domain/Vivora.Domain.csproj src/Domain/
COPY src/Infrastructure/Vivora.Infrastructure.csproj src/Infrastructure/
RUN dotnet restore src/Api/Vivora.Api.csproj

COPY src/ src/
RUN dotnet publish src/Api/Vivora.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# curl é o probe de saúde do compose (GET /api/health); a imagem base não traz o binário.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish ./

# Menor privilégio: o processo não roda como root (princípio da segurança do projeto).
RUN useradd --no-create-home appuser && chown -R appuser:appuser /app
USER appuser

# A porta interna é a mesma publicada no compose — nenhuma reescrita de caminho.
ENV ASPNETCORE_URLS=http://0.0.0.0:5000
EXPOSE 5000

ENTRYPOINT ["dotnet", "Vivora.Api.dll"]
