FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY src/Jelajah.Api/Jelajah.Api.csproj src/Jelajah.Api/
COPY src/Jelajah.Domain/Jelajah.Domain.csproj src/Jelajah.Domain/
COPY src/Jelajah.Infrastructure/Jelajah.Infrastructure.csproj src/Jelajah.Infrastructure/
RUN dotnet restore src/Jelajah.Api
COPY src/ src/
RUN dotnet publish src/Jelajah.Api -c Release --no-restore -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out ./
ENV ASPNETCORE_URLS=http://+:8080 DataProtection__Path=/app/.keys Demo__Mailbox=/app/.mail
RUN mkdir .keys .mail && chown "$APP_UID" .keys .mail && chmod 700 .keys .mail
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet","Jelajah.Api.dll"]
