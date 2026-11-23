FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG APP_DIRECTORY=GenPower
ARG PROJECT=Genpower.clientapp
WORKDIR /source
COPY . .
RUN dotnet restore src/${APP_DIRECTORY}/${PROJECT}.csproj
RUN dotnet publish src/${APP_DIRECTORY}/${PROJECT}.csproj -c Release --no-restore -o /publish /p:UseAppHost=false
FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG PROJECT=Genpower.clientapp
ENV PLATFORM_PROJECT=${PROJECT}
WORKDIR /app
COPY --from=build /publish .
RUN mkdir -p /app/App_Data && chown -R app:app /app
USER app
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec dotnet ${PLATFORM_PROJECT}.dll"]
