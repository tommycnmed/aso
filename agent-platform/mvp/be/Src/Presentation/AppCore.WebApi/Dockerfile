FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
ENV TZ=Asia/Ho_Chi_Minh
RUN apt-get update && apt-get install -y tzdata fontconfig fonts-dejavu-core \
    && ln -fs /usr/share/zoneinfo/$TZ /etc/localtime \
    && dpkg-reconfigure -f noninteractive tzdata \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /home/app/.aspnet/DataProtection-Keys \
    && chown -R $APP_UID:$APP_UID /home/app/.aspnet
USER $APP_UID
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Src/Core/AppCore.Domain/AppCore.Domain.csproj", "Src/Core/AppCore.Domain/"]
COPY ["Src/Core/AppCore.Application/AppCore.Application.csproj", "Src/Core/AppCore.Application/"]
COPY ["Src/Infrastructure/AppCore.Infrastructure.Identity/AppCore.Infrastructure.Identity.csproj", "Src/Infrastructure/AppCore.Infrastructure.Identity/"]
COPY ["Src/Infrastructure/AppCore.Infrastructure.Persistence/AppCore.Infrastructure.Persistence.csproj", "Src/Infrastructure/AppCore.Infrastructure.Persistence/"]
COPY ["Src/Infrastructure/AppCore.Infrastructure.Resources/AppCore.Infrastructure.Resources.csproj", "Src/Infrastructure/AppCore.Infrastructure.Resources/"]
COPY ["Src/Infrastructure/AppCore.Infrastructure.Search/AppCore.Infrastructure.Search.csproj", "Src/Infrastructure/AppCore.Infrastructure.Search/"]
COPY ["Src/Infrastructure/AppCore.Infrastructure.Ai/AppCore.Infrastructure.Ai.csproj", "Src/Infrastructure/AppCore.Infrastructure.Ai/"]
COPY ["Src/Presentation/AppCore.WebApi/AppCore.WebApi.csproj", "Src/Presentation/AppCore.WebApi/"]
RUN dotnet restore "Src/Presentation/AppCore.WebApi/AppCore.WebApi.csproj"
COPY . .
WORKDIR "/src/Src/Presentation/AppCore.WebApi"
RUN dotnet build "AppCore.WebApi.csproj" -c $BUILD_CONFIGURATION --no-restore -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "AppCore.WebApi.csproj" -c $BUILD_CONFIGURATION --no-restore -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "AppCore.WebApi.dll"]
