FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source
COPY src/ src/
RUN dotnet publish src/VitoshaRouter.Api/VitoshaRouter.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "VitoshaRouter.Api.dll"]
