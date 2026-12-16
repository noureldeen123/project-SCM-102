FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish "./service-a/ServiceA.Bookings/ServiceA.Bookings.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:5039
EXPOSE 5039
ENTRYPOINT ["dotnet", "ServiceA.Bookings.dll"]
