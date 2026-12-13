ARG ASPNET_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0
ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0.403

FROM ${SDK_IMAGE} AS build
WORKDIR /src

COPY ["global.json", "./"]
COPY ["NuGet.Config", "./"]

COPY ["DocReview/DocReview.csproj", "DocReview/"]
COPY ["DocTesting/DocTesting.csproj", "DocTesting/"]
COPY ["DocReview.sln", "./"]

RUN dotnet restore "DocReview.sln" --verbosity quiet

COPY ["DocReview/", "DocReview/"]
COPY ["DocTesting/", "DocTesting/"]
RUN dotnet publish "DocReview/DocReview.csproj" -c Release -o /app/publish --verbosity quiet

FROM ${ASPNET_IMAGE} AS runtime
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

HEALTHCHECK --interval=5s --timeout=3s --start-period=5s --retries=3 CMD curl -f http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "DocReview.dll"]
