FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY backend/RestaurantAI.sln backend/
COPY backend/src/RestaurantAI.API/RestaurantAI.API.csproj backend/src/RestaurantAI.API/
COPY backend/src/RestaurantAI.Application/RestaurantAI.Application.csproj backend/src/RestaurantAI.Application/
COPY backend/src/RestaurantAI.Domain/RestaurantAI.Domain.csproj backend/src/RestaurantAI.Domain/
COPY backend/src/RestaurantAI.Infrastructure/RestaurantAI.Infrastructure.csproj backend/src/RestaurantAI.Infrastructure/

RUN dotnet restore backend/src/RestaurantAI.API/RestaurantAI.API.csproj

COPY backend/ backend/
RUN dotnet publish backend/src/RestaurantAI.API/RestaurantAI.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "RestaurantAI.API.dll"]
