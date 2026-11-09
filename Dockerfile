FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG APP=Client
WORKDIR /source
COPY . .
RUN dotnet restore src/GenPower.${APP}/GenPower.${APP}.csproj
RUN dotnet publish src/GenPower.${APP}/GenPower.${APP}.csproj -c Release --no-restore -o /publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG APP=Client
ENV GENPOWER_APP=${APP}
WORKDIR /app
COPY --from=build /publish .
RUN mkdir -p /app/App_Data && chown -R app:app /app
USER app
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec dotnet GenPower.${GENPOWER_APP}.dll"]
