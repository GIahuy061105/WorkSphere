FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/WorkSphere.Domain/WorkSphere.Domain.csproj", "src/WorkSphere.Domain/"]
COPY ["src/WorkSphere.Application/WorkSphere.Application.csproj", "src/WorkSphere.Application/"]
COPY ["src/WorkSphere.Infrastructure/WorkSphere.Infrastructure.csproj", "src/WorkSphere.Infrastructure/"]
COPY ["src/WorkSphere.API/WorkSphere.API.csproj", "src/WorkSphere.API/"]
RUN dotnet restore "src/WorkSphere.API/WorkSphere.API.csproj"

COPY . .
WORKDIR "/src/src/WorkSphere.API"
RUN dotnet publish "WorkSphere.API.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-8080} dotnet WorkSphere.API.dll"]
