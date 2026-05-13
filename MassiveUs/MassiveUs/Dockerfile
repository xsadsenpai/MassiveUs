FROM mcr.microsoft.com/playwright/dotnet:v1.59.0-noble

WORKDIR /app
COPY publish/ .

ENV PLAYWRIGHT_BROWSERS_PATH=/ms-playwright

ENTRYPOINT ["dotnet", "MassiveUs.dll"]