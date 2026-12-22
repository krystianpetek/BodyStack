FROM node:24-alpine AS client
WORKDIR /src
COPY bodystack.client/package.json bodystack.client/package-lock.json ./
RUN npm ci
COPY bodystack.client .
# The page "Where this number comes from" links to the source of the very code that runs.
ARG COMMIT=main
ENV VITE_COMMIT=$COMMIT
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS server
WORKDIR /src
COPY BodyStack.Server/BodyStack.Server.csproj .
RUN dotnet restore -p:SkipClient=true
COPY BodyStack.Server .
COPY --from=client /src/dist wwwroot
RUN dotnet publish --no-restore -c Release -p:SkipClient=true -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
# Days follow each account's time zone, so the app needs time zone data. The PostgreSQL driver looks for krb5-libs and
# complains without it.
RUN apk add --no-cache icu-libs krb5-libs tzdata
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false

# A new volume mounted here takes over the owner, so the app can write its keys.
RUN install -d -m 700 -o $APP_UID -g $APP_UID /keys
ENV DataProtection__KeysPath=/keys

WORKDIR /app
COPY --from=server /app .
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=5s --start-period=60s --start-interval=2s --retries=3 \
    CMD ["wget", "-q", "-O", "/dev/null", "http://127.0.0.1:8080/api/health"]
ENTRYPOINT ["dotnet", "BodyStack.Server.dll"]
