FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Roar.slnx ./
COPY Roar/Roar.csproj Roar/
COPY Roar.Mongo/Roar.Mongo.csproj Roar.Mongo/
COPY Roar.Web/Roar.Web.csproj Roar.Web/
RUN dotnet restore Roar.Web/Roar.Web.csproj
COPY Roar/ Roar/
COPY Roar.Mongo/ Roar.Mongo/
COPY Roar.Web/ Roar.Web/
RUN dotnet publish Roar.Web/Roar.Web.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Roar.Web.dll"]
