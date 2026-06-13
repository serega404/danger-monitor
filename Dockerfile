FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY DangerMonitor.slnx ./
COPY DangerMonitor.Api/DangerMonitor.Api.csproj DangerMonitor.Api/
COPY DangerMonitor.Tests/DangerMonitor.Tests.csproj DangerMonitor.Tests/
RUN dotnet restore DangerMonitor.slnx
COPY . .
RUN dotnet publish DangerMonitor.Api/DangerMonitor.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "DangerMonitor.Api.dll"]
