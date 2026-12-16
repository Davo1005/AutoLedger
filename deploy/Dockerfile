FROM node:24.24.0-bookworm-slim AS web
WORKDIR /web
COPY web/package*.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0.402 AS build
WORKDIR /source
COPY src/ src/
RUN dotnet restore src/AutoLedger.Api/AutoLedger.Api.csproj --locked-mode
RUN dotnet publish src/AutoLedger.Api/AutoLedger.Api.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
WORKDIR /app
COPY --from=build /app/ ./
COPY --from=web /web/dist/ ./wwwroot/
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys && chown -R app:app /home/app/.aspnet
USER app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet","AutoLedger.Api.dll"]
