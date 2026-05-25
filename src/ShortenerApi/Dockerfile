FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
RUN apt-get update && apt-get install -y libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
EXPOSE 5000

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/ShortenerApi/ShortenerApi.csproj", "src/ShortenerApi/"]
COPY ["src/Shared/Contracts/Pulse.Contracts.csproj", "src/Shared/Contracts/"]
RUN dotnet restore "src/ShortenerApi/ShortenerApi.csproj"
COPY . .
WORKDIR "/src/src/ShortenerApi"
RUN dotnet build "ShortenerApi.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "ShortenerApi.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "ShortenerApi.dll"]
