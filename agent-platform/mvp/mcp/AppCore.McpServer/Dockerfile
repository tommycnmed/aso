FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY AppCore.McpServer/AppCore.McpServer.csproj AppCore.McpServer/
RUN dotnet restore AppCore.McpServer/AppCore.McpServer.csproj
COPY AppCore.McpServer/ AppCore.McpServer/
RUN dotnet publish AppCore.McpServer/AppCore.McpServer.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "AppCore.McpServer.dll"]
