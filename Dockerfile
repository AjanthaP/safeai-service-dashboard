FROM node:20-bookworm-slim AS web
WORKDIR /build/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /build
COPY OpsDashboard.sln ./
COPY src/ src/
COPY tests/ tests/
COPY data/ data/
COPY --from=web /build/src/OpsDashboard.Api/wwwroot/ src/OpsDashboard.Api/wwwroot/
RUN dotnet restore OpsDashboard.sln
RUN dotnet test OpsDashboard.sln -c Release --no-restore
RUN dotnet publish src/OpsDashboard.Api -c Release --no-restore -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /publish/ ./
ENV ConnectionStrings__Default="Data Source=/tmp/opsdashboard.db"
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "OpsDashboard.Api.dll"]
