FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Posnex.Api/Posnex.Api.csproj Posnex.Api/
COPY Posnex.BLL/Posnex.BLL.csproj Posnex.BLL/
COPY Posnex.DAL/Posnex.DAL.csproj Posnex.DAL/
COPY Posnex.Entities/Posnex.Entities.csproj Posnex.Entities/
RUN dotnet restore Posnex.Api/Posnex.Api.csproj
COPY . .
RUN dotnet publish Posnex.Api/Posnex.Api.csproj -c Release --no-restore -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /publish .
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
EXPOSE 8080
CMD ["sh", "-c", "export ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080}; exec dotnet Posnex.Api.dll"]
