FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish "./service-b/ServiceB.Capacity/ServiceB.Capacity.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:5045
EXPOSE 5045
ENTRYPOINT ["dotnet", "ServiceB.Capacity.dll"]
