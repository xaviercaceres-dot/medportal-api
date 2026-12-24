FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

COPY ["Dsw2026Tpi.slnx", "./"]
COPY ["Dsw2026Tpi.Api/Dsw2026Tpi.Api.csproj", "Dsw2026Tpi.Api/"]
COPY ["Dsw2026Tpi.Application/Dsw2026Tpi.Application.csproj", "Dsw2026Tpi.Application/"]
COPY ["Dsw2026Tpi.CrossCutting/Dsw2026Tpi.CrossCutting.csproj", "Dsw2026Tpi.CrossCutting/"]
COPY ["Dsw2026Tpi.Data/Dsw2026Tpi.Data.csproj", "Dsw2026Tpi.Data/"]
COPY ["Dsw2026Tpi.Domain/Dsw2026Tpi.Domain.csproj", "Dsw2026Tpi.Domain/"]

RUN dotnet restore "Dsw2026Tpi.Api/Dsw2026Tpi.Api.csproj"

COPY . .
RUN dotnet publish "Dsw2026Tpi.Api/Dsw2026Tpi.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
RUN apk upgrade --no-cache && apk add --no-cache icu-libs
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
WORKDIR /app
COPY --from=build /app/publish .

USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Dsw2026Tpi.Api.dll"]