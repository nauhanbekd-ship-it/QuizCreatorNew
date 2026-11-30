# Build кезеңі
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["QuizCreatorNew.csproj", "./"]
RUN dotnet restore "QuizCreatorNew.csproj"

COPY . .
RUN dotnet publish "QuizCreatorNew.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Іске қосу кезеңі
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production

ENTRYPOINT ["sh", "-c", "dotnet QuizCreatorNew.dll --urls http://0.0.0.0:${PORT:-10000}"]