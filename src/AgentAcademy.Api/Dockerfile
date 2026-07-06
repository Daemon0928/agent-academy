# Multi-stage build: client -> API -> runtime image serving both
FROM node:24-alpine AS client-build
WORKDIR /client
COPY client/package*.json ./
RUN npm ci
COPY client/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api-build
WORKDIR /src
COPY AgentAcademy.slnx ./
COPY src/ src/
COPY tests/ tests/
RUN dotnet restore AgentAcademy.slnx
RUN dotnet publish src/AgentAcademy.Api/AgentAcademy.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=api-build /app/publish .
COPY --from=client-build /client/dist ./wwwroot
# Bake the course content into the image so a bind-mount-less deploy (e.g. Fly.io) has a
# curriculum to sync on startup. Local docker-compose overrides this with a read-only mount.
COPY content/ ./content/
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "AgentAcademy.Api.dll"]
